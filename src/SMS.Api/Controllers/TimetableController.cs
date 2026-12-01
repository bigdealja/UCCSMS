using Microsoft.AspNetCore.Mvc;
using SMS.Api.Auth;
using SMS.Domain.Entities;
using SMS.Infrastructure.SchoolOps;

namespace SMS.Api.Controllers;

[ApiController]
[Route("api/timetable")]
public class TimetableController : ControllerBase
{
    private readonly TimetableService _svc;
    public TimetableController(TimetableService svc) => _svc = svc;

    public record SlotDto(int CourseId, int? TermId, DayOfWeek Day, TimeOnly StartTime, TimeOnly EndTime, string? Room, int? StaffFacultyId);

    [HttpGet, HasPermission("timetable.read")]
    public async Task<IActionResult> List([FromQuery] int? termId, [FromQuery] int? courseId, CancellationToken ct)
    {
        var slots = await _svc.ListAsync(termId, courseId, ct);
        return Ok(slots.Select(s => new {
            s.Id, s.CourseId, course = s.Course == null ? null : s.Course.Code + " " + s.Course.Title,
            day = s.Day.ToString(), start = s.StartTime.ToString("HH:mm"), end = s.EndTime.ToString("HH:mm"),
            s.Room, instructor = s.StaffFaculty == null ? null : s.StaffFaculty.FirstName + " " + s.StaffFaculty.LastName
        }));
    }

    [HttpPost, HasPermission("timetable.manage")]
    public async Task<IActionResult> Add(SlotDto d, CancellationToken ct)
        => Ok(await _svc.AddAsync(new TimetableSlot { CourseId = d.CourseId, TermId = d.TermId, Day = d.Day, StartTime = d.StartTime, EndTime = d.EndTime, Room = d.Room, StaffFacultyId = d.StaffFacultyId }, ct));

    [HttpDelete("{id:int}"), HasPermission("timetable.manage")]
    public async Task<IActionResult> Remove(int id, CancellationToken ct) { await _svc.RemoveAsync(id, ct); return NoContent(); }
}
