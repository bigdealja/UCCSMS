using Microsoft.AspNetCore.Mvc;
using SMS.Api.Auth;
using SMS.Domain.Enums;
using SMS.Infrastructure.Calendar;

namespace SMS.Api.Controllers;

[ApiController]
[Route("api/calendar")]
public class CalendarController : ControllerBase
{
    private readonly AcademicCalendarService _svc;
    public CalendarController(AcademicCalendarService svc) => _svc = svc;

    public record EventDto(int TermId, string Name, CalendarEventType Type, DateOnly StartDate, DateOnly? EndDate, string? Notes);

    [HttpGet, HasPermission("calendar.read")]
    public async Task<IActionResult> List([FromQuery] int? termId, CancellationToken ct)
    {
        var events = await _svc.ListAsync(termId, ct);
        return Ok(events.Select(e => new { e.Id, e.TermId, e.Name, type = e.Type.ToString(), e.StartDate, e.EndDate, e.Notes }));
    }

    [HttpGet("window/{termId:int}"), HasPermission("calendar.read")]
    public async Task<IActionResult> Window(int termId, CancellationToken ct) => Ok(await _svc.WindowAsync(termId, ct));

    [HttpPost, HasPermission("calendar.manage")]
    public async Task<IActionResult> Add(EventDto d, CancellationToken ct)
        => Ok(await _svc.AddAsync(d.TermId, d.Name, d.Type, d.StartDate, d.EndDate, d.Notes, ct));

    [HttpDelete("{id:int}"), HasPermission("calendar.manage")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) { await _svc.DeleteAsync(id, ct); return NoContent(); }
}
