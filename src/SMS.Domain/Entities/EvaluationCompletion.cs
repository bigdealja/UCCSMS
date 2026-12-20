using SMS.Domain.Common;
namespace SMS.Domain.Entities;

/// <summary>Records that a student has completed the evaluation for a section — used only to prevent
/// a second submission, and kept separate from the (anonymous) response so answers can't be traced back.</summary>
public class EvaluationCompletion : BaseEntity
{
    public int CourseSectionId { get; set; }
    public CourseSection CourseSection { get; set; } = default!;
    public int StudentId { get; set; }
    public Student Student { get; set; } = default!;
}
