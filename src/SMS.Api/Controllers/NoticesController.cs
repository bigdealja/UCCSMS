using Microsoft.AspNetCore.Mvc;
using SMS.Api.Auth;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.SchoolOps;

namespace SMS.Api.Controllers;

[ApiController]
[Route("api/notices")]
public class NoticesController : ControllerBase
{
    private readonly NoticeService _svc;
    public NoticesController(NoticeService svc) => _svc = svc;

    public record NoticeDto(string Title, string Body, NoticeAudience Audience, bool Pinned, DateTimeOffset? ExpiresUtc);

    [HttpGet, HasPermission("notices.read")]
    public async Task<IActionResult> Active([FromQuery] NoticeAudience? audience, CancellationToken ct)
    {
        var ns = await _svc.ActiveAsync(audience, ct);
        return Ok(ns.Select(n => new { n.Id, n.Title, n.Body, audience = n.Audience.ToString(), n.Pinned, n.PublishedUtc, n.ExpiresUtc }));
    }

    [HttpPost, HasPermission("notices.manage")]
    public async Task<IActionResult> Create(NoticeDto d, CancellationToken ct)
        => Ok(await _svc.CreateAsync(new Notice { Title = d.Title, Body = d.Body, Audience = d.Audience, Pinned = d.Pinned, ExpiresUtc = d.ExpiresUtc, PostedBy = User.Identity?.Name }, ct));

    [HttpPost("{id:int}/pin"), HasPermission("notices.manage")]
    public async Task<IActionResult> Pin(int id, [FromQuery] bool pinned, CancellationToken ct) { await _svc.SetPinnedAsync(id, pinned, ct); return NoContent(); }

    [HttpDelete("{id:int}"), HasPermission("notices.manage")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) { await _svc.DeleteAsync(id, ct); return NoContent(); }
}
