using SMS.Domain.Common;
using SMS.Domain.Enums;
namespace SMS.Domain.Entities;

/// <summary>A student's application to a <see cref="ScholarshipScheme"/>. Reviewed by finance/registry;
/// on approval it is linked to the <see cref="ScholarshipAward"/> created for the student.</summary>
public class ScholarshipApplication : BaseEntity
{
    public int SchemeId { get; set; }
    public ScholarshipScheme Scheme { get; set; } = default!;
    public int StudentId { get; set; }
    public Student Student { get; set; } = default!;

    public string Statement { get; set; } = default!;    // the student's case for the award
    public decimal AmountRequested { get; set; }         // defaults to the scheme amount
    public ScholarshipApplicationStatus Status { get; set; } = ScholarshipApplicationStatus.Submitted;

    public string? ReviewedBy { get; set; }
    public string? DecisionNote { get; set; }
    public decimal? AmountAwarded { get; set; }
    public DateTimeOffset SubmittedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? DecidedUtc { get; set; }
    public int? AwardId { get; set; }                    // the ScholarshipAward created on approval
    public ScholarshipAward? Award { get; set; }
}
