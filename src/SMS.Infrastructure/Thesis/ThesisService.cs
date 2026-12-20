using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.Thesis;

public record SupervisorView(int SupervisionId, int SupervisorId, string Name, string Role);
public record MilestoneView(int Id, string Name, DateOnly DueDate, DateOnly? CompletedDate, string Status, bool Overdue, string? Notes);
public record DefenseView(int Id, DateTimeOffset ScheduledUtc, string? Venue, string? Panel, string Outcome, string? Notes);
public record ProjectView(int Id, int StudentId, string StudentNumber, string Student, string Programme, string Title,
    string Level, string Status, DateOnly StartDate, DateOnly? TargetCompletionDate, string? PrimarySupervisor,
    int MilestonesDone, int MilestonesTotal, DateTimeOffset? NextDefenseUtc);
public record ProjectDetail(ProjectView Project, string? Abstract, string? ResearchArea,
    IReadOnlyList<SupervisorView> Supervisors, IReadOnlyList<MilestoneView> Milestones, IReadOnlyList<DefenseView> Defenses);
public record SupervisorLoad(int SupervisorId, string Name, string? Department, int ActiveTheses, int AsPrimary);

/// <summary>Graduate studies / thesis supervision: research projects, their supervisors (one primary +
/// co-supervisors), dated milestones to completion, and defense (viva) scheduling with recorded
/// outcomes that drive the thesis status.</summary>
public class ThesisService
{
    private readonly SmsDbContext _db;
    public ThesisService(SmsDbContext db) => _db = db;

    static bool IsActive(ThesisStatus s) => s is not (ThesisStatus.Passed or ThesisStatus.Failed or ThesisStatus.Withdrawn);

    public async Task<ThesisProject> CreateAsync(int studentId, string title, ThesisLevel level, string? researchArea,
        DateOnly startDate, DateOnly? targetDate, int primarySupervisorId, CancellationToken ct = default)
    {
        if (!await _db.Students.AnyAsync(s => s.Id == studentId, ct)) throw new InvalidOperationException("Student not found.");
        if (!await _db.StaffFaculty.AnyAsync(s => s.Id == primarySupervisorId, ct)) throw new InvalidOperationException("Supervisor not found.");
        if (await _db.ThesisProjects.AnyAsync(p => p.StudentId == studentId && p.Status != ThesisStatus.Withdrawn && p.Status != ThesisStatus.Failed && p.Status != ThesisStatus.Passed, ct))
            throw new InvalidOperationException("This student already has an active thesis.");

        var p = new ThesisProject
        {
            StudentId = studentId, Title = title, Level = level, ResearchArea = researchArea,
            StartDate = startDate, TargetCompletionDate = targetDate, Status = ThesisStatus.Proposed,
            Supervisions = { new ThesisSupervision { SupervisorId = primarySupervisorId, Role = SupervisionRole.Primary } }
        };
        _db.ThesisProjects.Add(p); await _db.SaveChangesAsync(ct); return p;
    }

    public async Task<ThesisProject> SetStatusAsync(int projectId, ThesisStatus status, CancellationToken ct = default)
    {
        var p = await _db.ThesisProjects.FirstOrDefaultAsync(x => x.Id == projectId, ct) ?? throw new InvalidOperationException("Thesis not found.");
        p.Status = status; await _db.SaveChangesAsync(ct); return p;
    }

    // ---- Supervisors ----
    public async Task<ThesisSupervision> AddSupervisorAsync(int projectId, int supervisorId, SupervisionRole role, CancellationToken ct = default)
    {
        if (!await _db.ThesisProjects.AnyAsync(p => p.Id == projectId, ct)) throw new InvalidOperationException("Thesis not found.");
        if (!await _db.StaffFaculty.AnyAsync(s => s.Id == supervisorId, ct)) throw new InvalidOperationException("Supervisor not found.");
        if (await _db.ThesisSupervisions.AnyAsync(s => s.ThesisProjectId == projectId && s.SupervisorId == supervisorId, ct))
            throw new InvalidOperationException("That person already supervises this thesis.");
        if (role == SupervisionRole.Primary && await _db.ThesisSupervisions.AnyAsync(s => s.ThesisProjectId == projectId && s.Role == SupervisionRole.Primary, ct))
            throw new InvalidOperationException("This thesis already has a primary supervisor.");
        var sup = new ThesisSupervision { ThesisProjectId = projectId, SupervisorId = supervisorId, Role = role };
        _db.ThesisSupervisions.Add(sup); await _db.SaveChangesAsync(ct); return sup;
    }

