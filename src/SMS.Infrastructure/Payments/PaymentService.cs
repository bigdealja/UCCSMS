using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SMS.Application.Payments;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Billing;
using SMS.Infrastructure.Finance;
using SMS.Infrastructure.Notifications;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.Payments;

/// <summary>Orchestrates online payments: create an intent, send the payer to the gateway, then settle
/// from the gateway's signed webhook (or the sandbox) — reconciling a successful payment into the finance
/// ledger / invoice exactly as a cashier payment would, and releasing financial holds. Settlement is
/// idempotent, so a webhook delivered twice is applied once.</summary>
public class PaymentService
{
    private readonly SmsDbContext _db;
    private readonly IPaymentProvider _provider;
    private readonly BillingService _billing;
    private readonly FinanceService _finance;
    private readonly NotificationService _notify;
    private readonly PaymentOptions _opt;

    public PaymentService(SmsDbContext db, IPaymentProvider provider, BillingService billing, FinanceService finance, NotificationService notify, IOptions<PaymentOptions> opt)
    { _db = db; _provider = provider; _billing = billing; _finance = finance; _notify = notify; _opt = opt.Value; }

    public string ProviderName => _provider.Name;
    public bool Enabled => _provider.IsConfigured;
    public string Currency => _opt.Currency;

    public record InitiateResult(string Reference, bool Redirect, string? RedirectUrl, string Status);
    public record IntentView(string Reference, decimal Amount, string Currency, string Status, string Purpose,
        int? StudentId, int? InvoiceId, string? Description, string? RedirectUrl, DateTimeOffset? CompletedUtc);

    public async Task<InitiateResult> InitiateAsync(PaymentPurpose purpose, int? studentId, int? invoiceId,
        decimal amount, string? payerEmail, string returnUrl, CancellationToken ct = default)
    {
        if (!_provider.IsConfigured) throw new InvalidOperationException("Online payments are not enabled.");

        string? description;
        if (purpose == PaymentPurpose.Invoice)
        {
            var inv = await _db.Invoices.Include(i => i.Lines).FirstOrDefaultAsync(i => i.Id == invoiceId, ct)
                      ?? throw new InvalidOperationException("Invoice not found.");
            if (inv.Status is InvoiceStatus.Draft or InvoiceStatus.Void or InvoiceStatus.Paid)
                throw new InvalidOperationException("This invoice is not payable.");
            var outstanding = inv.Lines.Sum(l => l.Amount) - inv.AmountPaid;
            if (amount <= 0) amount = outstanding;
            if (amount > outstanding) throw new InvalidOperationException("Amount exceeds the invoice balance.");
            studentId = inv.StudentId;
            description = $"Online payment for invoice {inv.Number}";
        }
        else
        {
            if (studentId is null || !await _db.Students.AnyAsync(s => s.Id == studentId, ct))
                throw new InvalidOperationException("Student not found.");
            description = "Online payment to student account";
        }
        if (amount <= 0) throw new InvalidOperationException("Payment amount must be positive.");

        var intent = new PaymentIntent
        {
            Reference = $"PAY-{DateTime.UtcNow:yyyy}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
            Provider = _provider.Name, Amount = amount, Currency = _opt.Currency,
            Purpose = purpose, StudentId = studentId, InvoiceId = invoiceId,
            PayerEmail = payerEmail, Description = description, Status = PaymentIntentStatus.Created
        };
        _db.PaymentIntents.Add(intent);
        await _db.SaveChangesAsync(ct);

        var init = await _provider.CreateCheckoutAsync(
            new PaymentRequest(intent.Reference, amount, _opt.Currency, description, returnUrl, payerEmail), ct);
        intent.ProviderReference = init.ProviderReference;
        intent.RedirectUrl = init.RedirectUrl;
        intent.Status = PaymentIntentStatus.Pending;
        await _db.SaveChangesAsync(ct);

        return new InitiateResult(intent.Reference, init.Redirect, init.RedirectUrl, intent.Status.ToString());
    }

