using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.SchoolOps;

/// <summary>Weekly class timetable: recurring course slots by weekday/time/room/instructor.</summary>
public class TimetableService
{
    private readonly SmsDbContext _db;
    public TimetableService(SmsDbContext db) => _db = db;

    public async Task<TimetableSlot> AddAsync(TimetableSlot slot, CancellationToken ct = default)
    {
        if (!await _db.Courses.AnyAsync(c => c.Id == slot.CourseId, ct)) throw new InvalidOperationException("Course not found.");
        if (slot.EndTime <= slot.StartTime) throw new InvalidOperationException("End time must be after start time.");
        _db.TimetableSlots.Add(slot);
        await _db.SaveChangesAsync(ct);
        return slot;
    }

    public async Task RemoveAsync(int id, CancellationToken ct = default)
    {
        var s = await _db.TimetableSlots.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new InvalidOperationException("Slot not found.");
        s.IsDeleted = true; await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<TimetableSlot>> ListAsync(int? termId = null, int? courseId = null, CancellationToken ct = default)
    {
        var q = _db.TimetableSlots.AsNoTracking().Include(s => s.Course).Include(s => s.StaffFaculty).AsQueryable();
        if (termId is not null) q = q.Where(s => s.TermId == termId);
        if (courseId is not null) q = q.Where(s => s.CourseId == courseId);
        return await q.OrderBy(s => s.Day).ThenBy(s => s.StartTime).ToListAsync(ct);
    }
}
