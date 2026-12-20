using Microsoft.Extensions.Logging;
using SMS.Application.Messaging;

namespace SMS.Infrastructure.Messaging;

/// <summary>Default SMS "sender": records only, sends nothing.</summary>
public class LoggingSmsSender : ISmsSender
{
    private readonly ILogger<LoggingSmsSender> _log;
    public LoggingSmsSender(ILogger<LoggingSmsSender> log) => _log = log;
    public string Name => "None";
    public bool IsExternal => false;
    public Task<DeliveryResult> SendAsync(SmsMessage m, CancellationToken ct = default)
    {
        _log.LogInformation("[sms:none] To={To}", m.To);
        return Task.FromResult(DeliveryResult.Ok("logged (no provider configured)"));
    }
}
