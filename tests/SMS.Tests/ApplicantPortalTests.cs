using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Admissions;
using SMS.Infrastructure.Crm;
using SMS.Infrastructure.Persistence;
using Xunit;

namespace SMS.Tests;

public class ApplicantPortalTests
{
    static SmsDbContext NewDb()
    {
        var opts = new DbContextOptionsBuilder<SmsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var db = new SmsDbContext(opts);
        db.Programmes.Add(new Programme { Id = 1, Code = "BSC", Name = "BSc Computer Science", Level = ProgrammeLevel.Bachelors });
        db.Terms.Add(new Term { Id = 1, Name = "Fall 2026", Year = 2026 });
        db.SaveChanges();
        return db;
    }
    static ApplicantPortalService Svc(SmsDbContext db) => new(db, new AdmissionsService(db, new BuiltInCrmProvider()));

    static ApplicantPortalService.SubmitRequest Req(string email = "jo@applicant.test") =>
        new("Jo", "Applicant", email, "876-555-0100", new DateOnly(2004, 5, 1), 1, 1, false, false, null);

    [Fact]
    public async Task Submit_creates_a_lead_and_a_submitted_application_with_a_reference()
    {
        using var db = NewDb();
        var app = await Svc(db).SubmitAsync(Req());

        Assert.StartsWith("APP-", app.ApplicationNumber);
        Assert.Equal(ApplicationStatus.Submitted, app.Status);
        Assert.NotNull(app.SubmittedUtc);
        Assert.NotNull(app.LeadId);

        var lead = await db.Leads.FindAsync(app.LeadId);
        Assert.Equal(LeadStatus.ApplicationStarted, lead!.Status);
        Assert.Equal("Applicant Portal", lead.Source);
    }

    [Fact]
    public async Task Submit_requires_a_name_and_an_email()
    {
        using var db = NewDb();
        var svc = Svc(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SubmitAsync(Req() with { FirstName = "" }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SubmitAsync(Req() with { Email = "  " }));
    }

    [Fact]
    public async Task Submit_rejects_an_unknown_programme_or_intake()
    {
        using var db = NewDb();
        var svc = Svc(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SubmitAsync(Req() with { ProgrammeId = 999 }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SubmitAsync(Req() with { IntakeTermId = 999 }));
    }

    [Fact]
    public async Task Status_is_returned_only_for_the_matching_reference_and_email()
    {
        using var db = NewDb();
        var svc = Svc(db);
        var app = await svc.SubmitAsync(Req("ada@applicant.test"));

        var ok = await svc.GetStatusAsync(app.ApplicationNumber, "ADA@applicant.test");  // case-insensitive
        Assert.NotNull(ok);
        Assert.Equal("BSc Computer Science", ok!.ProgrammeName);
        Assert.Equal("Submitted", ok.Status);

        Assert.Null(await svc.GetStatusAsync(app.ApplicationNumber, "someone-else@evil.test")); // wrong e-mail → no leak
        Assert.Null(await svc.GetStatusAsync("APP-2026-ZZZZZZ", "ada@applicant.test"));          // unknown reference
    }

    [Fact]
    public async Task Offer_response_is_blocked_until_an_offer_exists_then_recorded()
    {
        using var db = NewDb();
        var svc = Svc(db);
        var admissions = new AdmissionsService(db, new BuiltInCrmProvider());
        var app = await svc.SubmitAsync(Req("grace@applicant.test"));

        // No offer yet → responding is refused.
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.RespondToOfferAsync(app.ApplicationNumber, "grace@applicant.test", OfferResponse.Accepted));

        // Officer reviews and a second person decides → an offer now exists.
        await admissions.StartReviewAsync(app.Id, "officer.jane");
        await admissions.RecordDecisionAsync(app.Id, AdmissionCategory.FullAcceptance, "manager.bob", null);

        var openStatus = await svc.GetStatusAsync(app.ApplicationNumber, "grace@applicant.test");
        Assert.True(openStatus!.OfferOpen);
        Assert.Equal("FullAcceptance", openStatus.OfferCategory);

        var after = await svc.RespondToOfferAsync(app.ApplicationNumber, "grace@applicant.test", OfferResponse.Accepted);
        Assert.Equal("Accepted", after.OfferResponse);
        Assert.False(after.OfferOpen);

        // A second response is refused.
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.RespondToOfferAsync(app.ApplicationNumber, "grace@applicant.test", OfferResponse.Declined));
    }

    [Fact]
    public async Task Deferring_an_offer_sets_the_application_to_deferred()
    {
        using var db = NewDb();
        var svc = Svc(db);
        var admissions = new AdmissionsService(db, new BuiltInCrmProvider());
        var app = await svc.SubmitAsync(Req("def@applicant.test"));
        await admissions.StartReviewAsync(app.Id, "officer.jane");
        await admissions.RecordDecisionAsync(app.Id, AdmissionCategory.FullAcceptance, "manager.bob", null);

        var after = await svc.RespondToOfferAsync(app.ApplicationNumber, "def@applicant.test", OfferResponse.Deferred);
        Assert.Equal("Deferred", after.Status);
        Assert.Equal("Deferred", after.OfferResponse);
    }
}
