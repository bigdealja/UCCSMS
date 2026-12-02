using Microsoft.AspNetCore.Mvc;
using SMS.Api.Auth;
using SMS.Domain.Enums;
using SMS.Infrastructure.Portal;

namespace SMS.Api.Controllers;

/// <summary>Student self-service portal. In production the student id is resolved from the signed-in
/// principal (/me); an explicit id is also accepted for staff/advisors (and the demo admin).</summary>
[ApiController]
[Route("api/portal")]
public class PortalController : ControllerBase
{
    private readonly StudentPortalService _svc;
    public PortalController(StudentPortalService svc) => _svc = svc;

    public record RegDto(int SectionId);
    public record PayDto(int InvoiceId, decimal Amount, PaymentMethod Method, string? Reference);

    [HttpGet("me"), HasPermission("portal.use")]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var id = await _svc.ResolveStudentIdAsync(User.Identity?.Name, ct);
        return id is null ? NotFound(new { message = "No student record is linked to this account." }) : Ok(await _svc.GetAsync(id.Value, ct));
    }

    [HttpGet("{studentId:int}"), HasPermission("portal.use")]
    public async Task<IActionResult> Get(int studentId, CancellationToken ct) => Ok(await _svc.GetAsync(studentId, ct));

    [HttpPost("{studentId:int}/register"), HasPermission("portal.use")]
    public async Task<IActionResult> Register(int studentId, RegDto d, CancellationToken ct)
    { var r = await _svc.RegisterAsync(studentId, d.SectionId, ct); return r.Success ? Ok(r) : BadRequest(r); }

    [HttpPost("{studentId:int}/drop"), HasPermission("portal.use")]
    public async Task<IActionResult> Drop(int studentId, RegDto d, CancellationToken ct)
    { var r = await _svc.DropAsync(studentId, d.SectionId, ct); return r.Success ? Ok(r) : BadRequest(r); }

    [HttpPost("{studentId:int}/pay"), HasPermission("portal.use")]
    public async Task<IActionResult> Pay(int studentId, PayDto d, CancellationToken ct)
    { await _svc.PayInvoiceAsync(d.InvoiceId, d.Amount, d.Method, d.Reference, ct); return NoContent(); }
}
