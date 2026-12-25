using Microsoft.Extensions.Options;
using SMS.Application.Payments;

namespace SMS.Infrastructure.Payments;

/// <summary>A self-contained gateway for development and demos: no external service. Checkout redirects
/// to an in-app sandbox page where the payment can be completed or failed on demand, which settles the
/// intent through the sandbox completion endpoint. Never use outside dev — it takes no real money and
/// requires no signature.</summary>
public class SandboxPaymentProvider : IPaymentProvider
{
    private readonly PaymentOptions _opt;
    public SandboxPaymentProvider(IOptions<PaymentOptions> opt) => _opt = opt.Value;

    public string Name => "Sandbox";
    public bool IsConfigured => true;

    public Task<PaymentInitiation> CreateCheckoutAsync(PaymentRequest req, CancellationToken ct = default)
    {
        var url = $"{_opt.SandboxCheckoutPath}?ref={Uri.EscapeDataString(req.Reference)}";
        return Task.FromResult(new PaymentInitiation(true, url, "SBX-" + req.Reference, "Pending"));
    }

    // The sandbox settles via POST /api/payments/sandbox/complete, not a webhook.
    public WebhookResult ParseWebhook(string rawBody, IReadOnlyDictionary<string, string> headers)
        => new(false, null, null, false, null, "Sandbox payments complete via the sandbox endpoint.");
}
