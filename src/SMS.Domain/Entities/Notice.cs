using SMS.Domain.Common;
using SMS.Domain.Enums;
namespace SMS.Domain.Entities;

/// <summary>A school notice / announcement shown to an audience, optionally pinned and/or expiring.</summary>
public class Notice : BaseEntity
{
    public string Title { get; set; } = default!;
    public string Body { get; set; } = default!;
    public NoticeAudience Audience { get; set; } = NoticeAudience.All;
    public bool Pinned { get; set; }
    public DateTimeOffset PublishedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ExpiresUtc { get; set; }
    public string? PostedBy { get; set; }
}
