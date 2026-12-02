using Microsoft.AspNetCore.Mvc;
using SMS.Api.Auth;
using SMS.Infrastructure.AcademicRecords;

namespace SMS.Api.Controllers;

[ApiController]
[Route("api/academic-record")]
public class AcademicRecordController : ControllerBase
{
    private readonly AcademicRecordService _svc;
    public AcademicRecordController(AcademicRecordService svc) => _svc = svc;

    [HttpGet("{studentId:int}"), HasPermission("transcripts.read")]
    public async Task<IActionResult> Record(int studentId, CancellationToken ct)
    { try { return Ok(await _svc.BuildAsync(studentId, ct)); } catch (InvalidOperationException ex) { return NotFound(ex.Message); } }

    [HttpGet("{studentId:int}/standing"), HasPermission("transcripts.read")]
    public async Task<IActionResult> Standing(int studentId, CancellationToken ct)
    { try { return Ok(new { standing = await _svc.CurrentStandingAsync(studentId, ct) }); } catch (InvalidOperationException ex) { return NotFound(ex.Message); } }
}
