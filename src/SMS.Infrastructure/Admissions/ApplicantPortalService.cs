using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.Admissions;

/// <summary>The public, unauthenticated face of admissions: a prospective student (no account)
/// starts and submits an application, then returns later to track its status and respond to an
/// offer — all keyed by the application reference plus the e-mail on file, so no login is needed
/// and nobody can read someone else's application by guessing a reference alone.
///
/// Everything it creates is an ordinary <see cref="Lead"/> + <see cref="AdmissionApplication"/>,
/// so portal submissions land in the same Admissions queue staff already work.</summary>
public class ApplicantPortalService
{
    private readonly SmsDbContext _db;
    private readonly AdmissionsService _admissions;
    public ApplicantPortalService(SmsDbContext db, AdmissionsService admissions) { _db = db; _admissions = admissions; }

    public record SubmitRequest(string FirstName, string LastName, string Email, string? Phone,
        DateOnly? DateOfBirth, int ProgrammeId, int IntakeTermId, bool IsMatureEntrant, bool IsInternational,
        string? Source);

    /// <summary>A sanitised, applicant-safe view of an application — never exposes officer names,
    /// internal notes or other applicants' data.</summary>
    public record StatusView(string ApplicationNumber, string ApplicantName, string ProgrammeName,
        string IntakeName, string Status, string StatusLabel, string NextStep,
        bool OfferOpen, string? OfferCategory, string OfferResponse);

    /// <summary>Create and submit an application on the applicant's own behalf. Returns the new
    /// application (its <c>ApplicationNumber</c> is the reference the applicant keeps).</summary>
    public async Task<AdmissionApplication> SubmitAsync(SubmitRequest r, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(r.FirstName) || string.IsNullOrWhiteSpace(r.LastName))
            throw new InvalidOperationException("First and last name are required.");
        if (string.IsNullOrWhiteSpace(r.Email))
            throw new InvalidOperationException("An e-mail address is required so you can track your application.");
        if (!await _db.Programmes.AnyAsync(p => p.Id == r.ProgrammeId, ct))
            throw new InvalidOperationException("Choose a programme to apply for.");
        if (!await _db.Terms.AnyAsync(t => t.Id == r.IntakeTermId, ct))
            throw new InvalidOperationException("Choose an intake to apply for.");

        // Capture the applicant as a lead first (this also syncs to an external CRM when configured).
        var lead = await _admissions.CreateLeadAsync(new Lead
        {
            FirstName = r.FirstName.Trim(), LastName = r.LastName.Trim(), Email = r.Email.Trim(),
            Phone = r.Phone, Source = r.Source ?? "Applicant Portal",
            ProgrammeOfInterestId = r.ProgrammeId, Status = LeadStatus.ApplicationStarted
        }, ct);

