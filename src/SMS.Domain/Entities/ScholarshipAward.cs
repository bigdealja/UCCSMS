using SMS.Domain.Common;
namespace SMS.Domain.Entities;

/// <summary>A scholarship / financial-aid / sponsor award that credits a student's account.</summary>
public class ScholarshipAward : BaseEntity
{
    public int StudentId { get; set; }
    public Student Student { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string? Sponsor { get; set; }        // external sponsor paying the award, if any
    public decimal Amount { get; set; }
    public int? TermId { get; set; }
    public Term? Term { get; set; }
    public DateTimeOffset? AppliedUtc { get; set; }
    public int? CreditTransactionId { get; set; }
}
