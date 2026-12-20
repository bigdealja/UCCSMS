using SMS.Domain.Common;
namespace SMS.Domain.Entities;

/// <summary>One submitted evaluation for a course section. Deliberately anonymous — it is NOT linked
/// to the student (see EvaluationCompletion, which records who submitted, separately).</summary>
public class EvaluationResponse : BaseEntity
{
    public int CourseSectionId { get; set; }
    public CourseSection CourseSection { get; set; } = default!;
    public DateTimeOffset SubmittedUtc { get; set; } = DateTimeOffset.UtcNow;
    public ICollection<EvaluationAnswer> Answers { get; set; } = new List<EvaluationAnswer>();
}
