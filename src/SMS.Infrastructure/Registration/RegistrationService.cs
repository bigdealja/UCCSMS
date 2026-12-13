using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.Registration;

public record SectionView(int Id, string SectionCode, int CourseId, string Course, int Credits, int TermId,
    int Capacity, int Registered, int Waitlisted, int SeatsLeft, bool IsOpen, string? Instructor);
public record RegisterResult(bool Success, EnrollmentStatus? Status, string Message);
public record RosterRow(int StudentId, string StudentNumber, string Name, string Status);

/// <summary>Course registration: sections, prerequisites, registration holds, and student add/drop
/// with capacity + automatic wait-listing. The spine the timetable, attendance and billing hang off.</summary>
public class RegistrationService
{
    private readonly SmsDbContext _db;
    private readonly SMS.Infrastructure.Calendar.AcademicCalendarService _cal;
    public RegistrationService(SmsDbContext db, SMS.Infrastructure.Calendar.AcademicCalendarService cal) { _db = db; _cal = cal; }

    // ---- Sections ----
    public async Task<CourseSection> AddSectionAsync(int courseId, int termId, string sectionCode, int capacity, int? staffFacultyId, CancellationToken ct = default)
    {
        if (!await _db.Courses.AnyAsync(c => c.Id == courseId, ct)) throw new InvalidOperationException("Course not found.");
        if (!await _db.Terms.AnyAsync(t => t.Id == termId, ct)) throw new InvalidOperationException("Term not found.");
        if (await _db.CourseSections.AnyAsync(s => s.CourseId == courseId && s.TermId == termId && s.SectionCode == sectionCode, ct))
            throw new InvalidOperationException($"Section {sectionCode} already exists for this course/term.");
        var sec = new CourseSection { CourseId = courseId, TermId = termId, SectionCode = sectionCode, Capacity = capacity, StaffFacultyId = staffFacultyId };
        _db.CourseSections.Add(sec); await _db.SaveChangesAsync(ct); return sec;
    }

    public async Task SetSectionOpenAsync(int sectionId, bool open, CancellationToken ct = default)
    { var s = await Section(sectionId, ct); s.IsOpen = open; await _db.SaveChangesAsync(ct); }

    public async Task<IReadOnlyList<SectionView>> SectionsAsync(int? termId = null, CancellationToken ct = default)
    {
        var q = _db.CourseSections.AsNoTracking().Include(s => s.Course).Include(s => s.StaffFaculty).AsQueryable();
        if (termId is not null) q = q.Where(s => s.TermId == termId);
        var secs = await q.ToListAsync(ct);
        var ids = secs.Select(s => s.Id).ToList();
        var counts = await _db.Enrollments.AsNoTracking().Where(e => e.CourseSectionId != null && ids.Contains(e.CourseSectionId!.Value))
            .GroupBy(e => new { e.CourseSectionId, e.Status }).Select(g => new { g.Key.CourseSectionId, g.Key.Status, n = g.Count() }).ToListAsync(ct);
        int reg(int id) => counts.Where(c => c.CourseSectionId == id && c.Status == EnrollmentStatus.Registered).Sum(c => c.n);
        int wait(int id) => counts.Where(c => c.CourseSectionId == id && c.Status == EnrollmentStatus.Waitlisted).Sum(c => c.n);
        return secs.Select(s => new SectionView(s.Id, s.SectionCode, s.CourseId, s.Course.Code + " " + s.Course.Title, s.Course.Credits,
            s.TermId, s.Capacity, reg(s.Id), wait(s.Id), Math.Max(0, s.Capacity - reg(s.Id)), s.IsOpen,
            s.StaffFaculty == null ? null : s.StaffFaculty.FirstName + " " + s.StaffFaculty.LastName))
            .OrderBy(v => v.Course).ThenBy(v => v.SectionCode).ToList();
    }

    public async Task<IReadOnlyList<RosterRow>> RosterAsync(int sectionId, CancellationToken ct = default)
        => await _db.Enrollments.AsNoTracking().Where(e => e.CourseSectionId == sectionId && e.Status != EnrollmentStatus.Dropped)
            .Include(e => e.Student)
            .Select(e => new RosterRow(e.StudentId, e.Student.StudentNumber, e.Student.LastName + ", " + e.Student.FirstName, e.Status.ToString()))
            .ToListAsync(ct);

