using Microsoft.AspNetCore.Mvc;
using SMS.Api.Auth;
using SMS.Domain.Enums;
using SMS.Infrastructure.SchoolOps;

namespace SMS.Api.Controllers;

[ApiController]
[Route("api/attendance")]
public class AttendanceController : ControllerBase
{
    private readonly AttendanceService _svc;
    public AttendanceController(AttendanceService svc) => _svc = svc;

    public record MarkDto(int StudentId, AttendanceStatus Status, string? Notes);
    public record MarkBatchDto(int CourseId, DateOnly Date, int? TermId, List<MarkDto> Marks);

    [HttpPost("mark"), HasPermission("attendance.manage")]
    public async Task<IActionResult> Mark(MarkBatchDto d, CancellationToken ct)
    {
        var n = await _svc.MarkAsync(d.CourseId, d.Date, d.TermId,
            d.Marks.Select(m => new AttendanceMark(m.StudentId, m.Status, m.Notes)), User.Identity?.Name, ct);
        return Ok(new { marked = n });
    }

    [HttpGet("course/{courseId:int}"), HasPermission("attendance.read")]
    public async Task<IActionResult> ForCourse(int courseId, [FromQuery] DateOnly date, CancellationToken ct)
        => Ok(await _svc.ForCourseDateAsync(courseId, date, ct));

    [HttpGet("student/{studentId:int}/summary"), HasPermission("attendance.read")]
    public async Task<IActionResult> Summary(int studentId, [FromQuery] int? courseId, CancellationToken ct)
        => Ok(await _svc.StudentSummaryAsync(studentId, courseId, ct));
}
