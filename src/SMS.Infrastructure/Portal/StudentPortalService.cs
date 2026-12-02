using Microsoft.EntityFrameworkCore;
using SMS.Domain.Enums;
using SMS.Infrastructure.Billing;
using SMS.Infrastructure.Curriculum;
using SMS.Infrastructure.Persistence;
using SMS.Infrastructure.Registration;
using SMS.Infrastructure.SchoolOps;

namespace SMS.Infrastructure.Portal;

public record GradeRow(string Course, string Title, string Term, string? Grade, string Status);
public record NoticeRow(string Title, string Body, DateTimeOffset PublishedUtc);
public record PortalView(
    int StudentId, string StudentNumber, string Name, string Programme, string Status,
    string ActiveTerm, int? ActiveTermId,
    decimal Balance, IReadOnlyList<string> Holds, bool Blocked,
    int CreditsCompleted, int CreditsRequired, bool Eligible,
    IReadOnlyList<SectionView> Schedule,
    IReadOnlyList<GradeRow> Grades,
    IReadOnlyList<InvoiceView> Invoices,
    IReadOnlyList<SectionView> OpenSections,
    IReadOnlyList<NoticeRow> Notices);

/// <summary>Aggregates everything a student sees in their self-service portal — schedule, grades,
/// account, degree progress, holds and notices — by composing the existing services. Also exposes
/// self-registration/drop and online payment for the student's own record.</summary>
public class StudentPortalService
{
    private readonly SmsDbContext _db;
    private readonly RegistrationService _reg;
    private readonly BillingService _billing;
    private readonly DegreeAuditService _audit;
    private readonly NoticeService _notices;
    public StudentPortalService(SmsDbContext db, RegistrationService reg, BillingService billing, DegreeAuditService audit, NoticeService notices)
    { _db = db; _reg = reg; _billing = billing; _audit = audit; _notices = notices; }

    /// <summary>Map an authenticated principal (by username == student number) to a student id.</summary>
    public async Task<int?> ResolveStudentIdAsync(string? userName, CancellationToken ct = default)
        => string.IsNullOrWhiteSpace(userName) ? null
           : await _db.Students.AsNoTracking().Where(s => s.StudentNumber == userName).Select(s => (int?)s.Id).FirstOrDefaultAsync(ct);

    public async Task<PortalView> GetAsync(int studentId, CancellationToken ct = default)
    {
        var student = await _db.Students.AsNoTracking().Include(s => s.Programme).FirstOrDefaultAsync(s => s.Id == studentId, ct)
                      ?? throw new InvalidOperationException("Student not found.");
        var term = await _db.Terms.AsNoTracking().Where(t => t.IsActive).OrderByDescending(t => t.Year).FirstOrDefaultAsync(ct)
                   ?? await _db.Terms.AsNoTracking().OrderByDescending(t => t.Year).FirstOrDefaultAsync(ct);

        var schedule = term is null ? Array.Empty<SectionView>() : (await _reg.StudentScheduleAsync(studentId, term.Id, ct)).ToArray();
        var openSections = term is null ? new List<SectionView>() :
            (await _reg.SectionsAsync(term.Id, ct)).Where(s => s.IsOpen && !schedule.Any(x => x.Id == s.Id)).ToList();

        var grades = await _db.Enrollments.AsNoTracking().Include(e => e.Course).Include(e => e.Term)
            .Where(e => e.StudentId == studentId && (e.LetterGrade != null || e.Status == EnrollmentStatus.Completed))
            .OrderByDescending(e => e.TermId)
            .Select(e => new GradeRow(e.Course.Code, e.Course.Title, e.Term.Name + " " + e.Term.Year, e.LetterGrade, e.Status.ToString()))
            .ToListAsync(ct);

        var account = await _billing.AccountAsync(studentId, ct);
        var audit = await _audit.AuditAsync(studentId, ct);
        var notices = (await _notices.ActiveAsync(NoticeAudience.Students, ct)).Take(5)
            .Select(n => new NoticeRow(n.Title, n.Body, n.PublishedUtc)).ToList();

        return new PortalView(student.Id, student.StudentNumber, $"{student.FirstName} {student.LastName}",
            student.Programme?.Name ?? "", student.Status.ToString(),
            term?.Name + " " + term?.Year, term?.Id,
            account.Balance, account.Holds, account.Holds.Count > 0,
            audit.CreditsCompleted, audit.CreditsRequired, audit.Eligible,
            schedule, grades, account.Invoices, openSections, notices);
    }

    public Task<RegisterResult> RegisterAsync(int studentId, int sectionId, CancellationToken ct = default) => _reg.RegisterAsync(studentId, sectionId, ct);
    public Task<RegisterResult> DropAsync(int studentId, int sectionId, CancellationToken ct = default) => _reg.DropAsync(studentId, sectionId, ct);
    public Task PayInvoiceAsync(int invoiceId, decimal amount, PaymentMethod method, string? reference, CancellationToken ct = default) => _billing.PayInvoiceAsync(invoiceId, amount, method, reference, ct);
}
