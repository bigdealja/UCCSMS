using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;
using SMS.Application.Messaging;

namespace SMS.Infrastructure.Messaging;

/// <summary>Sends e-mail over SMTP using the configured host/credentials. Vendor-neutral — point it
/// at the institution's mail server or any SMTP relay (SendGrid, SES, Mailgun, …).</summary>
public class SmtpEmailSender : IEmailSender
{
    private readonly SmtpOptions _opt;
    public SmtpEmailSender(IOptions<MessagingOptions> opt) => _opt = opt.Value.Email.Smtp;
    public string Name => "Smtp";
    public bool IsExternal => true;

    public async Task<DeliveryResult> SendAsync(EmailMessage m, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_opt.Host)) return DeliveryResult.Fail("SMTP host not configured.");
        try
        {
            using var client = new SmtpClient(_opt.Host, _opt.Port) { EnableSsl = _opt.UseSsl };
            if (!string.IsNullOrEmpty(_opt.User)) client.Credentials = new NetworkCredential(_opt.User, _opt.Password);
            using var msg = new MailMessage(_opt.From, m.To, m.Subject, m.Body);
            await client.SendMailAsync(msg, ct);
            return DeliveryResult.Ok($"smtp:{_opt.Host}");
        }
        catch (Exception ex) { return DeliveryResult.Fail(ex.Message); }
    }
}
