using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.SchoolOps;

public record AttendanceMark(int StudentId, AttendanceStatus Status, string? Notes = null);
public record AttendanceSummary(int StudentId, int Present, int Late, int Absent, int Excused, int Total, double AttendanceRate);

/// <summary>Daily class attendance: mark a roster for a course/date and report attendance rates.</summary>
public class AttendanceService
{
    private readonly SmsDbContext _db;
    public AttendanceService(SmsDbContext db) => _db = db;

    /// <summary>Upsert attendance for several students for one course on one date (idempotent per student).</summary>
    public async Task<int> MarkAsync(int courseId, DateOnly date, int? termId, IEnumerable<AttendanceMark> marks, string? recordedBy = null, CancellationToken ct = default)
    {
        if (!await _db.Courses.AnyAsync(c => c.Id == courseId, ct)) throw new InvalidOperationException("Course not found.");
        var list = marks.ToList();
        var ids = list.Select(m => m.StudentId).ToHashSet();
        var existing = await _db.AttendanceRecords
            .Where(a => a.CourseId == courseId && a.Date == date && ids.Contains(a.StudentId)).ToListAsync(ct);
        foreach (var m in list)
        {
            var row = existing.FirstOrDefault(a => a.StudentId == m.StudentId);
            if (row is null)
                _db.AttendanceRecords.Add(new AttendanceRecord { StudentId = m.StudentId, CourseId = courseId, TermId = termId, Date = date, Status = m.Status, Notes = m.Notes, RecordedBy = recordedBy });
            else { row.Status = m.Status; row.Notes = m.Notes; row.RecordedBy = recordedBy; }
        }
        await _db.SaveChangesAsync(ct);
        return list.Count;
    }

    public async Task<IReadOnlyList<AttendanceRecord>> ForCourseDateAsync(int courseId, DateOnly date, CancellationToken ct = default)
        => await _db.AttendanceRecords.AsNoTracking().Where(a => a.CourseId == courseId && a.Date == date).ToListAsync(ct);

    public async Task<AttendanceSummary> StudentSummaryAsync(int studentId, int? courseId = null, CancellationToken ct = default)
    {
        var q = _db.AttendanceRecords.AsNoTracking().Where(a => a.StudentId == studentId);
        if (courseId is not null) q = q.Where(a => a.CourseId == courseId);
        var rows = await q.ToListAsync(ct);
        int present = rows.Count(r => r.Status == AttendanceStatus.Present);
        int late = rows.Count(r => r.Status == AttendanceStatus.Late);
        int absent = rows.Count(r => r.Status == AttendanceStatus.Absent);
        int excused = rows.Count(r => r.Status == AttendanceStatus.Excused);
        int total = rows.Count;
        // Present and Late count as attended; Excused is neutral (excluded from the denominator).
        int denom = total - excused;
        double rate = denom == 0 ? 0 : Math.Round(100.0 * (present + late) / denom, 1);
        return new AttendanceSummary(studentId, present, late, absent, excused, total, rate);
    }
}
