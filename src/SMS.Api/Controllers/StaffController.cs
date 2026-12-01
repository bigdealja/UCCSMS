using Microsoft.AspNetCore.Mvc;
using SMS.Api.Auth;
using SMS.Domain.Entities;
using SMS.Infrastructure.SchoolOps;

namespace SMS.Api.Controllers;

[ApiController]
[Route("api/staff")]
public class StaffController : ControllerBase
{
    private readonly StaffService _svc;
    public StaffController(StaffService svc) => _svc = svc;

    public record StaffDto(string StaffNumber, string FirstName, string LastName, string? Email, string? Department, string? Title, bool IsActive);

    [HttpGet, HasPermission("staff.read")]
    public async Task<IActionResult> List([FromQuery] bool activeOnly = false, CancellationToken ct = default)
        => Ok(await _svc.ListAsync(activeOnly, ct));

    [HttpPost, HasPermission("staff.manage")]
    public async Task<IActionResult> Create(StaffDto d, CancellationToken ct)
        => Ok(await _svc.CreateAsync(new StaffFaculty { StaffNumber = d.StaffNumber, FirstName = d.FirstName, LastName = d.LastName, Email = d.Email, Department = d.Department, Title = d.Title, IsActive = d.IsActive }, ct));

    [HttpPut("{id:int}"), HasPermission("staff.manage")]
    public async Task<IActionResult> Update(int id, StaffDto d, CancellationToken ct)
        => Ok(await _svc.UpdateAsync(id, new StaffFaculty { FirstName = d.FirstName, LastName = d.LastName, Email = d.Email, Department = d.Department, Title = d.Title, IsActive = d.IsActive }, ct));
}
