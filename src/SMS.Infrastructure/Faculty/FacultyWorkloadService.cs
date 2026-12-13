using Microsoft.EntityFrameworkCore;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;
using SMS.Infrastructure.Registration;

namespace SMS.Infrastructure.Faculty;

public record InstructorWorkload(int StaffFacultyId, string StaffNumber, string Name, string? Department,
    int Sections, int Credits, int Students, double WeeklyHours, bool Overloaded);

/// <summary>Faculty teaching assignments and workload: assign an instructor to a section, and report
/// each instructor's load for a term (sections, teaching credits, students, weekly contact hours),
/// flagging anyone over the configured credit cap.</summary>
public class FacultyWorkloadService
{
    private readonly SmsDbContext _db;
    private readonly RegistrationService _reg;
    public FacultyWorkloadService(SmsDbContext db, RegistrationService reg) { _db = db; _reg = reg; }

    public int MaxCredits { get; set; } = 12;   // teaching-load cap (configurable)

    /// <summary>Assign (or clear, with null) the instructor of a section.</summary>
    public async Task AssignInstructorAsync(int sectionId, int? staffFacultyId, CancellationToken ct = default)
    {
        var sec = await _db.CourseSections.FirstOrDefaultAsync(s => s.Id == sectionId, ct) ?? throw new InvalidOperationException("Section not found.");
        if (staffFacultyId is int id && !await _db.StaffFaculty.AnyAsync(s => s.Id == id, ct)) throw new InvalidOperationException("Staff member not found.");
        sec.StaffFacultyId = staffFacultyId;
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>All sections in a term (for the assignment screen) — reuses the registration view.</summary>
    public Task<IReadOnlyList<SectionView>> SectionsAsync(int termId, CancellationToken ct = default) => _reg.SectionsAsync(termId, ct);

    public async Task<IReadOnlyList<InstructorWorkload>> WorkloadAsync(int termId, CancellationToken ct = default)
    {
        var sections = await _db.CourseSections.AsNoTracking().Include(s => s.Course).Include(s => s.StaffFaculty)
            .Where(s => s.TermId == termId && s.StaffFacultyId != null).ToListAsync(ct);
        var secIds = sections.Select(s => s.Id).ToList();

        var enrolled = (await _db.Enrollments.AsNoTracking()
            .Where(e => e.CourseSectionId != null && secIds.Contains(e.CourseSectionId!.Value) && e.Status == EnrollmentStatus.Registered)
            .Select(e => e.CourseSectionId).ToListAsync(ct))
            .GroupBy(x => x!.Value).ToDictionary(g => g.Key, g => g.Count());

        var slots = await _db.TimetableSlots.AsNoTracking().Where(s => s.TermId == termId && s.StaffFacultyId != null).ToListAsync(ct);
        var hoursByStaff = slots.GroupBy(s => s.StaffFacultyId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(s => (s.EndTime.ToTimeSpan() - s.StartTime.ToTimeSpan()).TotalHours));

        return sections.GroupBy(s => s.StaffFacultyId!.Value).Select(g =>
        {
            var staff = g.First().StaffFaculty!;
            int credits = g.Sum(s => s.Course.Credits);
            int students = g.Sum(s => enrolled.TryGetValue(s.Id, out var n) ? n : 0);
            double hours = hoursByStaff.TryGetValue(g.Key, out var h) ? Math.Round(h, 1) : 0;
            return new InstructorWorkload(g.Key, staff.StaffNumber, $"{staff.FirstName} {staff.LastName}", staff.Department,
                g.Count(), credits, students, hours, credits > MaxCredits);
        }).OrderByDescending(w => w.Credits).ToList();
    }
}
