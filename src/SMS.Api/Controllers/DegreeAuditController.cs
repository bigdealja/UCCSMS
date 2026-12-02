using Microsoft.AspNetCore.Mvc;
using SMS.Api.Auth;
using SMS.Domain.Enums;
using SMS.Infrastructure.Curriculum;

namespace SMS.Api.Controllers;

[ApiController]
[Route("api/degree-audit")]
public class DegreeAuditController : ControllerBase
{
    private readonly DegreeAuditService _svc;
    public DegreeAuditController(DegreeAuditService svc) => _svc = svc;

    public record RequirementDto(int ProgrammeId, string Name, RequirementKind Kind, int CreditsRequired, List<int> CourseIds);

    [HttpGet("programmes/{programmeId:int}/requirements"), HasPermission("curriculum.read")]
    public async Task<IActionResult> Requirements(int programmeId, CancellationToken ct)
    {
        var rs = await _svc.ListRequirementsAsync(programmeId, ct);
        return Ok(rs.Select(r => new { r.Id, r.Name, kind = r.Kind.ToString(), r.CreditsRequired,
            courses = r.Courses.Select(c => c.Course == null ? c.CourseId.ToString() : c.Course.Code) }));
    }

    [HttpPost("requirements"), HasPermission("curriculum.manage")]
    public async Task<IActionResult> Add(RequirementDto d, CancellationToken ct)
        => Ok(await _svc.AddRequirementAsync(d.ProgrammeId, d.Name, d.Kind, d.CreditsRequired, d.CourseIds, ct));

    [HttpGet("students/{studentId:int}"), HasPermission("curriculum.read")]
    public async Task<IActionResult> Audit(int studentId, CancellationToken ct) => Ok(await _svc.AuditAsync(studentId, ct));
}
