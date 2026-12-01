using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.SchoolOps;

public record ChildSummary(int StudentId, string StudentNumber, string Name, string Status,
    decimal Balance, double AttendanceRate);
public record ParentView(int GuardianId, string GuardianName, IReadOnlyList<ChildSummary> Children);

/// <summary>Parents/guardians and their link to students; also powers the read-only parent portal view.</summary>
public class GuardianService
{
    private readonly SmsDbContext _db;
    public GuardianService(SmsDbContext db) => _db = db;

    public async Task<Guardian> CreateAsync(Guardian g, CancellationToken ct = default)
    { _db.Guardians.Add(g); await _db.SaveChangesAsync(ct); return g; }

    public async Task<StudentGuardian> LinkAsync(int studentId, int guardianId, bool isPrimary, CancellationToken ct = default)
    {
        if (!await _db.Students.AnyAsync(s => s.Id == studentId, ct)) throw new InvalidOperationException("Student not found.");
        if (!await _db.Guardians.AnyAsync(g => g.Id == guardianId, ct)) throw new InvalidOperationException("Guardian not found.");
        var existing = await _db.StudentGuardians.FirstOrDefaultAsync(x => x.StudentId == studentId && x.GuardianId == guardianId, ct);
        if (existing is not null) { existing.IsPrimary = isPrimary; await _db.SaveChangesAsync(ct); return existing; }
        var link = new StudentGuardian { StudentId = studentId, GuardianId = guardianId, IsPrimary = isPrimary };
        _db.StudentGuardians.Add(link); await _db.SaveChangesAsync(ct); return link;
    }

    public async Task<IReadOnlyList<Guardian>> ListAsync(CancellationToken ct = default)
        => await _db.Guardians.AsNoTracking().OrderBy(g => g.LastName).ThenBy(g => g.FirstName).ToListAsync(ct);

    /// <summary>The parent-portal view: each linked child with status, outstanding balance and attendance rate.</summary>
    public async Task<ParentView> ParentViewAsync(int guardianId, CancellationToken ct = default)
    {
        var g = await _db.Guardians.AsNoTracking().FirstOrDefaultAsync(x => x.Id == guardianId, ct)
                ?? throw new InvalidOperationException("Guardian not found.");
        var childIds = await _db.StudentGuardians.AsNoTracking().Where(sg => sg.GuardianId == guardianId).Select(sg => sg.StudentId).ToListAsync(ct);
        var children = new List<ChildSummary>();
        foreach (var sid in childIds)
        {
            var s = await _db.Students.AsNoTracking().FirstOrDefaultAsync(x => x.Id == sid, ct);
            if (s is null) continue;
            var balance = await _db.FinancialTransactions.AsNoTracking().Where(t => t.StudentId == sid).SumAsync(t => (decimal?)t.Amount, ct) ?? 0m;
            var att = await _db.AttendanceRecords.AsNoTracking().Where(a => a.StudentId == sid).ToListAsync(ct);
            int excused = att.Count(a => a.Status == AttendanceStatus.Excused);
            int denom = att.Count - excused;
            double rate = denom == 0 ? 0 : Math.Round(100.0 * att.Count(a => a.Status == AttendanceStatus.Present || a.Status == AttendanceStatus.Late) / denom, 1);
            children.Add(new ChildSummary(sid, s.StudentNumber, $"{s.FirstName} {s.LastName}", s.Status.ToString(), balance, rate));
        }
        return new ParentView(guardianId, $"{g.FirstName} {g.LastName}", children);
    }
}
