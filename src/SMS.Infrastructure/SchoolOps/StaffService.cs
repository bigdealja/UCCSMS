using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.SchoolOps;

/// <summary>Teacher / staff directory management.</summary>
public class StaffService
{
    private readonly SmsDbContext _db;
    public StaffService(SmsDbContext db) => _db = db;

    public async Task<StaffFaculty> CreateAsync(StaffFaculty s, CancellationToken ct = default)
    {
        if (await _db.StaffFaculty.AnyAsync(x => x.StaffNumber == s.StaffNumber, ct))
            throw new InvalidOperationException($"Staff number '{s.StaffNumber}' already exists.");
        _db.StaffFaculty.Add(s); await _db.SaveChangesAsync(ct); return s;
    }

    public async Task<StaffFaculty> UpdateAsync(int id, StaffFaculty patch, CancellationToken ct = default)
    {
        var s = await _db.StaffFaculty.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new InvalidOperationException("Staff not found.");
        s.FirstName = patch.FirstName; s.LastName = patch.LastName; s.Email = patch.Email;
        s.Department = patch.Department; s.Title = patch.Title; s.IsActive = patch.IsActive; s.IsFaculty = patch.IsFaculty;
        await _db.SaveChangesAsync(ct); return s;
    }

    public async Task<IReadOnlyList<StaffFaculty>> ListAsync(bool activeOnly = false, CancellationToken ct = default)
    {
        var q = _db.StaffFaculty.AsNoTracking().AsQueryable();
        if (activeOnly) q = q.Where(s => s.IsActive);
        return await q.OrderBy(s => s.LastName).ThenBy(s => s.FirstName).ToListAsync(ct);
    }
}
