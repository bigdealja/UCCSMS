using SMS.Domain.Common;
using SMS.Domain.Enums;
namespace SMS.Domain.Entities;

/// <summary>A student invoice for a term: a set of charge lines with a due date. Issuing it posts
/// the total to the finance ledger; payments reduce AmountPaid and the student balance.</summary>
public class Invoice : BaseEntity
{
    public string Number { get; set; } = default!;
    public int StudentId { get; set; }
    public Student Student { get; set; } = default!;
    public int? TermId { get; set; }
    public Term? Term { get; set; }
    public DateOnly DueDate { get; set; }
    public DateTimeOffset? IssuedUtc { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;
    public decimal AmountPaid { get; set; }
    public int? ChargeTransactionId { get; set; }   // the ledger charge created on issue
    public ICollection<InvoiceLine> Lines { get; set; } = new List<InvoiceLine>();
}