        var app = new AdmissionApplication
        {
            LeadId = lead.Id,
            FirstName = lead.FirstName, LastName = lead.LastName, Email = lead.Email,
            DateOfBirth = r.DateOfBirth, IsMatureEntrant = r.IsMatureEntrant, IsInternational = r.IsInternational,
            ProgrammeId = r.ProgrammeId, IntakeTermId = r.IntakeTermId,
            ApplicationNumber = $"APP-{DateTime.UtcNow:yyyy}-{Guid.NewGuid().ToString("N")[..6].ToUpper()}",
            Status = ApplicationStatus.Submitted, SubmittedUtc = DateTimeOffset.UtcNow
        };
        _db.Applications.Add(app);
        await _db.SaveChangesAsync(ct);
        return app;
    }

    /// <summary>Look up an application by reference AND the e-mail on file. A wrong e-mail returns
    /// null (identical to an unknown reference), so the endpoint can't be used to probe who applied.</summary>
    public async Task<StatusView?> GetStatusAsync(string applicationNumber, string email, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(applicationNumber) || string.IsNullOrWhiteSpace(email)) return null;
        var number = applicationNumber.Trim();
        var mail = email.Trim();

        var a = await _db.Applications.AsNoTracking()
            .Include(x => x.Programme).Include(x => x.IntakeTerm)
            .FirstOrDefaultAsync(x => x.ApplicationNumber == number && x.Email != null && x.Email.ToLower() == mail.ToLower(), ct);
        if (a is null) return null;

        var offerOpen = a.Status == ApplicationStatus.Accepted
                        && a.Decision != AdmissionCategory.None
                        && a.OfferResponse == OfferResponse.Pending;

        return new StatusView(
            a.ApplicationNumber, $"{a.FirstName} {a.LastName}",
            a.Programme?.Name ?? "—", a.IntakeTerm?.Name ?? "—",
            a.Status.ToString(), Label(a.Status), NextStep(a, offerOpen),
            offerOpen, offerOpen ? a.Decision.ToString() : null, a.OfferResponse.ToString());
    }

    /// <summary>Record the applicant's answer to an offer (accept / decline / defer). Only allowed
    /// while an offer is actually open, so a response can't be forged before a decision exists.</summary>
    public async Task<StatusView> RespondToOfferAsync(string applicationNumber, string email, OfferResponse response, CancellationToken ct = default)
    {
        var number = (applicationNumber ?? "").Trim();
        var mail = (email ?? "").Trim();
        var a = await _db.Applications
            .FirstOrDefaultAsync(x => x.ApplicationNumber == number && x.Email != null && x.Email.ToLower() == mail.ToLower(), ct)
            ?? throw new InvalidOperationException("No application found for that reference and e-mail.");

        if (a.Status != ApplicationStatus.Accepted || a.Decision == AdmissionCategory.None)
            throw new InvalidOperationException("There is no offer to respond to yet.");
        if (a.OfferResponse != OfferResponse.Pending)
            throw new InvalidOperationException("You have already responded to this offer.");
        if (response == OfferResponse.Pending)
            throw new InvalidOperationException("Choose accept, decline or defer.");

        a.OfferResponse = response;
        if (response == OfferResponse.Deferred) a.Status = ApplicationStatus.Deferred;
        if (response == OfferResponse.Declined) a.Status = ApplicationStatus.Declined;
        await _db.SaveChangesAsync(ct);

        return (await GetStatusAsync(number, mail, ct))!;
    }

    static string Label(ApplicationStatus s) => s switch
    {
        ApplicationStatus.Draft => "Not yet submitted",
        ApplicationStatus.Submitted => "Submitted — awaiting review",
        ApplicationStatus.UnderReview => "Under review",
        ApplicationStatus.DocumentsOutstanding => "Documents outstanding",
        ApplicationStatus.DecisionPending => "Decision pending",
        ApplicationStatus.Accepted => "Offer made",
        ApplicationStatus.Declined => "Not successful",
        ApplicationStatus.Deferred => "Deferred",
        ApplicationStatus.Enrolled => "Enrolled",
        ApplicationStatus.Withdrawn => "Withdrawn",
        _ => s.ToString()
    };

    static string NextStep(AdmissionApplication a, bool offerOpen) => offerOpen
        ? "You have an offer. Please accept, decline or defer it below."
        : a.Status switch
        {
            ApplicationStatus.Submitted => "Your application has been received. The admissions office will begin its review shortly.",
            ApplicationStatus.UnderReview => "An admissions officer is reviewing your application.",
            ApplicationStatus.DocumentsOutstanding => "We need more documents from you — the admissions office will be in touch.",
            ApplicationStatus.DecisionPending => "Your review is complete and a decision is being finalised.",
            ApplicationStatus.Accepted => "You have responded to your offer. Welcome aboard — enrolment details will follow.",
            ApplicationStatus.Declined => "Unfortunately your application was not successful this intake.",
            ApplicationStatus.Deferred => "Your place has been deferred to a later intake.",
            ApplicationStatus.Enrolled => "You are enrolled. You can now sign in to the student portal.",
            ApplicationStatus.Withdrawn => "This application has been withdrawn.",
            _ => "The admissions office will be in touch."
        };
}