    /// <summary>Settle from a gateway webhook. Returns false when the signature can't be verified
    /// (the caller should answer 400) — no intent is touched in that case.</summary>
    public async Task<bool> HandleWebhookAsync(string rawBody, IReadOnlyDictionary<string, string> headers, CancellationToken ct = default)
    {
        var r = _provider.ParseWebhook(rawBody, headers);
        if (!r.Verified || string.IsNullOrEmpty(r.Reference)) return false;
        var intent = await _db.PaymentIntents.FirstOrDefaultAsync(i => i.Reference == r.Reference, ct);
        if (intent is null) return true;   // verified but unknown — ack so the gateway stops retrying
        await SettleAsync(intent, r.Succeeded, r.ProviderReference, r.Error, ct);
        return true;
    }

    /// <summary>Dev/demo only: settle a sandbox payment. The controller restricts this to the Sandbox provider.</summary>
    public async Task<IntentView?> CompleteSandboxAsync(string reference, bool success, CancellationToken ct = default)
    {
        var intent = await _db.PaymentIntents.FirstOrDefaultAsync(i => i.Reference == reference, ct);
        if (intent is null) return null;
        await SettleAsync(intent, success, intent.ProviderReference, success ? null : "Declined in sandbox", ct);
        return View(intent);
    }

    async Task SettleAsync(PaymentIntent intent, bool succeeded, string? providerRef, string? error, CancellationToken ct)
    {
        if (intent.Status == PaymentIntentStatus.Succeeded) return;   // idempotent
        if (providerRef is not null) intent.ProviderReference = providerRef;

        if (!succeeded)
        {
            intent.Status = PaymentIntentStatus.Failed;
            intent.FailureReason = error ?? "Payment failed";
            intent.CompletedUtc = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(ct);
            return;
        }

        // Reconcile into the ledger exactly as a cashier payment would.
        var reference = $"online:{intent.ProviderReference ?? intent.Reference}";
        if (intent.Purpose == PaymentPurpose.Invoice && intent.InvoiceId is int invId)
        {
            await _billing.PayInvoiceAsync(invId, intent.Amount, PaymentMethod.Card, reference, ct);
        }
        else if (intent.StudentId is int sid)
        {
            var tx = await _finance.RecordPaymentAsync(sid, intent.Amount, PaymentMethod.Card, reference, intent.Description ?? "Online payment", ct: ct);
            intent.FinancialTransactionId = tx.Id;
            await _billing.EvaluateHoldsAsync(sid, ct);
        }

        intent.Status = PaymentIntentStatus.Succeeded;
        intent.CompletedUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);

        // Let the student know, in-app. Personal notifications are keyed by student number (the login name).
        if (intent.StudentId is int notifyStudentId)
        {
            var studentNumber = await _db.Students.AsNoTracking()
                .Where(s => s.Id == notifyStudentId).Select(s => s.StudentNumber).FirstOrDefaultAsync(ct);
            if (studentNumber is not null)
                await _notify.NotifyAsync(
                    $"Payment received — {intent.Currency} {intent.Amount:N2}",
                    $"{intent.Description ?? "Your online payment"} has been applied to your account.",
                    "PaymentReceived", NotificationSeverity.Success, "Student", notifyStudentId, studentNumber, ct);
        }
    }

    public async Task<IntentView?> GetAsync(string reference, CancellationToken ct = default)
    {
        var i = await _db.PaymentIntents.AsNoTracking().FirstOrDefaultAsync(x => x.Reference == reference, ct);
        return i is null ? null : View(i);
    }

    static IntentView View(PaymentIntent i) => new(i.Reference, i.Amount, i.Currency, i.Status.ToString(),
        i.Purpose.ToString(), i.StudentId, i.InvoiceId, i.Description, i.RedirectUrl, i.CompletedUtc);
}
