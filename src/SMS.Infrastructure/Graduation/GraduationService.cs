using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.AcademicRecords;
using SMS.Infrastructure.Curriculum;
using SMS.Infrastructure.Finance;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.Graduation;

public record ClearanceCheck(string Name, bool Passed, string Detail);
public record GraduationClearance(bool Cleared, double Cgpa, int CreditsEarned, int CreditsRequired, IReadOnlyList<ClearanceCheck> Checks);
public record ApplicationView(int Id, int StudentId, string StudentNumber, string Student, string Programme, string Term,
    string Status, string? CertificateNumber, double? Cgpa, string? Convocation);

/// <summary>Graduation clearance, approval and convocation. Clearance combines the degree audit
/// (requirements + credits), the minimum CGPA, a zero/credit financial balance and no active holds —
/// reusing the existing services. Approval issues a certificate number and confers the award.</summary>
public class GraduationService
{
    private readonly SmsDbContext _db;
    private readonly DegreeAuditService _audit;
    private readonly AcademicRecordService _records;
    private readonly FinanceService _finance;
    public GraduationService(SmsDbContext db, DegreeAuditService audit, AcademicRecordService records, FinanceService finance)
    { _db = db; _audit = audit; _records = records; _finance = finance; }

    public async Task<GraduationApplication> ApplyAsync(int studentId, int termId, CancellationToken ct = default)
    {
        if (!await _db.Students.AnyAsync(s => s.Id == studentId, ct)) throw new InvalidOperationException("Student not found.");
        if (await _db.GraduationApplications.AnyAsync(a => a.StudentId == studentId && (a.Status == GraduationStatus.Applied || a.Status == GraduationStatus.UnderReview || a.Status == GraduationStatus.Approved || a.Status == GraduationStatus.Graduated), ct))
            throw new InvalidOperationException("An active graduation application already exists for this student.");
        var app = new GraduationApplication { StudentId = studentId, TermId = termId, Status = GraduationStatus.Applied };
        _db.GraduationApplications.Add(app); await _db.SaveChangesAsync(ct); return app;
    }

    /// <summary>Compute clearance for a student (academic, CGPA, financial, holds).</summary>
    public async Task<GraduationClearance> ClearanceAsync(int studentId, CancellationToken ct = default)
    {
        var audit = await _audit.AuditAsync(studentId, ct);
        var record = await _records.BuildAsync(studentId, ct);
        var balance = await _finance.GetBalanceAsync(studentId, ct);
        var holds = await _db.RegistrationHolds.CountAsync(h => h.StudentId == studentId && h.Active, ct);
        double minGpa = record.Level == ProgrammeLevel.Masters.ToString() ? 3.0 : 2.0;

        var checks = new List<ClearanceCheck>
        {
            new("Requirements", audit.AllRequirementsMet, audit.AllRequirementsMet ? "All programme requirements met" : "Outstanding requirements remain"),
            new("Credits", audit.CreditsCompleted >= audit.CreditsRequired, $"{audit.CreditsCompleted}/{audit.CreditsRequired} credits"),
            new("CGPA", record.Cgpa >= minGpa, $"CGPA {record.Cgpa:0.00} (min {minGpa:0.00})"),
            new("Financial", balance <= 0, balance <= 0 ? "Account clear" : $"Outstanding balance {balance:0.00}"),
            new("Holds", holds == 0, holds == 0 ? "No active holds" : $"{holds} active hold(s)"),
        };
        return new GraduationClearance(checks.All(c => c.Passed), record.Cgpa, audit.CreditsCompleted, audit.CreditsRequired, checks);
    }

    public async Task<GraduationApplication> ApproveAsync(int applicationId, string? approver, bool force = false, CancellationToken ct = default)
    {
        var app = await _db.GraduationApplications.Include(a => a.Student).FirstOrDefaultAsync(a => a.Id == applicationId, ct)
                  ?? throw new InvalidOperationException("Application not found.");
        if (app.Status is GraduationStatus.Approved or GraduationStatus.Graduated) throw new InvalidOperationException("Application is already approved.");
        var clearance = await ClearanceAsync(app.StudentId, ct);
        if (!clearance.Cleared && !force)
            throw new InvalidOperationException("Not cleared: " + string.Join("; ", clearance.Checks.Where(c => !c.Passed).Select(c => c.Name)));

        app.Status = GraduationStatus.Approved;
        app.CgpaAtConferral = clearance.Cgpa;
        app.CertificateNumber = $"UCC-{DateTime.UtcNow:yyyy}-{app.Id:D5}";
        app.DecidedBy = approver; app.DecidedUtc = DateTimeOffset.UtcNow;
        app.Student.Status = StudentStatus.Graduated;
        await _db.SaveChangesAsync(ct);
        return app;
    }

    public async Task DeclineAsync(int applicationId, string? by, string? notes, CancellationToken ct = default)
    {
        var app = await _db.GraduationApplications.FirstOrDefaultAsync(a => a.Id == applicationId, ct) ?? throw new InvalidOperationException("Application not found.");
        app.Status = GraduationStatus.Declined; app.DecidedBy = by; app.DecidedUtc = DateTimeOffset.UtcNow; app.Notes = notes;
        await _db.SaveChangesAsync(ct);
    }

    // ---- Convocation ----
    public async Task<Convocation> CreateConvocationAsync(string name, DateOnly date, string? venue, CancellationToken ct = default)
    { var c = new Convocation { Name = name, Date = date, Venue = venue }; _db.Convocations.Add(c); await _db.SaveChangesAsync(ct); return c; }

    public async Task AssignToConvocationAsync(int applicationId, int convocationId, CancellationToken ct = default)
    {
        var app = await _db.GraduationApplications.FirstOrDefaultAsync(a => a.Id == applicationId, ct) ?? throw new InvalidOperationException("Application not found.");
        if (app.Status != GraduationStatus.Approved && app.Status != GraduationStatus.Graduated) throw new InvalidOperationException("Only approved graduands can be assigned to a convocation.");
        if (!await _db.Convocations.AnyAsync(c => c.Id == convocationId, ct)) throw new InvalidOperationException("Convocation not found.");
        app.ConvocationId = convocationId; app.Status = GraduationStatus.Graduated; await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<Convocation>> ConvocationsAsync(CancellationToken ct = default)
        => await _db.Convocations.AsNoTracking().OrderByDescending(c => c.Date).ToListAsync(ct);

    public async Task<IReadOnlyList<ApplicationView>> ApplicationsAsync(int? termId = null, CancellationToken ct = default)
    {
        var q = _db.GraduationApplications.AsNoTracking().Include(a => a.Student).ThenInclude(s => s.Programme)
            .Include(a => a.Term).Include(a => a.Convocation).AsQueryable();
        if (termId is not null) q = q.Where(a => a.TermId == termId);
        return await q.OrderByDescending(a => a.Id).Select(a => new ApplicationView(a.Id, a.StudentId, a.Student.StudentNumber,
            a.Student.FirstName + " " + a.Student.LastName, a.Student.Programme!.Name, a.Term.Name + " " + a.Term.Year,
            a.Status.ToString(), a.CertificateNumber, a.CgpaAtConferral, a.Convocation != null ? a.Convocation.Name : null)).ToListAsync(ct);
    }

    public Task<GraduationApplication?> GetAsync(int id, CancellationToken ct = default)
        => _db.GraduationApplications.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct)!;
}
