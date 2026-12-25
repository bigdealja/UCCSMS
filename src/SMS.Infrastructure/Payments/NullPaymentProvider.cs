using SMS.Application.Payments;

namespace SMS.Infrastructure.Payments;

/// <summary>Default: no online gateway. Online payments are disabled; fees are taken at the cashier
/// and recorded manually through Billing. Keeps the module inert until a real gateway is configured.</summary>
public class NullPaymentProvider : IPaymentProvider
{
    public string Name => "None";
    public bool IsConfigured => false;

    public Task<PaymentInitiation> CreateCheckoutAsync(PaymentRequest req, CancellationToken ct = default)
        => throw new InvalidOperationException("Online payments are not configured.");

    public WebhookResult ParseWebhook(string rawBody, IReadOnlyDictionary<string, string> headers)
        => new(false, null, null, false, null, "Online payments are not configured.");
}
