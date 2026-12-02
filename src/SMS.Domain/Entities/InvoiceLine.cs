using SMS.Domain.Common;
namespace SMS.Domain.Entities;

public class InvoiceLine : BaseEntity
{
    public int InvoiceId { get; set; }
    public Invoice Invoice { get; set; } = default!;
    public int? FeeTypeId { get; set; }
    public FeeType? FeeType { get; set; }
    public string Description { get; set; } = default!;
    public decimal Amount { get; set; }
}
