using SMS.Domain.Common;
using SMS.Domain.Enums;
namespace SMS.Domain.Entities;

/// <summary>A single online-payment attempt through a hosted gateway. We create it before sending the
/// payer to the gateway, then settle it from the gateway's signed webhook (or a sandbox completion).
/// On success it is reconciled into the finance ledger, and <see cref="FinancialTransactionId"/> links
/// to that entry. The <see cref="Reference"/> is our own unguessable id carried round-trip to the
/// gateway, so the return/status page needs no login.</summary>
public class PaymentIntent : BaseEntity
{
    public string Reference { get; set; } = default!;       // our id, e.g. PAY-2026-AB12CD
    public string Provider { get; set; } = default!;
    public string? ProviderReference { get; set; }          // the gateway's own id
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "JMD";
    public PaymentPurpose Purpose { get; set; }
    public PaymentIntentStatus Status { get; set; } = PaymentIntentStatus.Created;

    public int? StudentId { get; set; }
    public int? InvoiceId { get; set; }
    public string? PayerEmail { get; set; }
    public string? Description { get; set; }

    public string? RedirectUrl { get; set; }                // hosted-checkout URL to send the payer to
    public DateTimeOffset? CompletedUtc { get; set; }
    public int? FinancialTransactionId { get; set; }        // ledger entry created on success
    public string? FailureReason { get; set; }
}
