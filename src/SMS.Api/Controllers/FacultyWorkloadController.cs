using Microsoft.AspNetCore.Mvc;
using SMS.Api.Auth;
using SMS.Infrastructure.Faculty;

namespace SMS.Api.Controllers;

[ApiController]
[Route("api/faculty")]
public class FacultyWorkloadController : ControllerBase
{
    private readonly FacultyWorkloadService _svc;
    public FacultyWorkloadController(FacultyWorkloadService svc) => _svc = svc;

    public record AssignDto(int SectionId, int? StaffFacultyId);

    [HttpGet("workload"), HasPermission("workload.read")]
    public async Task<IActionResult> Workload([FromQuery] int termId, CancellationToken ct) => Ok(await _svc.WorkloadAsync(termId, ct));

    [HttpGet("sections"), HasPermission("workload.read")]
    public async Task<IActionResult> Sections([FromQuery] int termId, CancellationToken ct) => Ok(await _svc.SectionsAsync(termId, ct));

    [HttpPost("assign"), HasPermission("workload.manage")]
    public async Task<IActionResult> Assign(AssignDto d, CancellationToken ct) { await _svc.AssignInstructorAsync(d.SectionId, d.StaffFacultyId, ct); return NoContent(); }
}
