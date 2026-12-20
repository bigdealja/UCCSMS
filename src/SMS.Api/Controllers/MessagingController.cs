using Microsoft.AspNetCore.Mvc;
using SMS.Api.Auth;
using SMS.Infrastructure.Messaging;

namespace SMS.Api.Controllers;

[ApiController]
[Route("api/messaging")]
public class MessagingController : ControllerBase
{
    private readonly NotificationDispatcher _svc;
    public MessagingController(NotificationDispatcher svc) => _svc = svc;

    public record EmailDto(string To, string Subject, string Body);
    public record SmsDto(string To, string Text);

    /// <summary>Which delivery providers are active (and whether they send externally or only log).</summary>
    [HttpGet("providers"), HasPermission("notifications.read")]
    public IActionResult Providers()
    {
        var p = _svc.Providers();
        return Ok(new { email = p.Email, emailExternal = p.EmailExternal, sms = p.Sms, smsExternal = p.SmsExternal });
    }

    [HttpGet("outbox"), HasPermission("notifications.read")]
    public async Task<IActionResult> Outbox([FromQuery] int take, CancellationToken ct)
        => Ok(await _svc.OutboxAsync(take <= 0 ? 50 : take, ct));

    [HttpPost("email"), HasPermission("notifications.send")]
    public async Task<IActionResult> Email(EmailDto d, CancellationToken ct)
        => Ok(await _svc.SendEmailAsync(d.To, d.Subject, d.Body, ct));

    [HttpPost("sms"), HasPermission("notifications.send")]
    public async Task<IActionResult> Sms(SmsDto d, CancellationToken ct)
        => Ok(await _svc.SendSmsAsync(d.To, d.Text, ct));

    [HttpPost("broadcast-notice/{id:int}"), HasPermission("notifications.send")]
    public async Task<IActionResult> Broadcast(int id, CancellationToken ct)
    { try { return Ok(new { recipients = await _svc.BroadcastNoticeAsync(id, ct) }); } catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); } }
}
