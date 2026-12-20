using System.Text;
using Microsoft.EntityFrameworkCore;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.Reporting;

public record NamedCount(string Name, int Count);
public record PassRateRow(string Course, int Graded, int Passed, double PassRate);
public record AdmissionsFunnel(int Leads, int Applications, int Accepted, int Enrolled, double ConversionRate);
public record FinanceSummary(decimal Charges, decimal Payments, decimal Outstanding, int StudentsWithHolds);
public record AnalyticsOverview(
    int TotalStudents, int ActiveStudents, int Graduates,
    IReadOnlyList<NamedCount> StudentsByStatus,
    IReadOnlyList<NamedCount> EnrollmentByProgramme,
    IReadOnlyList<NamedCount> GradeDistribution,
    IReadOnlyList<NamedCount> StandingSummary,
    IReadOnlyList<PassRateRow> PassRates,
    AdmissionsFunnel Admissions,
    FinanceSummary Finance);

/// <summary>Institutional reporting &amp; analytics: enrolment, admissions funnel, grade distribution,
/// pass rates, academic standing, finance and graduation — for dashboards and CSV exports
/// (enrolment returns, accreditation returns, etc.). Read-only aggregation over the live data.</summary>
public class ReportingService
{
    private readonly SmsDbContext _db;
    private readonly AcademicRecords.AcademicRecordService _records;
    public ReportingService(SmsDbContext db, AcademicRecords.AcademicRecordService records) { _db = db; _records = records; }

    public async Task<AnalyticsOverview> OverviewAsync(int? termId = null, CancellationToken ct = default)
    {
        var students = await _db.Students.AsNoTracking().Include(s => s.Programme).ToListAsync(ct);
        var byStatus = students.GroupBy(s => s.Status).Select(g => new NamedCount(g.Key.ToString(), g.Count())).OrderByDescending(x => x.Count).ToList();
        int graduates = students.Count(s => s.Status == StudentStatus.Graduated);
        int active = students.Count(s => s.Status == StudentStatus.Active);

        var byProg = students.Where(s => s.Status == StudentStatus.Active)
            .GroupBy(s => s.Programme?.Name ?? "—").Select(g => new NamedCount(g.Key, g.Count())).OrderByDescending(x => x.Count).ToList();

        // Grade distribution + pass rates from graded enrolments.
        var gradedQ = _db.Enrollments.AsNoTracking().Where(e => e.LetterGrade != null);
        if (termId is not null) gradedQ = gradedQ.Where(e => e.TermId == termId);
        var graded = await gradedQ.Include(e => e.Course).Select(e => new { e.LetterGrade, Course = e.Course.Code + " " + e.Course.Title, e.Status }).ToListAsync(ct);
        var dist = graded.GroupBy(g => g.LetterGrade!).Select(g => new NamedCount(g.Key, g.Count())).OrderBy(x => x.Name).ToList();

        var failLetters = (await _db.GradeBands.AsNoTracking().Where(b => !b.IsPass && !b.IsSpecial).Select(b => b.Letter).ToListAsync(ct))
            .Select(l => l.ToUpperInvariant()).ToHashSet();
        var passRates = graded.GroupBy(g => g.Course).Select(g =>
        {
            int total = g.Count();
            int passed = g.Count(x => !failLetters.Contains(x.LetterGrade!.ToUpperInvariant()));
            return new PassRateRow(g.Key, total, passed, total == 0 ? 0 : Math.Round(100.0 * passed / total, 1));
        }).OrderBy(x => x.Course).ToList();

        // Academic standing across students (small institution demo; batched per student).
        var standing = new Dictionary<string, int>();
        foreach (var s in students)
        {
            string st;
            try { st = (await _records.BuildAsync(s.Id, ct)).CurrentStanding; } catch { st = "GoodStanding"; }
            standing[st] = standing.GetValueOrDefault(st) + 1;
        }
        var standingSummary = standing.Select(kv => new NamedCount(kv.Key, kv.Value)).OrderByDescending(x => x.Count).ToList();

        // Admissions funnel.
        int leads = await _db.Leads.CountAsync(ct);
        int apps = await _db.Applications.CountAsync(ct);
        int accepted = await _db.Applications.CountAsync(a => a.Status == ApplicationStatus.Accepted || a.Status == ApplicationStatus.Enrolled, ct);
        int enrolled = await _db.Applications.CountAsync(a => a.Status == ApplicationStatus.Enrolled, ct);
        double conv = apps == 0 ? 0 : Math.Round(100.0 * accepted / apps, 1);

        // Finance.
        decimal charges = await _db.FinancialTransactions.Where(t => t.Amount > 0).SumAsync(t => (decimal?)t.Amount, ct) ?? 0;
        decimal payments = await _db.FinancialTransactions.Where(t => t.Amount < 0).SumAsync(t => (decimal?)t.Amount, ct) ?? 0;
        var balances = (await _db.FinancialTransactions.AsNoTracking().GroupBy(t => t.StudentId).Select(g => g.Sum(x => x.Amount)).ToListAsync(ct));
        decimal outstanding = balances.Where(b => b > 0).Sum();
        int withHolds = await _db.RegistrationHolds.Where(h => h.Active).Select(h => h.StudentId).Distinct().CountAsync(ct);

        return new AnalyticsOverview(students.Count, active, graduates, byStatus, byProg, dist, standingSummary, passRates,
            new AdmissionsFunnel(leads, apps, accepted, enrolled, conv),
            new FinanceSummary(charges, -payments, outstanding, withHolds));
    }

