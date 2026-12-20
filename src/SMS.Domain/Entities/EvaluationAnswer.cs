using SMS.Domain.Common;
namespace SMS.Domain.Entities;

public class EvaluationAnswer : BaseEntity
{
    public int EvaluationResponseId { get; set; }
    public EvaluationResponse EvaluationResponse { get; set; } = default!;
    public int EvaluationQuestionId { get; set; }
    public EvaluationQuestion EvaluationQuestion { get; set; } = default!;
    public int? Rating { get; set; }    // 1..5 for rating questions
    public string? Text { get; set; }   // for text questions
}
