using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SMS.Api.Auth;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Accounting;
using SMS.Infrastructure.Billing;
using SMS.Infrastructure.Finance;
using SMS.Infrastructure.Notifications;
using SMS.Infrastructure.Payments;
using SMS.Infrastructure.Persistence;
using Xunit;

namespace SMS.Tests;

public class NotificationCenterTests
{
    static SmsDbContext NewDb()
    {
        var opts = new DbContextOptionsBuilder<SmsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        return new SmsDbContext(opts);
    }

    [Fact]
    public async Task Inbox_shows_personal_and_broadcast_but_not_another_users()
    {
        using var db = NewDb();
        var svc = new NotificationService(db);
        await svc.NotifyAsync("Yours", null, "X", NotificationSeverity.Info, null, null, "20260001");
        await svc.NotifyAsync("Everyone", null, "X", NotificationSeverity.Info, null, null, null);   // broadcast
        await svc.NotifyAsync("Someone else", null, "X", NotificationSeverity.Info, null, null, "20260002");

        var inbox = await svc.InboxAsync("20260001", unreadOnly: false);
        Assert.Equal(new[] { "Everyone", "Yours" }, inbox.Select(n => n.Title).OrderBy(t => t).ToArray());
        Assert.Equal(2, await svc.UnreadCountAsync("20260001"));
    }

    [Fact]
    public async Task Notify_always_creates_even_for_the_same_reference()
    {
        using var db = NewDb();
        var svc = new NotificationService(db);
        // Two payments to the same student must both surface (unlike the deduped rule alerts).
        await svc.NotifyAsync("Payment 1", null, "PaymentReceived", NotificationSeverity.Success, "Student", 5, "S5");
        await svc.NotifyAsync("Payment 2", null, "PaymentReceived", NotificationSeverity.Success, "Student", 5, "S5");
        Assert.Equal(2, await svc.UnreadCountAsync("S5"));
    }

    [Fact]
    public async Task Mark_all_read_clears_the_badge()
    {
        using var db = NewDb();
        var svc = new NotificationService(db);
        await svc.NotifyAsync("a", null, "X", NotificationSeverity.Info, null, null, "u1");
        await svc.NotifyAsync("b", null, "X", NotificationSeverity.Info, null, null, null);
        Assert.Equal(2, await svc.UnreadCountAsync("u1"));
        var marked = await svc.MarkAllReadAsync("u1");
        Assert.Equal(2, marked);
        Assert.Equal(0, await svc.UnreadCountAsync("u1"));
    }

    [Fact]
    public async Task Successful_payment_notifies_the_student()
    {
        using var db = NewDb();
        db.Programmes.Add(new Programme { Id = 1, Code = "BSC", Name = "BSc", Level = ProgrammeLevel.Bachelors });
        db.Students.Add(new Student { Id = 1, StudentNumber = "20260045", FirstName = "Pat", LastName = "Payer", ProgrammeId = 1, Status = StudentStatus.Active });
        db.SaveChanges();

        var finance = new FinanceService(db, new NullAccountingProvider());
        var billing = new BillingService(db, finance);
        var notify = new NotificationService(db);
        var opt = Options.Create(new PaymentOptions { Provider = "Sandbox", Currency = "JMD" });
        var pay = new PaymentService(db, new SandboxPaymentProvider(opt), billing, finance, notify, opt);

        var init = await pay.InitiateAsync(PaymentPurpose.StudentAccount, 1, null, 25000m, null, "/billing");
        await pay.CompleteSandboxAsync(init.Reference, success: true);

        var inbox = await notify.InboxAsync("20260045", unreadOnly: true);
        var n = Assert.Single(inbox);
        Assert.Equal("PaymentReceived", n.Category);
        Assert.Equal(NotificationSeverity.Success, n.Severity);
        Assert.Equal("Student", n.RefType);
        Assert.Equal(1, n.RefId);
        // A failed payment must not notify.
        var fail = await pay.InitiateAsync(PaymentPurpose.StudentAccount, 1, null, 9000m, null, "/billing");
        await pay.CompleteSandboxAsync(fail.Reference, success: false);
        Assert.Single(await notify.InboxAsync("20260045", unreadOnly: true));   // still just the one
    }

    [Theory]
    [InlineData("20260045", null, "20260045")]       // devUser override wins
    [InlineData(null, null, "dev+Student@local")]    // default synthetic name
    [InlineData("", "hdr99", "hdr99")]               // header used when cookie blank
    public void DevAuth_resolves_impersonated_user(string? cookie, string? header, string expected)
        => Assert.Equal(expected, DevAuthHandler.ResolveUser(cookie, header, "Student"));
}
