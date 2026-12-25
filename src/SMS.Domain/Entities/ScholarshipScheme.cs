using SMS.Domain.Common;
namespace SMS.Domain.Entities;

/// <summary>A scholarship / financial-aid / bursary fund students can apply to. Approving an
/// application against a scheme creates a <see cref="ScholarshipAward"/> that credits the account.</summary>
public class ScholarshipScheme : BaseEntity
{
    public string Name { get; set; } = default!;
    public string? Sponsor { get; set; }                 // external sponsor funding the scheme, if any
    public string? Description { get; set; }             // eligibility / what it covers
    public decimal Amount { get; set; }                  // default award per recipient
    public int? TermId { get; set; }                     // scoped to a term, or null for any
    public Term? Term { get; set; }
    public DateOnly? Deadline { get; set; }
    public bool IsOpen { get; set; } = true;             // accepting applications
}