    public async Task RemoveSupervisorAsync(int supervisionId, CancellationToken ct = default)
    {
        var sup = await _db.ThesisSupervisions.FirstOrDefaultAsync(s => s.Id == supervisionId, ct) ?? throw new InvalidOperationException("Supervision not found.");
        if (sup.Role == SupervisionRole.Primary) throw new InvalidOperationException("Cannot remove the primary supervisor; assign a new one first.");
        _db.ThesisSupervisions.Remove(sup); await _db.SaveChangesAsync(ct);
    }

    // ---- Milestones ----
    public async Task<ThesisMilestone> AddMilestoneAsync(int projectId, string name, DateOnly dueDate, CancellationToken ct = default)
    {
        if (!await _db.ThesisProjects.AnyAsync(p => p.Id == projectId, ct)) throw new InvalidOperationException("Thesis not found.");
        var m = new ThesisMilestone { ThesisProjectId = projectId, Name = name, DueDate = dueDate };
        _db.ThesisMilestones.Add(m); await _db.SaveChangesAsync(ct); return m;
    }

    public async Task<ThesisMilestone> CompleteMilestoneAsync(int milestoneId, DateOnly? completedDate, string? notes, CancellationToken ct = default)
    {
        var m = await _db.ThesisMilestones.FirstOrDefaultAsync(x => x.Id == milestoneId, ct) ?? throw new InvalidOperationException("Milestone not found.");
        m.Status = MilestoneStatus.Completed; m.CompletedDate = completedDate ?? DateOnly.FromDateTime(DateTime.UtcNow); m.Notes = notes;
        await _db.SaveChangesAsync(ct); return m;
    }

    // ---- Defense ----
    public async Task<ThesisDefense> ScheduleDefenseAsync(int projectId, DateTimeOffset scheduledUtc, string? venue, string? panel, CancellationToken ct = default)
    {
        var p = await _db.ThesisProjects.FirstOrDefaultAsync(x => x.Id == projectId, ct) ?? throw new InvalidOperationException("Thesis not found.");
        var d = new ThesisDefense { ThesisProjectId = projectId, ScheduledUtc = scheduledUtc, Venue = venue, Panel = panel, Outcome = DefenseOutcome.Scheduled };
        _db.ThesisDefenses.Add(d);
        if (IsActive(p.Status)) p.Status = ThesisStatus.UnderExamination;
        await _db.SaveChangesAsync(ct); return d;
    }

    public async Task<ThesisDefense> RecordOutcomeAsync(int defenseId, DefenseOutcome outcome, string? by, string? notes, CancellationToken ct = default)
    {
        var d = await _db.ThesisDefenses.Include(x => x.ThesisProject).FirstOrDefaultAsync(x => x.Id == defenseId, ct) ?? throw new InvalidOperationException("Defense not found.");
        d.Outcome = outcome; d.Notes = notes; d.DecidedBy = by; d.DecidedUtc = DateTimeOffset.UtcNow;
        d.ThesisProject.Status = outcome switch
        {
            DefenseOutcome.Passed => ThesisStatus.Passed,
            DefenseOutcome.PassedWithMinorRevisions or DefenseOutcome.PassedWithMajorRevisions => ThesisStatus.RevisionsRequired,
            DefenseOutcome.Failed => ThesisStatus.Failed,
            _ => d.ThesisProject.Status
        };
        await _db.SaveChangesAsync(ct); return d;
    }

