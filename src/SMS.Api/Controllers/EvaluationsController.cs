using Microsoft.AspNetCore.Mvc;
using SMS.Api.Auth;
using SMS.Domain.Enums;
using SMS.Infrastructure.Evaluations;

namespace SMS.Api.Controllers;

[ApiController]
[Route("api/evaluations")]
public class EvaluationsController : ControllerBase
{
    private readonly EvaluationService _svc;
    public EvaluationsController(EvaluationService svc) => _svc = svc;

    public record QuestionDto(string Text, EvalQuestionType Type);
    public record AnswerDto(int QuestionId, int? Rating, string? Text);
    public record SubmitDto(int StudentId, List<AnswerDto> Answers);

    [HttpGet("questions")]  // open to any authenticated user so the form can render
    public async Task<IActionResult> Questions(CancellationToken ct)
    {
        var qs = await _svc.QuestionsAsync(true, ct);
        return Ok(qs.Select(q => new { q.Id, q.Text, type = q.Type.ToString() }));
    }

    [HttpPost("questions"), HasPermission("evaluations.manage")]
    public async Task<IActionResult> AddQuestion(QuestionDto d, CancellationToken ct) => Ok(await _svc.AddQuestionAsync(d.Text, d.Type, ct));

    [HttpGet("sections/{sectionId:int}/completed/{studentId:int}"), HasPermission("evaluations.submit")]
    public async Task<IActionResult> Completed(int sectionId, int studentId, CancellationToken ct)
        => Ok(new { completed = await _svc.HasCompletedAsync(sectionId, studentId, ct) });

    [HttpPost("sections/{sectionId:int}/submit"), HasPermission("evaluations.submit")]
    public async Task<IActionResult> Submit(int sectionId, SubmitDto d, CancellationToken ct)
    {
        try { await _svc.SubmitAsync(sectionId, d.StudentId, d.Answers.Select(a => new AnswerInput(a.QuestionId, a.Rating, a.Text)), ct); return NoContent(); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("sections/{sectionId:int}/results"), HasPermission("evaluations.read")]
    public async Task<IActionResult> Results(int sectionId, CancellationToken ct) => Ok(await _svc.ResultsAsync(sectionId, ct));
}
