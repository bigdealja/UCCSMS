using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.Calendar;

public record RegistrationWindow(DateOnly? AddDropDeadline, DateOnly? WithdrawalDeadline, bool RegistrationOpen, bool WithdrawalOpen);

/// <summary>The academic calendar: dated term events plus the add/drop and withdrawal deadlines that
/// the registration workflow enforces. A null deadline means "no deadline configured" (unrestricted).</summary>
public class AcademicCalendarService
{
    private readonly SmsDbContext _db;
    public AcademicCalendarService(SmsDbContext db) => _db = db;
    static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    public async Task<AcademicCalendarEvent> AddAsync(int termId, string name, CalendarEventType type, DateOnly start, DateOnly? end, string? notes, CancellationToken ct = default)
    {
        if (!await _db.Terms.AnyAsync(t => t.Id == termId, ct)) throw new InvalidOperationException("Term not found.");
        if (end is not null && end < start) throw new InvalidOperationException("End date must be on or after the start date.");
        var e = new AcademicCalendarEvent { TermId = termId, Name = name, Type = type, StartDate = start, EndDate = end, Notes = notes };
        _db.AcademicCalendarEvents.Add(e); await _db.SaveChangesAsync(ct); return e;
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    { var e = await _db.AcademicCalendarEvents.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new InvalidOperationException("Event not found."); e.IsDeleted = true; await _db.SaveChangesAsync(ct); }

    public async Task<IReadOnlyList<AcademicCalendarEvent>> ListAsync(int? termId = null, CancellationToken ct = default)
    {
        var q = _db.AcademicCalendarEvents.AsNoTracking().AsQueryable();
        if (termId is not null) q = q.Where(e => e.TermId == termId);
        return await q.OrderBy(e => e.StartDate).ToListAsync(ct);
    }

    /// <summary>The deadline of a given type for a term (latest, if several).</summary>
    public async Task<DateOnly?> DeadlineAsync(int termId, CalendarEventType type, CancellationToken ct = default)
        => await _db.AcademicCalendarEvents.AsNoTracking().Where(e => e.TermId == termId && e.Type == type)
            .OrderByDescending(e => e.StartDate).Select(e => (DateOnly?)e.StartDate).FirstOrDefaultAsync(ct);

    public async Task<RegistrationWindow> WindowAsync(int termId, CancellationToken ct = default)
    {
        var addDrop = await DeadlineAsync(termId, CalendarEventType.AddDropDeadline, ct);
        var withdrawal = await DeadlineAsync(termId, CalendarEventType.WithdrawalDeadline, ct);
        bool regOpen = addDrop is null || Today <= addDrop.Value;
        bool wdOpen = withdrawal is null || Today <= withdrawal.Value;
        return new RegistrationWindow(addDrop, withdrawal, regOpen, wdOpen);
    }
}
