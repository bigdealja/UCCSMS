using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Billing;
using SMS.Infrastructure.Notifications;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.Scholarships;

public record SchemeView(int Id, string Name, string? Sponsor, string? Description, decimal Amount,
    int? TermId, DateOnly? Deadline, bool IsOpen);
public record ApplicationView(int Id, int SchemeId, string SchemeName, string? Sponsor, int StudentId,
    string StudentName, string StudentNumber, string Statement, decimal AmountRequested, decimal? AmountAwarded,
    string Status, string? ReviewedBy, string? DecisionNote, DateTimeOffset SubmittedUtc, DateTimeOffset? DecidedUtc, int? AwardId);

/// <summary>Scholarship / financial-aid application workflow: students apply to a scheme, staff review
/// and decide, and an approval creates the <see cref="ScholarshipAward"/> that credits the account
/// (reusing <see cref="BillingService.AwardScholarshipAsync"/>). The student is notified of the outcome.</summary>
public class ScholarshipService
{
    private readonly SmsDbContext _db;
    private readonly BillingService _billing;
    private readonly NotificationService _notify;
    public ScholarshipService(SmsDbContext db, BillingService billing, NotificationService notify)
    { _db = db; _billing = billing; _notify = notify; }

    static readonly ScholarshipApplicationStatus[] Active =
        { ScholarshipApplicationStatus.Submitted, ScholarshipApplicationStatus.UnderReview, ScholarshipApplicationStatus.Approved };

    // ---- Schemes ----
    public async Task<List<SchemeView>> SchemesAsync(bool openOnly, CancellationToken ct = default)
    {
        var q = _db.ScholarshipSchemes.AsNoTracking();
        if (openOnly) q = q.Where(s => s.IsOpen);
        return await q.OrderByDescending(s => s.IsOpen).ThenBy(s => s.Name)
            .Select(s => new SchemeView(s.Id, s.Name, s.Sponsor, s.Description, s.Amount, s.TermId, s.Deadline, s.IsOpen))
            .ToListAsync(ct);
    }

    public async Task<ScholarshipScheme> CreateSchemeAsync(string name, string? sponsor, string? description,
        decimal amount, int? termId, DateOnly? deadline, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new InvalidOperationException("A scheme name is required.");
        if (amount <= 0) throw new InvalidOperationException("The award amount must be positive.");
        var scheme = new ScholarshipScheme { Name = name.Trim(), Sponsor = sponsor?.Trim(), Description = description?.Trim(),
            Amount = amount, TermId = termId, Deadline = deadline, IsOpen = true };
        _db.ScholarshipSchemes.Add(scheme); await _db.SaveChangesAsync(ct);
        return scheme;
    }

    public async Task SetSchemeOpenAsync(int schemeId, bool open, CancellationToken ct = default)
    {
        var s = await _db.ScholarshipSchemes.FirstOrDefaultAsync(x => x.Id == schemeId, ct)
                ?? throw new InvalidOperationException("Scheme not found.");
        s.IsOpen = open; await _db.SaveChangesAsync(ct);
    }

    // ---- Applications ----
    public async Task<ScholarshipApplication> ApplyAsync(int studentId, int schemeId, string statement,
        decimal? amountRequested, CancellationToken ct = default)
    {
        var scheme = await _db.ScholarshipSchemes.FirstOrDefaultAsync(s => s.Id == schemeId, ct)
                     ?? throw new InvalidOperationException("Scheme not found.");
        if (!scheme.IsOpen) throw new InvalidOperationException("This scheme is not accepting applications.");
        if (!await _db.Students.AnyAsync(s => s.Id == studentId, ct)) throw new InvalidOperationException("Student not found.");
        if (string.IsNullOrWhiteSpace(statement)) throw new InvalidOperationException("A supporting statement is required.");
        if (await _db.ScholarshipApplications.AnyAsync(a => a.SchemeId == schemeId && a.StudentId == studentId && Active.Contains(a.Status), ct))
            throw new InvalidOperationException("You already have an active application to this scheme.");

        var req = amountRequested is > 0 ? amountRequested.Value : scheme.Amount;
        var app = new ScholarshipApplication { SchemeId = schemeId, StudentId = studentId, Statement = statement.Trim(),
            AmountRequested = req, Status = ScholarshipApplicationStatus.Submitted };
        _db.ScholarshipApplications.Add(app); await _db.SaveChangesAsync(ct);
        return app;
    }

    public Task<List<ApplicationView>> MyApplicationsAsync(int studentId, CancellationToken ct = default) =>
        Project(_db.ScholarshipApplications.AsNoTracking().Where(a => a.StudentId == studentId)).ToListAsync(ct);

