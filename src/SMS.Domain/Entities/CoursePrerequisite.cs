using SMS.Domain.Common;
namespace SMS.Domain.Entities;

/// <summary>A prerequisite edge: to take <see cref="CourseId"/> a student must first have completed
/// <see cref="RequiresCourseId"/>.</summary>
public class CoursePrerequisite : BaseEntity
{
    public int CourseId { get; set; }
    public Course Course { get; set; } = default!;
    public int RequiresCourseId { get; set; }
    public Course RequiresCourse { get; set; } = default!;
}