    // ---- Prerequisites ----
    public async Task AddPrerequisiteAsync(int courseId, int requiresCourseId, CancellationToken ct = default)
    {
        if (courseId == requiresCourseId) throw new InvalidOperationException("A course cannot be its own prerequisite.");
        if (!await _db.CoursePrerequisites.AnyAsync(p => p.CourseId == courseId && p.RequiresCourseId == requiresCourseId, ct))
        { _db.CoursePrerequisites.Add(new CoursePrerequisite { CourseId = courseId, RequiresCourseId = requiresCourseId }); await _db.SaveChangesAsync(ct); }
    }

    // ---- Holds ----
    public async Task<RegistrationHold> PlaceHoldAsync(int studentId, HoldType type, string reason, string? placedBy, CancellationToken ct = default)
    {
        if (!await _db.Students.AnyAsync(s => s.Id == studentId, ct)) throw new InvalidOperationException("Student not found.");
        var h = new RegistrationHold { StudentId = studentId, Type = type, Reason = reason, PlacedBy = placedBy };
        _db.RegistrationHolds.Add(h); await _db.SaveChangesAsync(ct); return h;
    }
    public async Task ReleaseHoldAsync(int holdId, string? releasedBy, CancellationToken ct = default)
    {
        var h = await _db.RegistrationHolds.FirstOrDefaultAsync(x => x.Id == holdId, ct) ?? throw new InvalidOperationException("Hold not found.");
        h.Active = false; h.ReleasedUtc = DateTimeOffset.UtcNow; h.ReleasedBy = releasedBy; await _db.SaveChangesAsync(ct);
    }
    public async Task<IReadOnlyList<RegistrationHold>> ActiveHoldsAsync(int studentId, CancellationToken ct = default)
        => await _db.RegistrationHolds.AsNoTracking().Where(h => h.StudentId == studentId && h.Active).ToListAsync(ct);

    // ---- Register / drop ----
    public async Task<RegisterResult> RegisterAsync(int studentId, int sectionId, CancellationToken ct = default)
    {
        if (!await _db.Students.AnyAsync(s => s.Id == studentId, ct)) return new(false, null, "Student not found.");
        var sec = await _db.CourseSections.Include(s => s.Course).FirstOrDefaultAsync(s => s.Id == sectionId, ct);
        if (sec is null) return new(false, null, "Section not found.");
        if (!sec.IsOpen) return new(false, null, "Section is closed for registration.");

        // Registration must be within the term's add/drop window (if a deadline is configured).
        var window = await _cal.WindowAsync(sec.TermId, ct);
        if (!window.RegistrationOpen) return new(false, null, $"The add/drop window closed on {window.AddDropDeadline:yyyy-MM-dd}.");

        // 1) Holds block registration
        var holds = await _db.RegistrationHolds.AsNoTracking().Where(h => h.StudentId == studentId && h.Active).ToListAsync(ct);
        if (holds.Count > 0)
            return new(false, null, "Registration blocked by holds: " + string.Join("; ", holds.Select(h => $"{h.Type} ({h.Reason})")));

        // 2) Prerequisites must be completed
        var prereqs = await _db.CoursePrerequisites.AsNoTracking().Where(p => p.CourseId == sec.CourseId).Select(p => p.RequiresCourseId).ToListAsync(ct);
        if (prereqs.Count > 0)
        {
            var completed = await _db.Enrollments.AsNoTracking()
                .Where(e => e.StudentId == studentId && e.Status == EnrollmentStatus.Completed && prereqs.Contains(e.CourseId))
                .Select(e => e.CourseId).Distinct().ToListAsync(ct);
            var missing = prereqs.Except(completed).ToList();
            if (missing.Count > 0)
            {
                var codes = await _db.Courses.AsNoTracking().Where(c => missing.Contains(c.Id)).Select(c => c.Code).ToListAsync(ct);
                return new(false, null, "Missing prerequisite(s): " + string.Join(", ", codes));
            }
        }

        // 3) Already registered/waitlisted in this course+term?
        var existing = await _db.Enrollments.FirstOrDefaultAsync(e => e.StudentId == studentId && e.CourseId == sec.CourseId && e.TermId == sec.TermId
            && (e.Status == EnrollmentStatus.Registered || e.Status == EnrollmentStatus.Waitlisted), ct);
        if (existing is not null) return new(false, existing.Status, $"Already {existing.Status} for {sec.Course.Code} this term.");

        // 4) Capacity -> Registered, else Waitlisted
        int registered = await _db.Enrollments.CountAsync(e => e.CourseSectionId == sectionId && e.Status == EnrollmentStatus.Registered, ct);
        var status = registered < sec.Capacity ? EnrollmentStatus.Registered : EnrollmentStatus.Waitlisted;

        // reuse a prior Dropped row for this course/term if present
        var prior = await _db.Enrollments.FirstOrDefaultAsync(e => e.StudentId == studentId && e.CourseId == sec.CourseId && e.TermId == sec.TermId, ct);
        if (prior is not null) { prior.CourseSectionId = sectionId; prior.Status = status; }
        else _db.Enrollments.Add(new Enrollment { StudentId = studentId, CourseId = sec.CourseId, TermId = sec.TermId, CourseSectionId = sectionId, Status = status });
        await _db.SaveChangesAsync(ct);
        return new(true, status, status == EnrollmentStatus.Registered ? "Registered." : "Section full — added to the wait-list.");
    }

