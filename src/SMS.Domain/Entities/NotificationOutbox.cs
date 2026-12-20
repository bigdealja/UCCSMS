using SMS.Domain.Common;
using SMS.Domain.Enums;
namespace SMS.Domain.Entities;

/// <summary>An auditable record of every outbound message (email/SMS) the system attempted — the
/// delivery log, independent of whether a real provider is configured.</summary>
public class NotificationOutbox : BaseEntity
{
    public DeliveryChannel Channel { get; set; }
    public string To { get; set; } = default!;
    public string? Subject { get; set; }
    public string Body { get; set; } = default!;
    public DeliveryStatus Status { get; set; }
    public string Provider { get; set; } = default!;
    public string? ProviderRef { get; set; }
    public string? Error { get; set; }
    public DateTimeOffset SentUtc { get; set; } = DateTimeOffset.UtcNow;
}
