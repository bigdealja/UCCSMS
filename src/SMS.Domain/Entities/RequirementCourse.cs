using SMS.Domain.Common;
namespace SMS.Domain.Entities;

public class RequirementCourse : BaseEntity
{
    public int ProgramRequirementId { get; set; }
    public ProgramRequirement ProgramRequirement { get; set; } = default!;
    public int CourseId { get; set; }
    public Course Course { get; set; } = default!;
}
