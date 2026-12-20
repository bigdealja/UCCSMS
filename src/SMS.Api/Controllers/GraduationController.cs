using Microsoft.AspNetCore.Mvc;
using SMS.Api.Auth;
using SMS.Infrastructure.Graduation;

namespace SMS.Api.Controllers;

[ApiController]
[Route("api/graduation")]
public class GraduationController : ControllerBase
{
    private readonly GraduationService _svc;
    public GraduationController(GraduationService svc) => _svc = svc;

    public record ApplyDto(int StudentId, int TermId);
    public record ConvocationDto(string Name, DateOnly Date, string? Venue);
    public record AssignDto(int ApplicationId, int ConvocationId);
    public record DeclineDto(string? Notes);

    [HttpGet("applications"), HasPermission("graduation.read")]
    public async Task<IActionResult> Applications([FromQuery] int? termId, CancellationToken ct) => Ok(await _svc.ApplicationsAsync(termId, ct));

    [HttpGet("students/{studentId:int}/clearance"), HasPermission("graduation.read")]
    public async Task<IActionResult> Clearance(int studentId, CancellationToken ct) => Ok(await _svc.ClearanceAsync(studentId, ct));

    [HttpPost("apply"), HasPermission("graduation.apply")]
    public async Task<IActionResult> Apply(ApplyDto d, CancellationToken ct)
    { try { return Ok(await _svc.ApplyAsync(d.StudentId, d.TermId, ct)); } catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); } }

    [HttpPost("applications/{id:int}/approve"), HasPermission("graduation.manage")]
    public async Task<IActionResult> Approve(int id, [FromQuery] bool force, CancellationToken ct)
    { try { return Ok(await _svc.ApproveAsync(id, User.Identity?.Name, force, ct)); } catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); } }

    [HttpPost("applications/{id:int}/decline"), HasPermission("graduation.manage")]
    public async Task<IActionResult> Decline(int id, DeclineDto d, CancellationToken ct) { await _svc.DeclineAsync(id, User.Identity?.Name, d.Notes, ct); return NoContent(); }

    [HttpGet("convocations"), HasPermission("graduation.read")]
    public async Task<IActionResult> Convocations(CancellationToken ct) => Ok(await _svc.ConvocationsAsync(ct));

    [HttpPost("convocations"), HasPermission("graduation.manage")]
    public async Task<IActionResult> CreateConvocation(ConvocationDto d, CancellationToken ct) => Ok(await _svc.CreateConvocationAsync(d.Name, d.Date, d.Venue, ct));

    [HttpPost("assign"), HasPermission("graduation.manage")]
    public async Task<IActionResult> Assign(AssignDto d, CancellationToken ct) { await _svc.AssignToConvocationAsync(d.ApplicationId, d.ConvocationId, ct); return NoContent(); }
}
