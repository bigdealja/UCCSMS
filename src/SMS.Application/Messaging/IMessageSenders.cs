namespace SMS.Application.Messaging;

public record EmailMessage(string To, string Subject, string Body);
public record SmsMessage(string To, string Text);
public record DeliveryResult(bool Success, string? ProviderRef, string? Error)
{
    public static DeliveryResult Ok(string? reference) => new(true, reference, null);
    public static DeliveryResult Fail(string error) => new(false, null, error);
}

/// <summary>Pluggable e-mail sender. The app depends only on this interface; the SMTP/API provider is
/// chosen by configuration (None = logged only). Same pattern as the accounting/CRM integrations.</summary>
public interface IEmailSender
{
    string Name { get; }        // "None" | "Smtp" | ...
    bool IsExternal { get; }    // false for the no-op/logging sender
    Task<DeliveryResult> SendAsync(EmailMessage message, CancellationToken ct = default);
}

/// <summary>Pluggable SMS sender (None = logged only, or an HTTPS gateway webhook).</summary>
public interface ISmsSender
{
    string Name { get; }
    bool IsExternal { get; }
    Task<DeliveryResult> SendAsync(SmsMessage message, CancellationToken ct = default);
}