    // ---- Queries ----
    static ProjectView ToView(ThesisProject p)
    {
        var done = p.Milestones.Count(m => m.Status == MilestoneStatus.Completed);
        var primary = p.Supervisions.FirstOrDefault(s => s.Role == SupervisionRole.Primary)?.Supervisor;
        var next = p.Defenses.Where(d => d.Outcome == DefenseOutcome.Scheduled).OrderBy(d => d.ScheduledUtc).Select(d => (DateTimeOffset?)d.ScheduledUtc).FirstOrDefault();
        return new ProjectView(p.Id, p.StudentId, p.Student.StudentNumber, p.Student.FirstName + " " + p.Student.LastName,
            p.Student.Programme != null ? p.Student.Programme.Name : "", p.Title, p.Level.ToString(), p.Status.ToString(),
            p.StartDate, p.TargetCompletionDate, primary != null ? primary.FirstName + " " + primary.LastName : null,
            done, p.Milestones.Count, next);
    }

    public async Task<IReadOnlyList<ProjectView>> ProjectsAsync(ThesisStatus? status = null, int? supervisorId = null, CancellationToken ct = default)
    {
        var q = _db.ThesisProjects.AsNoTracking()
            .Include(p => p.Student).ThenInclude(s => s.Programme)
            .Include(p => p.Milestones)
            .Include(p => p.Defenses)
            .Include(p => p.Supervisions).ThenInclude(s => s.Supervisor).AsQueryable();
        if (status is not null) q = q.Where(p => p.Status == status);
        if (supervisorId is not null) q = q.Where(p => p.Supervisions.Any(s => s.SupervisorId == supervisorId));
        var list = await q.OrderByDescending(p => p.Id).ToListAsync(ct);
        return list.Select(ToView).ToList();
    }

    public async Task<ProjectDetail?> GetAsync(int projectId, CancellationToken ct = default)
    {
        var p = await _db.ThesisProjects.AsNoTracking()
            .Include(x => x.Student).ThenInclude(s => s.Programme)
            .Include(x => x.Supervisions).ThenInclude(s => s.Supervisor)
            .Include(x => x.Milestones)
            .Include(x => x.Defenses)
            .FirstOrDefaultAsync(x => x.Id == projectId, ct);
        if (p is null) return null;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var sups = p.Supervisions.OrderBy(s => s.Role).Select(s => new SupervisorView(s.Id, s.SupervisorId,
            s.Supervisor.FirstName + " " + s.Supervisor.LastName, s.Role.ToString())).ToList();
        var mils = p.Milestones.OrderBy(m => m.DueDate).Select(m => new MilestoneView(m.Id, m.Name, m.DueDate, m.CompletedDate,
            m.Status.ToString(), m.Status == MilestoneStatus.Pending && m.DueDate < today, m.Notes)).ToList();
        var defs = p.Defenses.OrderByDescending(d => d.ScheduledUtc).Select(d => new DefenseView(d.Id, d.ScheduledUtc, d.Venue, d.Panel, d.Outcome.ToString(), d.Notes)).ToList();
        return new ProjectDetail(ToView(p), p.Abstract, p.ResearchArea, sups, mils, defs);
    }

    /// <summary>Supervision load per staff member — the postgraduate workload view.</summary>
    public async Task<IReadOnlyList<SupervisorLoad>> SupervisorLoadAsync(CancellationToken ct = default)
    {
        var sups = await _db.ThesisSupervisions.AsNoTracking()
            .Include(s => s.Supervisor).Include(s => s.ThesisProject)
            .ToListAsync(ct);
        return sups.GroupBy(s => s.Supervisor)
            .Select(g => new SupervisorLoad(g.Key.Id, g.Key.FirstName + " " + g.Key.LastName, g.Key.Department,
                g.Count(s => IsActive(s.ThesisProject.Status)),
                g.Count(s => s.Role == SupervisionRole.Primary && IsActive(s.ThesisProject.Status))))
            .Where(l => l.ActiveTheses > 0)
            .OrderByDescending(l => l.ActiveTheses).ToList();
    }
}
