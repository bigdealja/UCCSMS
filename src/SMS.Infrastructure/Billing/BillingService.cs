using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Finance;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.Billing;

public record InvoiceLineInput(string Description, decimal Amount, int? FeeTypeId = null);
public record InvoiceView(int Id, string Number, DateOnly DueDate, DateTimeOffset? IssuedUtc, string Status,
    decimal Total, decimal AmountPaid, decimal Outstanding, bool Overdue);
public record InstallmentView(int Id, int Seq, DateOnly DueDate, decimal Amount, bool Paid, bool Overdue);
public record PlanView(int Id, decimal TotalAmount, string Status, IReadOnlyList<InstallmentView> Installments);
public record ScholarshipView(int Id, string Name, string? Sponsor, decimal Amount, bool Applied);
public record StudentAccount(int StudentId, decimal Balance, IReadOnlyList<InvoiceView> Invoices,
    IReadOnlyList<ScholarshipView> Scholarships, IReadOnlyList<PlanView> Plans,
    IReadOnlyList<string> Holds);

/// <summary>Student billing &amp; accounts: invoices, scholarships/aid, instalment plans and late
/// fees — all posting through the finance ledger — plus automatic financial registration holds when
/// an account falls overdue (released automatically when it is cleared).</summary>
public class BillingService
{
    private readonly SmsDbContext _db;
    private readonly FinanceService _finance;
    public BillingService(SmsDbContext db, FinanceService finance) { _db = db; _finance = finance; }

    const string AutoHoldPrefix = "AUTO:";

    // ---- Invoices ----
    public async Task<Invoice> CreateInvoiceAsync(int studentId, int? termId, DateOnly dueDate, IEnumerable<InvoiceLineInput> lines, CancellationToken ct = default)
    {
        if (!await _db.Students.AnyAsync(s => s.Id == studentId, ct)) throw new InvalidOperationException("Student not found.");
        var ls = lines.ToList();
        if (ls.Count == 0) throw new InvalidOperationException("An invoice needs at least one line.");
        var inv = new Invoice
        {
            Number = $"INV-{DateTime.UtcNow:yyyy}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
            StudentId = studentId, TermId = termId, DueDate = dueDate, Status = InvoiceStatus.Draft,
            Lines = ls.Select(l => new InvoiceLine { Description = l.Description, Amount = l.Amount, FeeTypeId = l.FeeTypeId }).ToList()
        };
        _db.Invoices.Add(inv); await _db.SaveChangesAsync(ct);
        return inv;
    }

    public async Task<Invoice> IssueInvoiceAsync(int invoiceId, CancellationToken ct = default)
    {
        var inv = await _db.Invoices.Include(i => i.Lines).FirstOrDefaultAsync(i => i.Id == invoiceId, ct) ?? throw new InvalidOperationException("Invoice not found.");
        if (inv.Status != InvoiceStatus.Draft) throw new InvalidOperationException("Only a draft invoice can be issued.");
        var total = inv.Lines.Sum(l => l.Amount);
        var charge = await _finance.PostChargeAsync(inv.StudentId, inv.TermId, null, total, $"Invoice {inv.Number}", ct);
        inv.ChargeTransactionId = charge.Id; inv.IssuedUtc = DateTimeOffset.UtcNow; inv.Status = InvoiceStatus.Issued;
        await _db.SaveChangesAsync(ct);
        await EvaluateHoldsAsync(inv.StudentId, ct);
        return inv;
    }