    // ---- CSV exports ----
    static string Csv(IEnumerable<string> headers, IEnumerable<IEnumerable<object?>> rows)
    {
        static string Esc(object? v) { var s = v?.ToString() ?? ""; return s.Contains(',') || s.Contains('"') || s.Contains('\n') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s; }
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", headers.Select(Esc)));
        foreach (var r in rows) sb.AppendLine(string.Join(",", r.Select(Esc)));
        return sb.ToString();
    }

    public async Task<string> EnrolmentCsvAsync(CancellationToken ct = default)
    {
        var rows = await _db.Students.AsNoTracking().Include(s => s.Programme)
            .Select(s => new { s.StudentNumber, s.FirstName, s.LastName, Programme = s.Programme!.Name, Status = s.Status.ToString() }).ToListAsync(ct);
        return Csv(new[] { "StudentNumber", "FirstName", "LastName", "Programme", "Status" },
            rows.Select(r => new object?[] { r.StudentNumber, r.FirstName, r.LastName, r.Programme, r.Status }));
    }

    public async Task<string> PassRatesCsvAsync(int? termId = null, CancellationToken ct = default)
    {
        var o = await OverviewAsync(termId, ct);
        return Csv(new[] { "Course", "Graded", "Passed", "PassRate%" },
            o.PassRates.Select(p => new object?[] { p.Course, p.Graded, p.Passed, p.PassRate }));
    }

    public async Task<string> GraduatesCsvAsync(CancellationToken ct = default)
    {
        var rows = await _db.GraduationApplications.AsNoTracking().Include(a => a.Student).ThenInclude(s => s.Programme)
            .Where(a => a.CertificateNumber != null)
            .Select(a => new { a.CertificateNumber, a.Student.StudentNumber, Name = a.Student.FirstName + " " + a.Student.LastName,
                Programme = a.Student.Programme!.Name, a.CgpaAtConferral, a.DecidedUtc }).ToListAsync(ct);
        return Csv(new[] { "Certificate", "StudentNumber", "Name", "Programme", "CGPA", "Conferred" },
            rows.Select(r => new object?[] { r.CertificateNumber, r.StudentNumber, r.Name, r.Programme, r.CgpaAtConferral, r.DecidedUtc?.ToString("yyyy-MM-dd") }));
    }
}
