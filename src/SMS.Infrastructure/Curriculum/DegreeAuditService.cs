using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.Curriculum;

public record RequirementResult(string Name, string Kind, int CreditsRequired, int CreditsCompleted,
    bool Satisfied, IReadOnlyList<string> Completed, IReadOnlyList<string> Remaining);
public record DegreeAudit(int StudentId, string Programme, int CreditsRequired, int CreditsCompleted,
    bool AllRequirementsMet, bool Eligible, IReadOnlyList<RequirementResult> Requirements);

/// <summary>Curriculum requirements and the degree audit: measures a student's completed courses
/// against their programme's requirement groups and reports what remains to graduate.</summary>
public class DegreeAuditService
{
    private readonly SmsDbContext _db;
    public DegreeAuditService(SmsDbContext db) => _db = db;

    public async Task<ProgramRequirement> AddRequirementAsync(int programmeId, string name, RequirementKind kind, int creditsRequired, IEnumerable<int> courseIds, CancellationToken ct = default)
    {
        if (!await _db.Programmes.AnyAsync(p => p.Id == programmeId, ct)) throw new InvalidOperationException("Programme not found.");
        var req = new ProgramRequirement { ProgrammeId = programmeId, Name = name, Kind = kind, CreditsRequired = creditsRequired,
            Courses = courseIds.Distinct().Select(c => new RequirementCourse { CourseId = c }).ToList() };
        _db.ProgramRequirements.Add(req); await _db.SaveChangesAsync(ct); return req;
    }

    public async Task<IReadOnlyList<ProgramRequirement>> ListRequirementsAsync(int programmeId, CancellationToken ct = default)
        => await _db.ProgramRequirements.AsNoTracking().Include(r => r.Courses).ThenInclude(c => c.Course)
            .Where(r => r.ProgrammeId == programmeId).ToListAsync(ct);

    public async Task<DegreeAudit> AuditAsync(int studentId, CancellationToken ct = default)
    {
        var student = await _db.Students.AsNoTracking().Include(s => s.Programme).FirstOrDefaultAsync(s => s.Id == studentId, ct)
                      ?? throw new InvalidOperationException("Student not found.");

        // Completed courses (consistent with registration/prereqs: Status == Completed) and their credits.
        var completed = await _db.Enrollments.AsNoTracking().Where(e => e.StudentId == studentId && e.Status == EnrollmentStatus.Completed)
            .Select(e => e.CourseId).Distinct().ToListAsync(ct);
        var completedSet = completed.ToHashSet();
        var courseCredits = await _db.Courses.AsNoTracking().ToDictionaryAsync(c => c.Id, c => new { c.Credits, c.Code }, ct);
        int creditsCompleted = completed.Where(courseCredits.ContainsKey).Sum(id => courseCredits[id].Credits);

        var reqs = await _db.ProgramRequirements.AsNoTracking().Include(r => r.Courses)
            .Where(r => r.ProgrammeId == student.ProgrammeId).ToListAsync(ct);

        var results = new List<RequirementResult>();
        foreach (var r in reqs)
        {
            var poolIds = r.Courses.Select(c => c.CourseId).ToList();
            var doneIds = poolIds.Where(completedSet.Contains).ToList();
            var doneCodes = doneIds.Where(courseCredits.ContainsKey).Select(id => courseCredits[id].Code).ToList();
            if (r.Kind == RequirementKind.AllOf)
            {
                int reqCredits = poolIds.Where(courseCredits.ContainsKey).Sum(id => courseCredits[id].Credits);
                int doneCredits = doneIds.Where(courseCredits.ContainsKey).Sum(id => courseCredits[id].Credits);
                var remaining = poolIds.Except(doneIds).Where(courseCredits.ContainsKey).Select(id => courseCredits[id].Code).ToList();
                results.Add(new RequirementResult(r.Name, "AllOf", reqCredits, doneCredits, remaining.Count == 0, doneCodes, remaining));
            }
            else // CreditsFrom
            {
                int doneCredits = doneIds.Where(courseCredits.ContainsKey).Sum(id => courseCredits[id].Credits);
                bool satisfied = doneCredits >= r.CreditsRequired;
                var remaining = satisfied ? new List<string>() : poolIds.Except(doneIds).Where(courseCredits.ContainsKey).Select(id => courseCredits[id].Code).ToList();
                results.Add(new RequirementResult(r.Name, "CreditsFrom", r.CreditsRequired, Math.Min(doneCredits, r.CreditsRequired), satisfied, doneCodes, remaining));
            }
        }

        bool allMet = results.All(x => x.Satisfied);
        int required = student.Programme?.CreditsRequired ?? 0;
        bool eligible = allMet && creditsCompleted >= required;
        return new DegreeAudit(studentId, student.Programme?.Name ?? "", required, creditsCompleted, allMet, eligible, results);
    }
}