    public async Task PayInvoiceAsync(int invoiceId, decimal amount, PaymentMethod method, string? reference, CancellationToken ct = default)
    {
        var inv = await _db.Invoices.Include(i => i.Lines).FirstOrDefaultAsync(i => i.Id == invoiceId, ct) ?? throw new InvalidOperationException("Invoice not found.");
        if (inv.Status is InvoiceStatus.Draft or InvoiceStatus.Void) throw new InvalidOperationException("Invoice is not payable in its current state.");
        if (amount <= 0) throw new InvalidOperationException("Payment must be positive.");
        await _finance.RecordPaymentAsync(inv.StudentId, amount, method, reference, $"Payment for {inv.Number}", ct: ct);
        inv.AmountPaid += amount;
        var total = inv.Lines.Sum(l => l.Amount);
        inv.Status = inv.AmountPaid >= total ? InvoiceStatus.Paid : InvoiceStatus.PartlyPaid;
        await _db.SaveChangesAsync(ct);
        await EvaluateHoldsAsync(inv.StudentId, ct);
    }

    // ---- Scholarships / aid ----
    public async Task<ScholarshipAward> AwardScholarshipAsync(int studentId, string name, string? sponsor, decimal amount, int? termId, CancellationToken ct = default)
    {
        if (!await _db.Students.AnyAsync(s => s.Id == studentId, ct)) throw new InvalidOperationException("Student not found.");
        if (amount <= 0) throw new InvalidOperationException("Award must be positive.");
        var credit = await _finance.RecordPaymentAsync(studentId, amount, PaymentMethod.Scholarship, name, $"Scholarship/aid: {name}", ct: ct);
        var award = new ScholarshipAward { StudentId = studentId, Name = name, Sponsor = sponsor, Amount = amount, TermId = termId, AppliedUtc = DateTimeOffset.UtcNow, CreditTransactionId = credit.Id };
        _db.ScholarshipAwards.Add(award); await _db.SaveChangesAsync(ct);
        await EvaluateHoldsAsync(studentId, ct);
        return award;
    }

    // ---- Payment plans ----
    public async Task<PaymentPlan> CreatePlanAsync(int studentId, decimal total, int installments, DateOnly firstDue, int intervalDays, CancellationToken ct = default)
    {
        if (!await _db.Students.AnyAsync(s => s.Id == studentId, ct)) throw new InvalidOperationException("Student not found.");
        if (installments < 1) throw new InvalidOperationException("At least one instalment.");
        var plan = new PaymentPlan { StudentId = studentId, TotalAmount = total, Status = PlanStatus.Active };
        var each = Math.Round(total / installments, 2);
        for (int i = 0; i < installments; i++)
        {
            var amount = i == installments - 1 ? total - each * (installments - 1) : each;   // last absorbs rounding
            plan.Installments.Add(new Installment { Seq = i + 1, DueDate = firstDue.AddDays(i * intervalDays), Amount = amount });
        }
        _db.PaymentPlans.Add(plan); await _db.SaveChangesAsync(ct);
        return plan;
    }

    public async Task PayInstallmentAsync(int installmentId, PaymentMethod method, string? reference, CancellationToken ct = default)
    {
        var inst = await _db.Installments.Include(i => i.PaymentPlan).ThenInclude(p => p.Installments).FirstOrDefaultAsync(i => i.Id == installmentId, ct) ?? throw new InvalidOperationException("Instalment not found.");
        if (inst.PaidUtc is not null) throw new InvalidOperationException("Instalment already paid.");
        var pay = await _finance.RecordPaymentAsync(inst.PaymentPlan.StudentId, inst.Amount, method, reference, $"Instalment {inst.Seq} of plan #{inst.PaymentPlanId}", ct: ct);
        inst.PaidUtc = DateTimeOffset.UtcNow; inst.PaymentTransactionId = pay.Id;
        if (inst.PaymentPlan.Installments.All(x => x.Id == inst.Id || x.PaidUtc is not null)) inst.PaymentPlan.Status = PlanStatus.Completed;
        await _db.SaveChangesAsync(ct);
        await EvaluateHoldsAsync(inst.PaymentPlan.StudentId, ct);
    }

