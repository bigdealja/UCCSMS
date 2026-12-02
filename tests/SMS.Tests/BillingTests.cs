using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Accounting;
using SMS.Infrastructure.Billing;
using SMS.Infrastructure.Finance;
using SMS.Infrastructure.Persistence;
using Xunit;

namespace SMS.Tests;

public class BillingTests
{
    static SmsDbContext NewDb() => new(new DbContextOptionsBuilder<SmsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    static BillingService NewSvc(SmsDbContext db) => new(db, new FinanceService(db, new NullAccountingProvider()));

    static async Task<Student> SeedStudent(SmsDbContext db)
    {
        var camp = new Campus { Code = "M", Name = "Main" }; var sch = new School { Code = "S", Name = "Sci", Campus = camp };
        var prog = new Programme { Code = "P", Name = "Prog", School = sch, CreditsRequired = 120 };
        var s = new Student { StudentNumber = "S1", FirstName = "A", LastName = "L", Email = "a@x.edu", Status = StudentStatus.Active, Programme = prog };
        db.AddRange(camp, sch, prog, s); await db.SaveChangesAsync(); return s;
    }
    static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task Issue_posts_charge_and_pay_transitions_status_and_balance()
    {
        using var db = NewDb(); var s = await SeedStudent(db); var svc = NewSvc(db);
        var inv = await svc.CreateInvoiceAsync(s.Id, null, Today.AddDays(14), new[] { new InvoiceLineInput("Tuition", 1000m), new InvoiceLineInput("Lab", 200m) });
        await svc.IssueInvoiceAsync(inv.Id);

        var acct = await svc.AccountAsync(s.Id);
        Assert.Equal(1200m, acct.Balance);                    // charge posted to ledger
        Assert.Equal("Issued", acct.Invoices[0].Status);

        await svc.PayInvoiceAsync(inv.Id, 1200m, PaymentMethod.Card, "RC1");
        acct = await svc.AccountAsync(s.Id);
        Assert.Equal(0m, acct.Balance);                       // paid down
        Assert.Equal("Paid", acct.Invoices[0].Status);
    }

    [Fact]
    public async Task Overdue_invoice_auto_places_financial_hold_and_payment_releases_it()
    {
        using var db = NewDb(); var s = await SeedStudent(db); var svc = NewSvc(db);
        var inv = await svc.CreateInvoiceAsync(s.Id, null, Today.AddDays(-3), new[] { new InvoiceLineInput("Tuition", 500m) });
        await svc.IssueInvoiceAsync(inv.Id);                  // due date already past -> overdue

        var held = await db.RegistrationHolds.AnyAsync(h => h.StudentId == s.Id && h.Active && h.Type == HoldType.Financial);
        Assert.True(held);                                    // auto-hold placed on issue

        await svc.PayInvoiceAsync(inv.Id, 500m, PaymentMethod.Card, null);
        var stillHeld = await db.RegistrationHolds.AnyAsync(h => h.StudentId == s.Id && h.Active && h.Reason.StartsWith("AUTO:"));
        Assert.False(stillHeld);                              // auto-hold released once cleared
    }

    [Fact]
    public async Task Scholarship_credits_the_account()
    {
        using var db = NewDb(); var s = await SeedStudent(db); var svc = NewSvc(db);
        await svc.CreateInvoiceAsync(s.Id, null, Today.AddDays(14), new[] { new InvoiceLineInput("Tuition", 1000m) }).ContinueWith(t => svc.IssueInvoiceAsync(t.Result.Id)).Unwrap();
        await svc.AwardScholarshipAsync(s.Id, "Merit", "Foundation", 400m, null);
        var acct = await svc.AccountAsync(s.Id);
        Assert.Equal(600m, acct.Balance);                     // 1000 charge - 400 scholarship
        Assert.True(acct.Scholarships[0].Applied);
    }

    [Fact]
    public async Task Payment_plan_installments_pay_down_and_complete()
    {
        using var db = NewDb(); var s = await SeedStudent(db); var svc = NewSvc(db);
        var plan = await svc.CreatePlanAsync(s.Id, 300m, 3, Today, 30);
        Assert.Equal(3, plan.Installments.Count);
        Assert.Equal(300m, plan.Installments.Sum(i => i.Amount));

        var acct = await svc.AccountAsync(s.Id);
        foreach (var inst in acct.Plans[0].Installments) await svc.PayInstallmentAsync(inst.Id, PaymentMethod.BankTransfer, null);
        acct = await svc.AccountAsync(s.Id);
        Assert.Equal("Completed", acct.Plans[0].Status);
        Assert.Equal(-300m, acct.Balance);                    // three payments posted
    }
}
