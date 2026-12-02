using SMS.Domain.Common;
using SMS.Domain.Enums;
namespace SMS.Domain.Entities;

/// <summary>An instalment plan spreading a balance over scheduled instalments.</summary>
public class PaymentPlan : BaseEntity
{
    public int StudentId { get; set; }
    public Student Student { get; set; } = default!;
    public int? TermId { get; set; }
    public Term? Term { get; set; }
    public decimal TotalAmount { get; set; }
    public PlanStatus Status { get; set; } = PlanStatus.Active;
    public ICollection<Installment> Installments { get; set; } = new List<Installment>();
}
