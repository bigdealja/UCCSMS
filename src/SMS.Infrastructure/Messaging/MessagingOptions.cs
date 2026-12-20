namespace SMS.Infrastructure.Messaging;

public class MessagingOptions
{
    public EmailOptions Email { get; set; } = new();
    public SmsOptions Sms { get; set; } = new();
}
public class EmailOptions { public string Provider { get; set; } = "None"; public SmtpOptions Smtp { get; set; } = new(); }
public class SmtpOptions { public string? Host { get; set; } public int Port { get; set; } = 587; public string? User { get; set; } public string? Password { get; set; } public string From { get; set; } = "no-reply@uccsms.local"; public bool UseSsl { get; set; } = true; }
public class SmsOptions { public string Provider { get; set; } = "None"; public SmsWebhookOptions Webhook { get; set; } = new(); }
public class SmsWebhookOptions { public string? Url { get; set; } public string? AuthHeaderName { get; set; } public string? AuthHeaderValue { get; set; } public string? From { get; set; } }
