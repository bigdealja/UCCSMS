using Microsoft.AspNetCore.Mvc;
using SMS.Api.Auth;
using SMS.Domain.Entities;
using SMS.Infrastructure.SchoolOps;

namespace SMS.Api.Controllers;

[ApiController]
[Route("api/guardians")]
public class GuardiansController : ControllerBase
{
    private readonly GuardianService _svc;
    public GuardiansController(GuardianService svc) => _svc = svc;

    public record GuardianDto(string FirstName, string LastName, string? Email, string? Phone, string? Relationship);
    public record LinkDto(int StudentId, int GuardianId, bool IsPrimary);

    [HttpGet, HasPermission("parents.read")]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await _svc.ListAsync(ct));

    [HttpPost, HasPermission("parents.manage")]
    public async Task<IActionResult> Create(GuardianDto d, CancellationToken ct)
        => Ok(await _svc.CreateAsync(new Guardian { FirstName = d.FirstName, LastName = d.LastName, Email = d.Email, Phone = d.Phone, Relationship = d.Relationship }, ct));

    [HttpPost("link"), HasPermission("parents.manage")]
    public async Task<IActionResult> Link(LinkDto d, CancellationToken ct)
        => Ok(await _svc.LinkAsync(d.StudentId, d.GuardianId, d.IsPrimary, ct));

    // The read-only parent-portal view for one guardian (their children + summary).
    [HttpGet("{guardianId:int}/portal"), HasPermission("parents.read")]
    public async Task<IActionResult> Portal(int guardianId, CancellationToken ct)
        => Ok(await _svc.ParentViewAsync(guardianId, ct));
}
