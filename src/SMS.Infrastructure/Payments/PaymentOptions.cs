namespace SMS.Infrastructure.Payments;

/// <summary>Configuration for online payments (section "Payments"). Provider is None | Sandbox | Hosted.
/// Secrets (WebhookSecret) come from the environment / secret files, never source.</summary>
public class PaymentOptions
{
    public string Provider { get; set; } = "None";
    public string Currency { get; set; } = "JMD";

    // Hosted gateway (redirect + webhook). Vendor-neutral.
    public string? CheckoutBaseUrl { get; set; }   // e.g. https://gateway.example.com/checkout
    public string? MerchantId { get; set; }
    public string? WebhookSecret { get; set; }     // shared HMAC secret for webhook verification
    public string SignatureHeader { get; set; } = "X-Signature";

    // Sandbox gateway (self-contained, dev/demo only): the SPA page that simulates the gateway.
    public string SandboxCheckoutPath { get; set; } = "/pay";
}
