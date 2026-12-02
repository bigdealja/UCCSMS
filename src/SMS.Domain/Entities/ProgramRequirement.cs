using SMS.Domain.Common;
using SMS.Domain.Enums;
namespace SMS.Domain.Entities;

/// <summary>A requirement group in a programme's curriculum: either every listed course (AllOf),
/// or a number of credits from the listed pool (CreditsFrom, e.g. electives).</summary>
public class ProgramRequirement : BaseEntity
{
    public int ProgrammeId { get; set; }
    public Programme Programme { get; set; } = default!;
    public string Name { get; set; } = default!;            // "Core", "Mathematics", "Free Electives"
    public RequirementKind Kind { get; set; } = RequirementKind.AllOf;
    public int CreditsRequired { get; set; }                // used by CreditsFrom
    public ICollection<RequirementCourse> Courses { get; set; } = new List<RequirementCourse>();
}
