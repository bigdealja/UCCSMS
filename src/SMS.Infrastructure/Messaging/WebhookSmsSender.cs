using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SMS.Application.Messaging;

namespace SMS.Infrastructure.Messaging;

/// <summary>Sends SMS by POSTing JSON {to, from, text} to any configured HTTPS gateway webhook —
/// vendor-neutral (Twilio-compatible proxy, an aggregator, or a custom endpoint).</summary>
public class WebhookSmsSender : ISmsSender
{
    private readonly HttpClient _http;
    private readonly SmsWebhookOptions _opt;
    public WebhookSmsSender(HttpClient http, IOptions<MessagingOptions> opt)
    {
        _opt = opt.Value.Sms.Webhook; _http = http;
        if (!string.IsNullOrEmpty(_opt.AuthHeaderName) && !string.IsNullOrEmpty(_opt.AuthHeaderValue))
            _http.DefaultRequestHeaders.TryAddWithoutValidation(_opt.AuthHeaderName, _opt.AuthHeaderValue);
    }
    public string Name => "Webhook";
    public bool IsExternal => true;

    public async Task<DeliveryResult> SendAsync(SmsMessage m, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_opt.Url)) return DeliveryResult.Fail("SMS webhook URL not configured.");
        try
        {
            var payload = JsonSerializer.Serialize(new { to = m.To, from = _opt.From, text = m.Text });
            var resp = await _http.PostAsync(_opt.Url, new StringContent(payload, Encoding.UTF8, "application/json"), ct);
            return resp.IsSuccessStatusCode ? DeliveryResult.Ok($"webhook:{(int)resp.StatusCode}") : DeliveryResult.Fail($"Webhook returned {(int)resp.StatusCode}.");
        }
        catch (Exception ex) { return DeliveryResult.Fail(ex.Message); }
    }
}
