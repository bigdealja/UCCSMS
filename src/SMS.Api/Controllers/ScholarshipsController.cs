using Microsoft.AspNetCore.Mvc;
using SMS.Api.Auth;
using SMS.Domain.Enums;
using SMS.Infrastructure.Portal;
using SMS.Infrastructure.Scholarships;

namespace SMS.Api.Controllers;

/// <summary>Scholarship / financial-aid application workflow. Students apply to open schemes and track
/// their applications; finance/registry review and decide. Approval credits the student's account.</summary>
[ApiController]
[Route("api/scholarships")]
public class ScholarshipsController : ControllerBase
{
    private readonly ScholarshipService _svc;
    private readonly StudentPortalService _portal;
    public ScholarshipsController(ScholarshipService svc, StudentPortalService portal) { _svc = svc; _portal = portal; }

    public record SchemeDto(string Name, string? Sponsor, string? Description, decimal Amount, int? TermId, DateOnly? Deadline);
    public record OpenDto(bool Open);
    public record ApplyDto(int SchemeId, string Statement, decimal? AmountRequested);
    public record DecideDto(bool Approve, string? Note, decimal? AmountAwarded);

    // ---- Schemes ----
    [HttpGet("schemes"), HasPermission("scholarships.read")]
    public async Task<ActionResult<IEnumerable<SchemeView>>> Schemes([FromQuery] bool openOnly = false, CancellationToken ct = default)
        => Ok(await _svc.SchemesAsync(openOnly, ct));

    [HttpPost("schemes"), HasPermission("scholarships.manage")]
    public async Task<IActionResult> CreateScheme(SchemeDto d, CancellationToken ct)
    { try { return Ok(await _svc.CreateSchemeAsync(d.Name, d.Sponsor, d.Description, d.Amount, d.TermId, d.Deadline, ct)); }
      catch (InvalidOperationException ex) { return BadRequest(ex.Message); } }

    [HttpPost("schemes/{id:int}/open"), HasPermission("scholarships.manage")]
    public async Task<IActionResult> SetOpen(int id, OpenDto d, CancellationToken ct)
    { try { await _svc.SetSchemeOpenAsync(id, d.Open, ct); return NoContent(); }
      catch (InvalidOperationException ex) { return NotFound(ex.Message); } }

    // ---- Staff review queue ----
    [HttpGet("applications"), HasPermission("scholarships.manage")]
    public async Task<ActionResult<IEnumerable<ApplicationView>>> Applications([FromQuery] string? status, CancellationToken ct = default)
    {
        ScholarshipApplicationStatus? s = Enum.TryParse<ScholarshipApplicationStatus>(status, true, out var parsed) ? parsed : null;
        return Ok(await _svc.QueueAsync(s, ct));
    }

    [HttpPost("{id:int}/review"), HasPermission("scholarships.manage")]
    public async Task<IActionResult> Review(int id, CancellationToken ct)
    { try { await _svc.ReviewAsync(id, User.Identity?.Name, ct); return NoContent(); }
      catch (InvalidOperationException ex) { return BadRequest(ex.Message); } }

    [HttpPost("{id:int}/decide"), HasPermission("scholarships.manage")]
    public async Task<IActionResult> Decide(int id, DecideDto d, CancellationToken ct)
    { try { return Ok(await _svc.DecideAsync(id, d.Approve, User.Identity?.Name, d.Note, d.AmountAwarded, ct)); }
      catch (InvalidOperationException ex) { return BadRequest(ex.Message); } }

    // ---- Student self-service ----
    [HttpGet("my"), HasPermission("scholarships.apply")]
    public async Task<IActionResult> My(CancellationToken ct)
    {
        var sid = await _portal.ResolveStudentIdAsync(User.Identity?.Name, ct);
        return sid is null ? NotFound(new { message = "No student record is linked to this account." })
                           : Ok(await _svc.MyApplicationsAsync(sid.Value, ct));
    }

    [HttpPost("apply"), HasPermission("scholarships.apply")]
    public async Task<IActionResult> Apply(ApplyDto d, CancellationToken ct)
    {
        var sid = await _portal.ResolveStudentIdAsync(User.Identity?.Name, ct);
        if (sid is null) return NotFound(new { message = "No student record is linked to this account." });
        try { var a = await _svc.ApplyAsync(sid.Value, d.SchemeId, d.Statement, d.AmountRequested, ct); return Ok(new { a.Id, a.Status }); }
        catch (InvalidOperationException ex) { return BadRequest(ex.Message); }
    }

    [HttpPost("{id:int}/withdraw"), HasPermission("scholarships.apply")]
    public async Task<IActionResult> Withdraw(int id, CancellationToken ct)
    {
        var sid = await _portal.ResolveStudentIdAsync(User.Identity?.Name, ct);
        if (sid is null) return NotFound();
        try { await _svc.WithdrawAsync(id, sid.Value, ct); return NoContent(); }
        catch (InvalidOperationException ex) { return BadRequest(ex.Message); }
    }
}
