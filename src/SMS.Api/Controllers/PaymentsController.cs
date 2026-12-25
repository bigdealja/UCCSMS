using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Api.Auth;
using SMS.Domain.Enums;
using SMS.Infrastructure.Payments;

namespace SMS.Api.Controllers;

/// <summary>Online payments: start a hosted checkout, settle from the gateway's signed webhook, and
/// report status to the (login-free) return page. The gateway is provider-agnostic — see IPaymentProvider.</summary>
[ApiController]
[Route("api/payments")]
public class PaymentsController : ControllerBase
{
    private readonly PaymentService _svc;
    public PaymentsController(PaymentService svc) => _svc = svc;

    public record CheckoutDto(string Purpose, int? StudentId, int? InvoiceId, decimal Amount, string? PayerEmail, string? ReturnUrl);
    public record SandboxDto(string Reference, bool Success);

    /// <summary>Tells the UI whether to offer "Pay online", and in what currency.</summary>
    [HttpGet("config"), AllowAnonymous]
    public IActionResult Config() => Ok(new { enabled = _svc.Enabled, provider = _svc.ProviderName, currency = _svc.Currency });

    /// <summary>Begin a checkout. Returns where to send the payer. Requires an account-holder or staff.</summary>
    [HttpPost("checkout"), HasPermission("billing.read")]
    public async Task<IActionResult> Checkout(CheckoutDto d, CancellationToken ct)
    {
        if (!Enum.TryParse<PaymentPurpose>(d.Purpose, true, out var purpose)) return BadRequest("Unknown payment purpose.");
        try
        {
            var r = await _svc.InitiateAsync(purpose, d.StudentId, d.InvoiceId, d.Amount, d.PayerEmail,
                d.ReturnUrl ?? "/billing", ct);
            return Ok(r);
        }
        catch (InvalidOperationException ex) { return BadRequest(ex.Message); }
    }

    /// <summary>Public status for the return page — safe because the reference is unguessable.</summary>
    [HttpGet("{reference}"), AllowAnonymous]
    public async Task<IActionResult> Status(string reference, CancellationToken ct)
    {
        var v = await _svc.GetAsync(reference, ct);
        return v is null ? NotFound() : Ok(v);
    }

    /// <summary>Gateway webhook. Signature is verified inside the provider; an unverifiable call is 400.</summary>
    [HttpPost("webhook"), AllowAnonymous]
    public async Task<IActionResult> Webhook(CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body);
        var body = await reader.ReadToEndAsync(ct);
        var headers = Request.Headers.ToDictionary(h => h.Key, h => h.Value.ToString(), StringComparer.OrdinalIgnoreCase)
            as IReadOnlyDictionary<string, string>;
        var ok = await _svc.HandleWebhookAsync(body, headers, ct);
        return ok ? Ok() : BadRequest("Could not verify webhook.");
    }

    /// <summary>Dev/demo only: the in-app sandbox gateway completes a payment here. Disabled unless the
    /// configured provider is the sandbox.</summary>
    [HttpPost("sandbox/complete"), AllowAnonymous]
    public async Task<IActionResult> SandboxComplete(SandboxDto d, CancellationToken ct)
    {
        if (!string.Equals(_svc.ProviderName, "Sandbox", StringComparison.OrdinalIgnoreCase))
            return NotFound();
        var v = await _svc.CompleteSandboxAsync(d.Reference, d.Success, ct);
        return v is null ? NotFound() : Ok(v);
    }
}
