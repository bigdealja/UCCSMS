using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SMS.Application.Payments;

namespace SMS.Infrastructure.Payments;

/// <summary>Production gateway: a vendor-neutral hosted-checkout integration. We redirect the payer to
/// the gateway's page with the order details and an HMAC signature, and settle from the gateway's
/// webhook, whose raw body we verify with the shared secret (HMAC-SHA256). Works with any gateway that
/// follows the common "redirect + signed webhook" pattern; swap it out by implementing IPaymentProvider.</summary>
public class HostedCheckoutPaymentProvider : IPaymentProvider
{
    private readonly PaymentOptions _opt;
    public HostedCheckoutPaymentProvider(IOptions<PaymentOptions> opt) => _opt = opt.Value;

    public string Name => "Hosted";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_opt.CheckoutBaseUrl) && !string.IsNullOrWhiteSpace(_opt.WebhookSecret);

    public Task<PaymentInitiation> CreateCheckoutAsync(PaymentRequest req, CancellationToken ct = default)
    {
        if (!IsConfigured) throw new InvalidOperationException("Hosted payments are not fully configured.");
        var amount = req.Amount.ToString("0.00", CultureInfo.InvariantCulture);
        // Signed query string so the gateway can trust the order it is shown.
        var query = $"merchant={Uri.EscapeDataString(_opt.MerchantId ?? "")}" +
                    $"&order={Uri.EscapeDataString(req.Reference)}" +
                    $"&amount={amount}&currency={Uri.EscapeDataString(req.Currency)}" +
                    $"&return={Uri.EscapeDataString(req.ReturnUrl)}";
        var sig = Sign(query, _opt.WebhookSecret!);
        var sep = _opt.CheckoutBaseUrl!.Contains('?') ? "&" : "?";
        var url = $"{_opt.CheckoutBaseUrl}{sep}{query}&sig={sig}";
        return Task.FromResult(new PaymentInitiation(true, url, req.Reference, "Pending"));
    }

    public WebhookResult ParseWebhook(string rawBody, IReadOnlyDictionary<string, string> headers)
    {
        if (!IsConfigured) return new(false, null, null, false, null, "Not configured.");
        if (string.IsNullOrWhiteSpace(rawBody)) return new(false, null, null, false, null, "Empty body.");

        headers.TryGetValue(_opt.SignatureHeader, out var provided);
        var expected = Sign(rawBody, _opt.WebhookSecret!);
        if (string.IsNullOrEmpty(provided) || !FixedTimeEquals(provided, expected))
            return new(false, null, null, false, null, "Invalid signature.");

        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            var root = doc.RootElement;
            var order = Str(root, "order") ?? Str(root, "reference");
            var status = (Str(root, "status") ?? "").ToLowerInvariant();
            var succeeded = status is "paid" or "succeeded" or "success" or "completed";
            decimal? amount = root.TryGetProperty("amount", out var a)
                ? (a.ValueKind == JsonValueKind.Number ? a.GetDecimal()
                   : decimal.TryParse(a.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var pa) ? pa : null)
                : null;
            var providerRef = Str(root, "id") ?? order;
            return new(true, order, providerRef, succeeded, amount, succeeded ? null : $"status={status}");
        }
        catch (JsonException) { return new(false, null, null, false, null, "Malformed JSON."); }
    }

    static string? Str(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    static string Sign(string payload, string secret)
    {
        using var h = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(h.ComputeHash(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }

    static bool FixedTimeEquals(string a, string b)
    {
        var ba = Encoding.UTF8.GetBytes(a);
        var bb = Encoding.UTF8.GetBytes(b);
        return ba.Length == bb.Length && CryptographicOperations.FixedTimeEquals(ba, bb);
    }
}
