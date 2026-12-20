using SMS.Domain.Common;
using SMS.Domain.Enums;
namespace SMS.Domain.Entities;

/// <summary>A dated checkpoint in a thesis (proposal defense, literature review, data collection,
/// draft, submission, …) — tracked to completion.</summary>
public class ThesisMilestone : BaseEntity
{
    public int ThesisProjectId { get; set; }
    public ThesisProject ThesisProject { get; set; } = default!;
    public string Name { get; set; } = default!;
    public DateOnly DueDate { get; set; }
    public DateOnly? CompletedDate { get; set; }
    public MilestoneStatus Status { get; set; } = MilestoneStatus.Pending;
    public string? Notes { get; set; }
}
