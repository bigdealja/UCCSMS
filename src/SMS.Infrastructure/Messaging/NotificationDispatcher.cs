using Microsoft.EntityFrameworkCore;
using SMS.Application.Messaging;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.Messaging;

public record DispatchResult(bool Success, string Provider, string Status, string? Reference, string? Error);

/// <summary>Sends email/SMS through the configured providers and records every attempt in the outbox
/// (the auditable delivery log). Also broadcasts a notice to its audience by e-mail.</summary>
public class NotificationDispatcher
{
    private readonly SmsDbContext _db;
    private readonly IEmailSender _email;
    private readonly ISmsSender _sms;
    public NotificationDispatcher(SmsDbContext db, IEmailSender email, ISmsSender sms) { _db = db; _email = email; _sms = sms; }

    public (string Email, bool EmailExternal, string Sms, bool SmsExternal) Providers() => (_email.Name, _email.IsExternal, _sms.Name, _sms.IsExternal);

    public async Task<DispatchResult> SendEmailAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        var r = await _email.SendAsync(new EmailMessage(to, subject, body), ct);
        var status = !r.Success ? DeliveryStatus.Failed : _email.IsExternal ? DeliveryStatus.Sent : DeliveryStatus.Logged;
        _db.NotificationOutbox.Add(new NotificationOutbox { Channel = DeliveryChannel.Email, To = to, Subject = subject, Body = body, Status = status, Provider = _email.Name, ProviderRef = r.ProviderRef, Error = r.Error });
        await _db.SaveChangesAsync(ct);
        return new DispatchResult(r.Success, _email.Name, status.ToString(), r.ProviderRef, r.Error);
    }

    public async Task<DispatchResult> SendSmsAsync(string to, string text, CancellationToken ct = default)
    {
        var r = await _sms.SendAsync(new SmsMessage(to, text), ct);
        var status = !r.Success ? DeliveryStatus.Failed : _sms.IsExternal ? DeliveryStatus.Sent : DeliveryStatus.Logged;
        _db.NotificationOutbox.Add(new NotificationOutbox { Channel = DeliveryChannel.Sms, To = to, Body = text, Status = status, Provider = _sms.Name, ProviderRef = r.ProviderRef, Error = r.Error });
        await _db.SaveChangesAsync(ct);
        return new DispatchResult(r.Success, _sms.Name, status.ToString(), r.ProviderRef, r.Error);
    }

    /// <summary>E-mail a notice to the students it is addressed to (those with an e-mail on file).</summary>
    public async Task<int> BroadcastNoticeAsync(int noticeId, CancellationToken ct = default)
    {
        var notice = await _db.Notices.AsNoTracking().FirstOrDefaultAsync(n => n.Id == noticeId, ct) ?? throw new InvalidOperationException("Notice not found.");
        if (notice.Audience is not (NoticeAudience.All or NoticeAudience.Students)) return 0;
        var recipients = await _db.Students.AsNoTracking().Where(s => s.Email != null && s.Status == StudentStatus.Active).Select(s => s.Email!).ToListAsync(ct);
        foreach (var to in recipients) await SendEmailAsync(to, notice.Title, notice.Body, ct);
        return recipients.Count;
    }

    public async Task<IReadOnlyList<NotificationOutbox>> OutboxAsync(int take = 50, CancellationToken ct = default)
        => await _db.NotificationOutbox.AsNoTracking().OrderByDescending(x => x.SentUtc).Take(take).ToListAsync(ct);
}
