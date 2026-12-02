using Microsoft.AspNetCore.Mvc;
using SMS.Api.Auth;
using SMS.Domain.Enums;
using SMS.Infrastructure.Registration;

namespace SMS.Api.Controllers;

[ApiController]
[Route("api/registration")]
public class RegistrationController : ControllerBase
{
    private readonly RegistrationService _svc;
    public RegistrationController(RegistrationService svc) => _svc = svc;

    public record SectionDto(int CourseId, int TermId, string SectionCode, int Capacity, int? StaffFacultyId);
    public record PrereqDto(int CourseId, int RequiresCourseId);
    public record HoldDto(int StudentId, HoldType Type, string Reason);
    public record RegisterDto(int StudentId, int SectionId);

    // Sections
    [HttpGet("sections"), HasPermission("registration.read")]
    public async Task<IActionResult> Sections([FromQuery] int? termId, CancellationToken ct) => Ok(await _svc.SectionsAsync(termId, ct));

    [HttpPost("sections"), HasPermission("registration.manage")]
    public async Task<IActionResult> AddSection(SectionDto d, CancellationToken ct)
        => Ok(await _svc.AddSectionAsync(d.CourseId, d.TermId, d.SectionCode, d.Capacity, d.StaffFacultyId, ct));

    [HttpPost("sections/{id:int}/open"), HasPermission("registration.manage")]
    public async Task<IActionResult> SetOpen(int id, [FromQuery] bool open, CancellationToken ct) { await _svc.SetSectionOpenAsync(id, open, ct); return NoContent(); }

    [HttpGet("sections/{id:int}/roster"), HasPermission("registration.read")]
    public async Task<IActionResult> Roster(int id, CancellationToken ct) => Ok(await _svc.RosterAsync(id, ct));

    // Prerequisites
    [HttpPost("prerequisites"), HasPermission("registration.manage")]
    public async Task<IActionResult> AddPrereq(PrereqDto d, CancellationToken ct) { await _svc.AddPrerequisiteAsync(d.CourseId, d.RequiresCourseId, ct); return NoContent(); }

    // Holds
    [HttpGet("students/{studentId:int}/holds"), HasPermission("registration.read")]
    public async Task<IActionResult> Holds(int studentId, CancellationToken ct)
    {
        var hs = await _svc.ActiveHoldsAsync(studentId, ct);
        return Ok(hs.Select(h => new { h.Id, type = h.Type.ToString(), h.Reason, h.PlacedBy, h.PlacedUtc }));
    }

    [HttpPost("holds"), HasPermission("registration.manage")]
    public async Task<IActionResult> PlaceHold(HoldDto d, CancellationToken ct) => Ok(await _svc.PlaceHoldAsync(d.StudentId, d.Type, d.Reason, User.Identity?.Name, ct));

    [HttpPost("holds/{id:int}/release"), HasPermission("registration.manage")]
    public async Task<IActionResult> ReleaseHold(int id, CancellationToken ct) { await _svc.ReleaseHoldAsync(id, User.Identity?.Name, ct); return NoContent(); }

    // Register / drop
    [HttpPost("register"), HasPermission("registration.write")]
    public async Task<IActionResult> Register(RegisterDto d, CancellationToken ct)
    {
        var r = await _svc.RegisterAsync(d.StudentId, d.SectionId, ct);
        return r.Success ? Ok(r) : BadRequest(r);
    }

    [HttpPost("drop"), HasPermission("registration.write")]
    public async Task<IActionResult> Drop(RegisterDto d, CancellationToken ct)
    {
        var r = await _svc.DropAsync(d.StudentId, d.SectionId, ct);
        return r.Success ? Ok(r) : BadRequest(r);
    }

    [HttpGet("students/{studentId:int}/schedule"), HasPermission("registration.read")]
    public async Task<IActionResult> Schedule(int studentId, [FromQuery] int termId, CancellationToken ct) => Ok(await _svc.StudentScheduleAsync(studentId, termId, ct));
}
