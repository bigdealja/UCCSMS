using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SMS.Application.Payments;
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

public class PaymentsTests
{
    static SmsDbContext NewDb()
    {
        var opts = new DbContextOptionsBuilder<SmsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var db = new SmsDbContext(opts);
        db.Programmes.Add(new Programme { Id = 1, Code = "BSC", Name = "BSc CS", Level = ProgrammeLevel.Bachelors });
        db.Students.Add(new Student { Id = 1, StudentNumber = "20260001", FirstName = "Pat", LastName = "Payer", ProgrammeId = 1, Status = StudentStatus.Active });
        db.SaveChanges();
        return db;
    }

    static (PaymentService svc, BillingService billing, FinanceService finance) Sandbox(SmsDbContext db)
    {
        var finance = new FinanceService(db, new NullAccountingProvider());
        var billing = new BillingService(db, finance);
        var opt = Options.Create(new PaymentOptions { Provider = "Sandbox", Currency = "JMD" });
        var svc = new PaymentService(db, new SandboxPaymentProvider(opt), billing, finance, new NotificationService(db), opt);
        return (svc, billing, finance);
    }

    // ---- Hosted provider: signing & webhook verification ----
    static PaymentOptions HostedOpt() => new()
    {
        Provider = "Hosted", Currency = "JMD",
        CheckoutBaseUrl = "https://gateway.example.com/pay", MerchantId = "ucc", WebhookSecret = "s3cr3t"
    };
    static string Sign(string body, string secret)
    {
        using var h = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(h.ComputeHash(Encoding.UTF8.GetBytes(body))).ToLowerInvariant();
    }

    [Fact]
    public async Task Hosted_checkout_builds_a_signed_redirect_url()
    {
        var p = new HostedCheckoutPaymentProvider(Options.Create(HostedOpt()));
        Assert.True(p.IsConfigured);
        var init = await p.CreateCheckoutAsync(new PaymentRequest("PAY-1", 100m, "JMD", "x", "https://sms/return", null));
        Assert.True(init.Redirect);
        Assert.Contains("order=PAY-1", init.RedirectUrl);
        Assert.Contains("amount=100.00", init.RedirectUrl);
        Assert.Contains("&sig=", init.RedirectUrl);
    }

    [Fact]
    public void Hosted_webhook_accepts_a_valid_signature_and_rejects_a_bad_one()
    {
        var p = new HostedCheckoutPaymentProvider(Options.Create(HostedOpt()));
        var body = "{\"order\":\"PAY-9\",\"status\":\"paid\",\"amount\":250.00}";

        var good = p.ParseWebhook(body, new Dictionary<string, string> { ["X-Signature"] = Sign(body, "s3cr3t") });
        Assert.True(good.Verified);
        Assert.True(good.Succeeded);
        Assert.Equal("PAY-9", good.Reference);
        Assert.Equal(250.00m, good.Amount);

        var bad = p.ParseWebhook(body, new Dictionary<string, string> { ["X-Signature"] = "deadbeef" });
        Assert.False(bad.Verified);

        var tampered = p.ParseWebhook(body + " ", new Dictionary<string, string> { ["X-Signature"] = Sign(body, "s3cr3t") });
        Assert.False(tampered.Verified);
    }

    [Fact]
    public void Null_provider_disables_online_payments()
    {
        var p = new NullPaymentProvider();
        Assert.False(p.IsConfigured);
        Assert.False(p.ParseWebhook("{}", new Dictionary<string, string>()).Verified);
    }

    // ---- PaymentService settlement ----
    [Fact]
    public async Task Successful_sandbox_payment_credits_the_student_ledger_once()
    {
        using var db = NewDb();
        var (svc, _, finance) = Sandbox(db);

        var init = await svc.InitiateAsync(PaymentPurpose.StudentAccount, 1, null, 500m, "pat@x.test", "/billing");
        Assert.True(init.Redirect);
        Assert.StartsWith("/pay?ref=", init.RedirectUrl);

        var after = await svc.CompleteSandboxAsync(init.Reference, true);
        Assert.Equal("Succeeded", after!.Status);
        Assert.Equal(-500m, await finance.GetBalanceAsync(1));   // payment reduces the balance

        // Idempotent: a repeated completion must not double-credit.
        await svc.CompleteSandboxAsync(init.Reference, true);
        Assert.Equal(-500m, await finance.GetBalanceAsync(1));
    }

    [Fact]
    public async Task Failed_sandbox_payment_posts_nothing_to_the_ledger()
    {
        using var db = NewDb();
        var (svc, _, finance) = Sandbox(db);
        var init = await svc.InitiateAsync(PaymentPurpose.StudentAccount, 1, null, 300m, null, "/billing");
        var after = await svc.CompleteSandboxAsync(init.Reference, false);
        Assert.Equal("Failed", after!.Status);
        Assert.Equal(0m, await finance.GetBalanceAsync(1));
    }

    [Fact]
    public async Task Paying_an_invoice_online_marks_it_paid_and_clears_the_balance()
    {
        using var db = NewDb();
        var (svc, billing, finance) = Sandbox(db);
        var inv = await billing.CreateInvoiceAsync(1, null, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(14)),
            new[] { new InvoiceLineInput("Tuition", 1000m) });
        await billing.IssueInvoiceAsync(inv.Id);
        Assert.Equal(1000m, await finance.GetBalanceAsync(1));   // charge posted

        var init = await svc.InitiateAsync(PaymentPurpose.Invoice, null, inv.Id, 0m, "pat@x.test", "/billing"); // 0 => full outstanding
        await svc.CompleteSandboxAsync(init.Reference, true);

        var paid = await db.Invoices.FindAsync(inv.Id);
        Assert.Equal(InvoiceStatus.Paid, paid!.Status);
        Assert.Equal(1000m, paid.AmountPaid);
        Assert.Equal(0m, await finance.GetBalanceAsync(1));      // charge + online payment net to zero
    }

    [Fact]
    public async Task Checkout_is_refused_when_online_payments_are_disabled()
    {
        using var db = NewDb();
        var finance = new FinanceService(db, new NullAccountingProvider());
        var billing = new BillingService(db, finance);
        var opt = Options.Create(new PaymentOptions { Provider = "None" });
        var svc = new PaymentService(db, new NullPaymentProvider(), billing, finance, new NotificationService(db), opt);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.InitiateAsync(PaymentPurpose.StudentAccount, 1, null, 100m, null, "/billing"));
    }
}
