using Microsoft.AspNetCore.Mvc;
using SMS.Api.Auth;
using SMS.Domain.Enums;
using SMS.Infrastructure.Thesis;

namespace SMS.Api.Controllers;

[ApiController]
[Route("api/thesis")]
public class ThesisController : ControllerBase
{
    private readonly ThesisService _svc;
    public ThesisController(ThesisService svc) => _svc = svc;

    public record CreateDto(int StudentId, string Title, ThesisLevel Level, string? ResearchArea, DateOnly StartDate, DateOnly? TargetCompletionDate, int PrimarySupervisorId);
    public record StatusDto(ThesisStatus Status);
    public record SupervisorDto(int SupervisorId, SupervisionRole Role);
    public record MilestoneDto(string Name, DateOnly DueDate);
    public record CompleteDto(DateOnly? CompletedDate, string? Notes);
    public record DefenseDto(DateTimeOffset ScheduledUtc, string? Venue, string? Panel);
    public record OutcomeDto(DefenseOutcome Outcome, string? Notes);

    [HttpGet("projects"), HasPermission("thesis.read")]
    public async Task<IActionResult> Projects([FromQuery] ThesisStatus? status, [FromQuery] int? supervisorId, CancellationToken ct)
        => Ok(await _svc.ProjectsAsync(status, supervisorId, ct));

    [HttpGet("projects/{id:int}"), HasPermission("thesis.read")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    { var d = await _svc.GetAsync(id, ct); return d is null ? NotFound() : Ok(d); }

    [HttpGet("supervisor-load"), HasPermission("thesis.read")]
    public async Task<IActionResult> Load(CancellationToken ct) => Ok(await _svc.SupervisorLoadAsync(ct));

    [HttpPost("projects"), HasPermission("thesis.manage")]
    public async Task<IActionResult> Create(CreateDto d, CancellationToken ct)
    { try { return Ok(await _svc.CreateAsync(d.StudentId, d.Title, d.Level, d.ResearchArea, d.StartDate, d.TargetCompletionDate, d.PrimarySupervisorId, ct)); } catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); } }

    [HttpPost("projects/{id:int}/status"), HasPermission("thesis.manage")]
    public async Task<IActionResult> SetStatus(int id, StatusDto d, CancellationToken ct)
    { try { return Ok(await _svc.SetStatusAsync(id, d.Status, ct)); } catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); } }

    [HttpPost("projects/{id:int}/supervisors"), HasPermission("thesis.manage")]
    public async Task<IActionResult> AddSupervisor(int id, SupervisorDto d, CancellationToken ct)
    { try { return Ok(await _svc.AddSupervisorAsync(id, d.SupervisorId, d.Role, ct)); } catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); } }

    [HttpDelete("supervisors/{supervisionId:int}"), HasPermission("thesis.manage")]
    public async Task<IActionResult> RemoveSupervisor(int supervisionId, CancellationToken ct)
    { try { await _svc.RemoveSupervisorAsync(supervisionId, ct); return NoContent(); } catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); } }

    [HttpPost("projects/{id:int}/milestones"), HasPermission("thesis.supervise")]
    public async Task<IActionResult> AddMilestone(int id, MilestoneDto d, CancellationToken ct)
    { try { return Ok(await _svc.AddMilestoneAsync(id, d.Name, d.DueDate, ct)); } catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); } }

    [HttpPost("milestones/{milestoneId:int}/complete"), HasPermission("thesis.supervise")]
    public async Task<IActionResult> CompleteMilestone(int milestoneId, CompleteDto d, CancellationToken ct)
    { try { return Ok(await _svc.CompleteMilestoneAsync(milestoneId, d.CompletedDate, d.Notes, ct)); } catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); } }

    [HttpPost("projects/{id:int}/defenses"), HasPermission("thesis.manage")]
    public async Task<IActionResult> ScheduleDefense(int id, DefenseDto d, CancellationToken ct)
    { try { return Ok(await _svc.ScheduleDefenseAsync(id, d.ScheduledUtc, d.Venue, d.Panel, ct)); } catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); } }

    [HttpPost("defenses/{defenseId:int}/outcome"), HasPermission("thesis.manage")]
    public async Task<IActionResult> RecordOutcome(int defenseId, OutcomeDto d, CancellationToken ct)
    { try { return Ok(await _svc.RecordOutcomeAsync(defenseId, d.Outcome, User.Identity?.Name, d.Notes, ct)); } catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); } }
}
