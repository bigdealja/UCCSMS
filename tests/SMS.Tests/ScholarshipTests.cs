using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Accounting;
using SMS.Infrastructure.Billing;
using SMS.Infrastructure.Finance;
using SMS.Infrastructure.Notifications;
using SMS.Infrastructure.Persistence;
using SMS.Infrastructure.Scholarships;
using Xunit;

namespace SMS.Tests;

public class ScholarshipTests
{
    static (SmsDbContext db, ScholarshipService svc, NotificationService notify) New()
    {
        var opts = new DbContextOptionsBuilder<SmsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var db = new SmsDbContext(opts);
        db.Programmes.Add(new Programme { Id = 1, Code = "BSC", Name = "BSc", Level = ProgrammeLevel.Bachelors });
        db.Students.Add(new Student { Id = 1, StudentNumber = "20260003", FirstName = "Linus", LastName = "Torvalds", ProgrammeId = 1, Status = StudentStatus.Active });
        db.ScholarshipSchemes.Add(new ScholarshipScheme { Id = 10, Name = "Chancellor's Merit", Sponsor = "UCC Foundation", Amount = 150000m, IsOpen = true });
        db.SaveChanges();
        var finance = new FinanceService(db, new NullAccountingProvider());
        var notify = new NotificationService(db);
        return (db, new ScholarshipService(db, new BillingService(db, finance), notify), notify);
    }

    [Fact]
    public async Task Apply_creates_a_submitted_application_and_blocks_duplicates()
    {
        var (db, svc, _) = New();
        var a = await svc.ApplyAsync(1, 10, "I maintain a 3.9 GPA and need support.", null);
        Assert.Equal(ScholarshipApplicationStatus.Submitted, a.Status);
        Assert.Equal(150000m, a.AmountRequested);   // defaults to scheme amount
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.ApplyAsync(1, 10, "again", null));
    }

    [Fact]
    public async Task Cannot_apply_to_a_closed_scheme()
    {
        var (db, svc, _) = New();
        await svc.SetSchemeOpenAsync(10, false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.ApplyAsync(1, 10, "please", null));
    }

    [Fact]
    public async Task Approval_awards_credits_the_account_and_notifies_the_student()
    {
        var (db, svc, notify) = New();
        var a = await svc.ApplyAsync(1, 10, "Strong record.", null);
        await svc.ReviewAsync(a.Id, "finance.jane");
        var decided = await svc.DecideAsync(a.Id, approve: true, "finance.jane", null, amountAwarded: 120000m);

        Assert.Equal("Approved", decided.Status);
        Assert.Equal(120000m, decided.AmountAwarded);
        Assert.NotNull(decided.AwardId);

        var award = await db.ScholarshipAwards.SingleAsync();
        Assert.Equal(120000m, award.Amount);
        Assert.Equal(1, award.StudentId);
        // Scholarship credit posts to the ledger as a negative (payment) amount.
        var credit = await db.FinancialTransactions.SingleAsync(t => t.Method == PaymentMethod.Scholarship);
        Assert.Equal(-120000m, credit.Amount);
        // Student is notified.
        var n = Assert.Single(await notify.InboxAsync("20260003", unreadOnly: true));
        Assert.Equal("Scholarship", n.Category);
        Assert.Equal(NotificationSeverity.Success, n.Severity);
    }

    [Fact]
    public async Task Decline_records_the_decision_without_an_award()
    {
        var (db, svc, notify) = New();
        var a = await svc.ApplyAsync(1, 10, "Please consider me.", null);
        var decided = await svc.DecideAsync(a.Id, approve: false, "finance.jane", "Funds exhausted this cycle.", null);
        Assert.Equal("Declined", decided.Status);
        Assert.Equal(0, await db.ScholarshipAwards.CountAsync());
        Assert.Single(await notify.InboxAsync("20260003", unreadOnly: true));   // still notified
    }

    [Fact]
    public async Task Cannot_decide_an_already_decided_application()
    {
        var (db, svc, _) = New();
        var a = await svc.ApplyAsync(1, 10, "x", null);
        await svc.DecideAsync(a.Id, approve: true, "o", null, null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.DecideAsync(a.Id, approve: false, "o", null, null));
    }

    [Fact]
    public async Task Withdrawing_frees_the_student_to_reapply()
    {
        var (db, svc, _) = New();
        var a = await svc.ApplyAsync(1, 10, "first attempt", null);
        await svc.WithdrawAsync(a.Id, studentId: 1);
        Assert.Equal(ScholarshipApplicationStatus.Withdrawn, (await db.ScholarshipApplications.SingleAsync(x => x.Id == a.Id)).Status);
        // Withdrawn is inactive, so a fresh application is allowed.
        var b = await svc.ApplyAsync(1, 10, "second attempt", null);
        Assert.Equal(ScholarshipApplicationStatus.Submitted, b.Status);
    }
}
