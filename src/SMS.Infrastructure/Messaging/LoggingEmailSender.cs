using Microsoft.Extensions.Logging;
using SMS.Application.Messaging;

namespace SMS.Infrastructure.Messaging;

/// <summary>Default e-mail "sender": records only, sends nothing. Keeps the system fully functional
/// (and auditable, via the outbox) until a real SMTP/API provider is configured.</summary>
public class LoggingEmailSender : IEmailSender
{
    private readonly ILogger<LoggingEmailSender> _log;
    public LoggingEmailSender(ILogger<LoggingEmailSender> log) => _log = log;
    public string Name => "None";
    public bool IsExternal => false;
    public Task<DeliveryResult> SendAsync(EmailMessage m, CancellationToken ct = default)
    {
        _log.LogInformation("[email:none] To={To} Subject={Subject}", m.To, m.Subject);
        return Task.FromResult(DeliveryResult.Ok("logged (no provider configured)"));
    }
}
