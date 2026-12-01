using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.SchoolOps;

/// <summary>School notices / announcements, addressed to an audience, pinned and/or expiring.</summary>
public class NoticeService
{
    private readonly SmsDbContext _db;
    public NoticeService(SmsDbContext db) => _db = db;

    public async Task<Notice> CreateAsync(Notice n, CancellationToken ct = default)
    { _db.Notices.Add(n); await _db.SaveChangesAsync(ct); return n; }

    public async Task SetPinnedAsync(int id, bool pinned, CancellationToken ct = default)
    { var n = await _db.Notices.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new InvalidOperationException("Notice not found."); n.Pinned = pinned; await _db.SaveChangesAsync(ct); }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    { var n = await _db.Notices.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new InvalidOperationException("Notice not found."); n.IsDeleted = true; await _db.SaveChangesAsync(ct); }

    /// <summary>Active (not expired) notices for an audience (All always included), pinned first, then newest.</summary>
    public async Task<IReadOnlyList<Notice>> ActiveAsync(NoticeAudience? audience = null, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var q = _db.Notices.AsNoTracking().Where(n => n.ExpiresUtc == null || n.ExpiresUtc > now);
        if (audience is not null && audience != NoticeAudience.All)
            q = q.Where(n => n.Audience == NoticeAudience.All || n.Audience == audience);
        return await q.OrderByDescending(n => n.Pinned).ThenByDescending(n => n.PublishedUtc).ToListAsync(ct);
    }
}
