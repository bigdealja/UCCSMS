using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Grading;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.AcademicRecords;

public record TranscriptCourse(string Code, string Title, int Credits, string? Grade, double QualityPoints, bool CountsInGpa);
public record TranscriptTerm(string Term, IReadOnlyList<TranscriptCourse> Courses, double TermGpa, int TermCredits,
    double CumulativeGpa, int CumulativeCredits, string Standing);
public record AcademicRecord(int StudentId, string StudentNumber, string Name, string Programme, string Level,
    double Cgpa, int CreditsEarned, int CreditsRequired, string CurrentStanding, bool Eligible, IReadOnlyList<TranscriptTerm> Terms);

/// <summary>Builds a term-grouped academic transcript — term GPA, cumulative GPA and credits — and
/// derives academic standing (Good Standing / Dean's List / Probation / Suspension). Standing
/// thresholds follow the policy defaults (configurable): good >= 2.0, probation below, suspension
/// below 1.0 or on a second consecutive probation; Dean's List on a strong term.</summary>
public class AcademicRecordService
{
    private readonly SmsDbContext _db;
    private readonly GradingService _grading;
    public AcademicRecordService(SmsDbContext db, GradingService grading) { _db = db; _grading = grading; }

    public double GoodStandingGpa { get; set; } = 2.0;
    public double SuspensionGpa { get; set; } = 1.0;
    public double DeansListTermGpa { get; set; } = 3.5;
    public int DeansListMinCredits { get; set; } = 9;

    public async Task<AcademicRecord> BuildAsync(int studentId, CancellationToken ct = default)
    {
        var student = await _db.Students.AsNoTracking().Include(s => s.Programme).FirstOrDefaultAsync(s => s.Id == studentId, ct)
                      ?? throw new InvalidOperationException("Student not found.");
        var scheme = await _grading.GetSchemeForProgrammeAsync(student.ProgrammeId, null, ct);
        var bands = scheme?.Bands.ToList() ?? new List<GradeBand>();
        GradeBand? ByLetter(string? l) => l is null ? null : bands.FirstOrDefault(b => string.Equals(b.Letter, l, StringComparison.OrdinalIgnoreCase));
        // Prefer the band derived from the final mark; otherwise the band matching the stored letter.
        GradeBand? ResolveBand(Enrollment e)
        {
            if (scheme is not null && e.FinalExamMark is double pct)
                return ByLetter(GradingService.Grade(scheme, pct).Letter);
            return ByLetter(e.LetterGrade);
        }

        var rows = await _db.Enrollments.AsNoTracking().Include(e => e.Course).Include(e => e.Term)
            .Where(e => e.StudentId == studentId && (e.LetterGrade != null || e.FinalExamMark != null || e.Status == EnrollmentStatus.Completed))
            .ToListAsync(ct);

        // group by term, ordered chronologically
        var terms = rows.GroupBy(e => new { e.TermId, e.Term.Name, e.Term.Year, e.Term.StartDate })
            .OrderBy(g => g.Key.StartDate).ThenBy(g => g.Key.Year);

        double cumPoints = 0; int cumGpaCredits = 0, cumEarned = 0, consecutiveProbation = 0;
        var tt = new List<TranscriptTerm>();
        foreach (var g in terms)
        {
            double termPoints = 0; int termGpaCredits = 0, termEarned = 0;
            var courses = new List<TranscriptCourse>();
            foreach (var e in g)
            {
                var band = ResolveBand(e);
                string? letter = band?.Letter ?? e.LetterGrade;
                double qp = band?.QualityPoints ?? 0;
                bool counts = band?.CountsInGpa ?? false;
                bool pass = band?.IsPass ?? (e.Status == EnrollmentStatus.Completed);
                courses.Add(new TranscriptCourse(e.Course.Code, e.Course.Title, e.Course.Credits, letter, qp, counts));
                if (counts) { termPoints += qp * e.Course.Credits; termGpaCredits += e.Course.Credits; }
                if (pass) termEarned += e.Course.Credits;
            }
            cumPoints += termPoints; cumGpaCredits += termGpaCredits; cumEarned += termEarned;
            double termGpa = termGpaCredits == 0 ? 0 : Math.Round(termPoints / termGpaCredits, 2);
            double cgpa = cumGpaCredits == 0 ? 0 : Math.Round(cumPoints / cumGpaCredits, 2);
            var standing = Standing(cgpa, termGpa, termGpaCredits, ref consecutiveProbation);
            tt.Add(new TranscriptTerm($"{g.Key.Name} {g.Key.Year}", courses, termGpa, termEarned, cgpa, cumEarned, standing.ToString()));
        }

        double finalCgpa = cumGpaCredits == 0 ? 0 : Math.Round(cumPoints / cumGpaCredits, 2);
        int required = student.Programme?.CreditsRequired ?? 0;
        double minGpa = (student.Programme?.Level == ProgrammeLevel.Masters) ? 3.0 : 2.0;
        bool eligible = cumEarned >= required && finalCgpa >= minGpa;
        string current = tt.Count > 0 ? tt[^1].Standing : AcademicStanding.GoodStanding.ToString();
        return new AcademicRecord(student.Id, student.StudentNumber, $"{student.FirstName} {student.LastName}",
            student.Programme?.Name ?? "", student.Programme?.Level.ToString() ?? "", finalCgpa, cumEarned, required, current, eligible, tt);
    }

    AcademicStanding Standing(double cgpa, double termGpa, int termCredits, ref int consecutiveProbation)
    {
        if (cgpa < SuspensionGpa) { consecutiveProbation = 0; return AcademicStanding.Suspension; }
        if (cgpa < GoodStandingGpa)
        {
            consecutiveProbation++;
            return consecutiveProbation >= 2 ? AcademicStanding.Suspension : AcademicStanding.Probation;
        }
        consecutiveProbation = 0;
        return (termGpa >= DeansListTermGpa && termCredits >= DeansListMinCredits) ? AcademicStanding.DeansList : AcademicStanding.GoodStanding;
    }

    public async Task<string> CurrentStandingAsync(int studentId, CancellationToken ct = default)
        => (await BuildAsync(studentId, ct)).CurrentStanding;
}
