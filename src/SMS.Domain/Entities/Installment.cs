using SMS.Domain.Common;
namespace SMS.Domain.Entities;

public class Installment : BaseEntity
{
    public int PaymentPlanId { get; set; }
    public PaymentPlan PaymentPlan { get; set; } = default!;
    public int Seq { get; set; }
    public DateOnly DueDate { get; set; }
    public decimal Amount { get; set; }
    public DateTimeOffset? PaidUtc { get; set; }
    public int? PaymentTransactionId { get; set; }
}