    public async Task<FinancialTransaction> ApplyLateFeeAsync(int studentId, decimal amount, string? description, CancellationToken ct = default)
    {
        var tx = await _finance.PostChargeAsync(studentId, null, null, amount, description ?? "Late fee", ct);
        await EvaluateHoldsAsync(studentId, ct);
        return tx;
    }

    // ---- Automatic financial holds ----
    /// <summary>Places (or releases) an AUTO financial registration hold based on whether the student
    /// has any overdue invoice or overdue instalment. Manual holds are left untouched.</summary>
    public async Task<bool> EvaluateHoldsAsync(int studentId, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var invoices = await _db.Invoices.Include(i => i.Lines).Where(i => i.StudentId == studentId).ToListAsync(ct);
        bool invoiceOverdue = invoices.Any(i => i.Status is InvoiceStatus.Issued or InvoiceStatus.PartlyPaid or InvoiceStatus.Overdue
                                                && i.DueDate < today && i.AmountPaid < i.Lines.Sum(l => l.Amount));
        bool instalmentOverdue = await _db.Installments.Include(i => i.PaymentPlan)
            .AnyAsync(i => i.PaymentPlan.StudentId == studentId && i.PaidUtc == null && i.DueDate < today, ct);
        bool overdue = invoiceOverdue || instalmentOverdue;

        var autoHold = await _db.RegistrationHolds.FirstOrDefaultAsync(h => h.StudentId == studentId && h.Active && h.Type == HoldType.Financial && h.Reason.StartsWith(AutoHoldPrefix), ct);
        if (overdue && autoHold is null)
            _db.RegistrationHolds.Add(new RegistrationHold { StudentId = studentId, Type = HoldType.Financial, Reason = AutoHoldPrefix + " overdue student account", PlacedBy = "billing.system" });
        else if (!overdue && autoHold is not null)
        { autoHold.Active = false; autoHold.ReleasedUtc = DateTimeOffset.UtcNow; autoHold.ReleasedBy = "billing.system"; }
        await _db.SaveChangesAsync(ct);
        return overdue;
    }

    // ---- Composite account view ----
    public async Task<StudentAccount> AccountAsync(int studentId, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var balance = await _finance.GetBalanceAsync(studentId, ct);
        var invoices = await _db.Invoices.Include(i => i.Lines).Where(i => i.StudentId == studentId).OrderByDescending(i => i.Id).ToListAsync(ct);
        var invViews = invoices.Select(i => {
            var total = i.Lines.Sum(l => l.Amount);
            bool overdue = i.Status is InvoiceStatus.Issued or InvoiceStatus.PartlyPaid && i.DueDate < today && i.AmountPaid < total;
            return new InvoiceView(i.Id, i.Number, i.DueDate, i.IssuedUtc, overdue ? "Overdue" : i.Status.ToString(), total, i.AmountPaid, total - i.AmountPaid, overdue);
        }).ToList();
        var schols = await _db.ScholarshipAwards.Where(a => a.StudentId == studentId).OrderByDescending(a => a.Id)
            .Select(a => new ScholarshipView(a.Id, a.Name, a.Sponsor, a.Amount, a.AppliedUtc != null)).ToListAsync(ct);
        var plans = await _db.PaymentPlans.Include(p => p.Installments).Where(p => p.StudentId == studentId).OrderByDescending(p => p.Id).ToListAsync(ct);
        var planViews = plans.Select(p => new PlanView(p.Id, p.TotalAmount, p.Status.ToString(),
            p.Installments.OrderBy(x => x.Seq).Select(x => new InstallmentView(x.Id, x.Seq, x.DueDate, x.Amount, x.PaidUtc != null, x.PaidUtc == null && x.DueDate < today)).ToList())).ToList();
        var holds = await _db.RegistrationHolds.Where(h => h.StudentId == studentId && h.Active)
            .Select(h => h.Type.ToString() + ": " + h.Reason).ToListAsync(ct);
        return new StudentAccount(studentId, balance, invViews, schols, planViews, holds);
    }
}