    public Task<List<ApplicationView>> QueueAsync(ScholarshipApplicationStatus? status, CancellationToken ct = default)
    {
        var q = _db.ScholarshipApplications.AsNoTracking();
        if (status is not null) q = q.Where(a => a.Status == status);
        return Project(q).ToListAsync(ct);
    }

    public async Task ReviewAsync(int appId, string? reviewer, CancellationToken ct = default)
    {
        var app = await _db.ScholarshipApplications.FirstOrDefaultAsync(a => a.Id == appId, ct)
                  ?? throw new InvalidOperationException("Application not found.");
        if (app.Status != ScholarshipApplicationStatus.Submitted)
            throw new InvalidOperationException("Only a submitted application can be moved to review.");
        app.Status = ScholarshipApplicationStatus.UnderReview; app.ReviewedBy = reviewer;
        await _db.SaveChangesAsync(ct);
    }

    public async Task<ApplicationView> DecideAsync(int appId, bool approve, string? reviewer, string? note,
        decimal? amountAwarded, CancellationToken ct = default)
    {
        var app = await _db.ScholarshipApplications.Include(a => a.Scheme).Include(a => a.Student)
                      .FirstOrDefaultAsync(a => a.Id == appId, ct)
                  ?? throw new InvalidOperationException("Application not found.");
        if (app.Status is ScholarshipApplicationStatus.Approved or ScholarshipApplicationStatus.Declined or ScholarshipApplicationStatus.Withdrawn)
            throw new InvalidOperationException("This application has already been decided.");

        app.ReviewedBy = reviewer; app.DecisionNote = note?.Trim(); app.DecidedUtc = DateTimeOffset.UtcNow;

        if (approve)
        {
            var amount = amountAwarded is > 0 ? amountAwarded.Value : app.AmountRequested;
            var award = await _billing.AwardScholarshipAsync(app.StudentId, app.Scheme.Name, app.Scheme.Sponsor, amount, app.Scheme.TermId, ct);
            app.AwardId = award.Id; app.AmountAwarded = amount; app.Status = ScholarshipApplicationStatus.Approved;
            await NotifyStudentAsync(app, $"Scholarship approved — {app.Scheme.Name}",
                $"Your application was approved. JMD {amount:N2} has been credited to your account.", NotificationSeverity.Success, ct);
        }
        else
        {
            app.Status = ScholarshipApplicationStatus.Declined;
            await NotifyStudentAsync(app, $"Scholarship decision — {app.Scheme.Name}",
                "Your scholarship application was not successful on this occasion." + (string.IsNullOrWhiteSpace(note) ? "" : $" {note!.Trim()}"),
                NotificationSeverity.Info, ct);
        }
        await _db.SaveChangesAsync(ct);
        return (await Project(_db.ScholarshipApplications.AsNoTracking().Where(a => a.Id == appId)).FirstAsync(ct));
    }

    public async Task WithdrawAsync(int appId, int studentId, CancellationToken ct = default)
    {
        var app = await _db.ScholarshipApplications.FirstOrDefaultAsync(a => a.Id == appId && a.StudentId == studentId, ct)
                  ?? throw new InvalidOperationException("Application not found.");
        if (app.Status is not (ScholarshipApplicationStatus.Submitted or ScholarshipApplicationStatus.UnderReview))
            throw new InvalidOperationException("Only an open application can be withdrawn.");
        app.Status = ScholarshipApplicationStatus.Withdrawn; app.DecidedUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
    }

    async Task NotifyStudentAsync(ScholarshipApplication app, string title, string body, NotificationSeverity sev, CancellationToken ct)
    {
        var number = app.Student?.StudentNumber
                     ?? await _db.Students.AsNoTracking().Where(s => s.Id == app.StudentId).Select(s => s.StudentNumber).FirstOrDefaultAsync(ct);
        if (number is not null)
            await _notify.NotifyAsync(title, body, "Scholarship", sev, "Student", app.StudentId, number, ct);
    }

    static IQueryable<ApplicationView> Project(IQueryable<ScholarshipApplication> q) =>
        q.OrderByDescending(a => a.SubmittedUtc).Select(a => new ApplicationView(
            a.Id, a.SchemeId, a.Scheme.Name, a.Scheme.Sponsor, a.StudentId,
            a.Student.FirstName + " " + a.Student.LastName, a.Student.StudentNumber,
            a.Statement, a.AmountRequested, a.AmountAwarded, a.Status.ToString(),
            a.ReviewedBy, a.DecisionNote, a.SubmittedUtc, a.DecidedUtc, a.AwardId));
}
