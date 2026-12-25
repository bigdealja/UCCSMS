namespace SMS.Application.Payments;

/// <summary>What the caller wants the gateway to collect. <see cref="Reference"/> is our own
/// PaymentIntent reference, carried to the gateway and echoed back so we can reconcile.</summary>
public record PaymentRequest(string Reference, decimal Amount, string Currency, string Description,
    string ReturnUrl, string? PayerEmail);

/// <summary>The gateway's answer to "start a checkout": where to send the payer, and the gateway's
/// own id for the transaction.</summary>
public record PaymentInitiation(bool Redirect, string? RedirectUrl, string? ProviderReference, string Status);

/// <summary>A parsed, verified gateway callback. <see cref="Verified"/> is false when the signature
/// doesn't check out — the caller must then ignore it. <see cref="Reference"/> maps back to our intent.</summary>
public record WebhookResult(bool Verified, string? Reference, string? ProviderReference,
    bool Succeeded, decimal? Amount, string? Error);

/// <summary>A payment gateway, abstracted so the institution can switch vendor (Fygaro, WiPay, Stripe,
/// a bank's hosted page, …) without touching the billing code — exactly like the accounting, CRM, HR
/// and messaging integrations. The default implementation is "None" (online payments disabled).</summary>
public interface IPaymentProvider
{
    string Name { get; }
    /// <summary>False means online payments are off; the UI hides "Pay online" and checkout is refused.</summary>
    bool IsConfigured { get; }
    /// <summary>Begin a hosted checkout for the given request.</summary>
    Task<PaymentInitiation> CreateCheckoutAsync(PaymentRequest req, CancellationToken ct = default);
    /// <summary>Verify and parse a gateway webhook. Pure/synchronous: just signature + body.</summary>
    WebhookResult ParseWebhook(string rawBody, IReadOnlyDictionary<string, string> headers);
}