    public async Task<RegisterResult> DropAsync(int studentId, int sectionId, CancellationToken ct = default)
    {
        var e = await _db.Enrollments.FirstOrDefaultAsync(x => x.StudentId == studentId && x.CourseSectionId == sectionId
            && (x.Status == EnrollmentStatus.Registered || x.Status == EnrollmentStatus.Waitlisted), ct);
        if (e is null) return new(false, null, "No active registration in this section.");

        // Within add/drop -> a plain Drop; after add/drop but within the withdrawal window -> a
        // Withdrawal (W); after the withdrawal deadline -> blocked.
        var window = await _cal.WindowAsync(e.TermId, ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        bool afterAddDrop = window.AddDropDeadline is not null && today > window.AddDropDeadline.Value;
        if (afterAddDrop && !window.WithdrawalOpen)
            return new(false, null, $"The withdrawal deadline passed on {window.WithdrawalDeadline:yyyy-MM-dd}.");

        bool freesSeat = e.Status == EnrollmentStatus.Registered;
        e.Status = afterAddDrop ? EnrollmentStatus.Withdrawn : EnrollmentStatus.Dropped;
        e.CourseSectionId = null;
        await _db.SaveChangesAsync(ct);
        if (freesSeat) await PromoteWaitlistAsync(sectionId, ct);
        return new(true, e.Status, afterAddDrop ? "Withdrawn (after the add/drop deadline)." : "Dropped.");
    }

    /// <summary>When a seat frees up, promote the earliest wait-listed student to Registered.</summary>
    public async Task PromoteWaitlistAsync(int sectionId, CancellationToken ct = default)
    {
        var sec = await _db.CourseSections.FirstOrDefaultAsync(s => s.Id == sectionId, ct);
        if (sec is null) return;
        int registered = await _db.Enrollments.CountAsync(e => e.CourseSectionId == sectionId && e.Status == EnrollmentStatus.Registered, ct);
        while (registered < sec.Capacity)
        {
            var next = await _db.Enrollments.Where(e => e.CourseSectionId == sectionId && e.Status == EnrollmentStatus.Waitlisted)
                .OrderBy(e => e.CreatedUtc).FirstOrDefaultAsync(ct);
            if (next is null) break;
            next.Status = EnrollmentStatus.Registered; await _db.SaveChangesAsync(ct); registered++;
        }
    }

    public async Task<IReadOnlyList<SectionView>> StudentScheduleAsync(int studentId, int termId, CancellationToken ct = default)
    {
        var secIds = await _db.Enrollments.AsNoTracking()
            .Where(e => e.StudentId == studentId && e.TermId == termId && e.CourseSectionId != null
                && (e.Status == EnrollmentStatus.Registered || e.Status == EnrollmentStatus.Waitlisted))
            .Select(e => e.CourseSectionId!.Value).ToListAsync(ct);
        var all = await SectionsAsync(termId, ct);
        return all.Where(s => secIds.Contains(s.Id)).ToList();
    }

    async Task<CourseSection> Section(int id, CancellationToken ct) =>
        await _db.CourseSections.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new InvalidOperationException("Section not found.");
}
