using SMS.Domain.Common;
using SMS.Domain.Enums;
namespace SMS.Domain.Entities;

/// <summary>A configurable course/instructor evaluation question (a 1–5 rating or a free-text prompt).</summary>
public class EvaluationQuestion : BaseEntity
{
    public string Text { get; set; } = default!;
    public EvalQuestionType Type { get; set; } = EvalQuestionType.Rating;
    public int SortOrder { get; set; }
    public bool Active { get; set; } = true;
}
