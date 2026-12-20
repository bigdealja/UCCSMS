using SMS.Domain.Common;
using SMS.Domain.Enums;
namespace SMS.Domain.Entities;

/// <summary>A graduate student's research thesis/dissertation: the spine of postgraduate study,
/// carrying its supervisors, milestones and defense(s).</summary>
public class ThesisProject : BaseEntity
{
    public int StudentId { get; set; }
    public Student Student { get; set; } = default!;
    public string Title { get; set; } = default!;
    public string? Abstract { get; set; }
    public string? ResearchArea { get; set; }
    public ThesisLevel Level { get; set; } = ThesisLevel.Masters;
    public ThesisStatus Status { get; set; } = ThesisStatus.Proposed;
    public DateOnly StartDate { get; set; }
    public DateOnly? TargetCompletionDate { get; set; }

    public List<ThesisSupervision> Supervisions { get; set; } = new();
    public List<ThesisMilestone> Milestones { get; set; } = new();
    public List<ThesisDefense> Defenses { get; set; } = new();
}
