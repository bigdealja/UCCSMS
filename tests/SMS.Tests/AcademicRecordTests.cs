using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.AcademicRecords;
using SMS.Infrastructure.Grading;
using SMS.Infrastructure.Persistence;
using Xunit;

namespace SMS.Tests;

public class AcademicRecordTests
{
    static SmsDbContext NewDb() => new(new DbContextOptionsBuilder<SmsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    // A simple 4.0 scheme: A=4 (>=80), B=3 (>=70), C=2 (>=60), F=0 (<60, fail).
    static async Task<(Programme prog, Term t1, Term t2, Course[] c, Student s)> Seed(SmsDbContext db)
    {
        var camp = new Campus { Code = "M", Name = "Main" }; var sch = new School { Code = "S", Name = "Sci", Campus = camp };
        var prog = new Programme { Code = "P", Name = "BSc", School = sch, CreditsRequired = 12, Level = ProgrammeLevel.Bachelors };
        var scheme = new GradeScheme { Name = "UG", Level = ProgrammeLevel.Bachelors, EffectiveFrom = new DateOnly(2020,1,1), IsActive = true, Bands =
        {
            new GradeBand { Letter = "A", MinPercent = 80, MaxPercent = 100, QualityPoints = 4, IsPass = true },
            new GradeBand { Letter = "B", MinPercent = 70, MaxPercent = 79.99, QualityPoints = 3, IsPass = true },
            new GradeBand { Letter = "C", MinPercent = 60, MaxPercent = 69.99, QualityPoints = 2, IsPass = true },
            new GradeBand { Letter = "F", MinPercent = 0, MaxPercent = 59.99, QualityPoints = 0, IsPass = false },
        }};
        var t1 = new Term { Name = "Fall", Year = 2025, Type = TermType.Semester, StartDate = new DateOnly(2025,8,1) };
        var t2 = new Term { Name = "Spring", Year = 2026, Type = TermType.Semester, StartDate = new DateOnly(2026,1,1) };
        var c = new[] {
            new Course { Code="C1", Title="One", Credits=3, Programme=prog }, new Course { Code="C2", Title="Two", Credits=3, Programme=prog },
            new Course { Code="C3", Title="Three", Credits=3, Programme=prog }, new Course { Code="C4", Title="Four", Credits=3, Programme=prog } };
        var s = new Student { StudentNumber = "S1", FirstName = "A", LastName = "L", Email = "a@x.edu", Status = StudentStatus.Active, Programme = prog };
        db.AddRange(camp, sch, prog, scheme, t1, t2, s); db.AddRange(c); await db.SaveChangesAsync();
        return (prog, t1, t2, c, s);
    }
    static AcademicRecordService Svc(SmsDbContext db) => new(db, new GradingService(db));

    [Fact]
    public async Task Term_and_cumulative_gpa_roll_up_across_terms()
    {
        using var db = NewDb(); var (prog, t1, t2, c, s) = await Seed(db);
        // Term 1: A (4.0), C (2.0) -> term GPA 3.0.  Term 2: B (3.0), A (4.0) -> term GPA 3.5.
        db.Enrollments.AddRange(
            new Enrollment { StudentId = s.Id, CourseId = c[0].Id, TermId = t1.Id, Status = EnrollmentStatus.Completed, FinalExamMark = 90 },
            new Enrollment { StudentId = s.Id, CourseId = c[1].Id, TermId = t1.Id, Status = EnrollmentStatus.Completed, FinalExamMark = 65 },
            new Enrollment { StudentId = s.Id, CourseId = c[2].Id, TermId = t2.Id, Status = EnrollmentStatus.Completed, FinalExamMark = 75 },
            new Enrollment { StudentId = s.Id, CourseId = c[3].Id, TermId = t2.Id, Status = EnrollmentStatus.Completed, FinalExamMark = 85 });
        await db.SaveChangesAsync();

        var rec = await Svc(db).BuildAsync(s.Id);
        Assert.Equal(2, rec.Terms.Count);
        Assert.Equal(3.0, rec.Terms[0].TermGpa);
        Assert.Equal(3.0, rec.Terms[0].CumulativeGpa);
        Assert.Equal(3.5, rec.Terms[1].TermGpa);
        Assert.Equal(3.25, rec.Terms[1].CumulativeGpa);     // (4+2+3+4)*3 / (4*3) = 3.25
        Assert.Equal(12, rec.CreditsEarned);
        Assert.True(rec.Eligible);                           // 12/12 credits, CGPA 3.25 >= 2.0
    }

    [Fact]
    public async Task Low_gpa_is_probation_then_suspension_on_repeat()
    {
        using var db = NewDb(); var (prog, t1, t2, c, s) = await Seed(db);
        // Two weak terms (all C -> 2.0 is fine; use F to drop below 2.0). Term1: F + C -> gpa 1.0 (probation).
        db.Enrollments.AddRange(
            new Enrollment { StudentId = s.Id, CourseId = c[0].Id, TermId = t1.Id, Status = EnrollmentStatus.Completed, FinalExamMark = 50 }, // F
            new Enrollment { StudentId = s.Id, CourseId = c[1].Id, TermId = t1.Id, Status = EnrollmentStatus.Completed, FinalExamMark = 65 }, // C
            new Enrollment { StudentId = s.Id, CourseId = c[2].Id, TermId = t2.Id, Status = EnrollmentStatus.Completed, FinalExamMark = 55 }, // F
            new Enrollment { StudentId = s.Id, CourseId = c[3].Id, TermId = t2.Id, Status = EnrollmentStatus.Completed, FinalExamMark = 58 });// F
        await db.SaveChangesAsync();

        var rec = await Svc(db).BuildAsync(s.Id);
        Assert.Equal("Probation", rec.Terms[0].Standing);    // CGPA 1.0 after term 1
        Assert.Equal("Suspension", rec.Terms[1].Standing);   // second consecutive sub-2.0 term
        Assert.Equal("Suspension", rec.CurrentStanding);
        Assert.False(rec.Eligible);
    }

    [Fact]
    public async Task Strong_term_earns_deans_list()
    {
        using var db = NewDb(); var (prog, t1, t2, c, s) = await Seed(db);
        // Term 1: three A's (9 credits, 4.0) -> Dean's List.
        db.Enrollments.AddRange(
            new Enrollment { StudentId = s.Id, CourseId = c[0].Id, TermId = t1.Id, Status = EnrollmentStatus.Completed, FinalExamMark = 95 },
            new Enrollment { StudentId = s.Id, CourseId = c[1].Id, TermId = t1.Id, Status = EnrollmentStatus.Completed, FinalExamMark = 92 },
            new Enrollment { StudentId = s.Id, CourseId = c[2].Id, TermId = t1.Id, Status = EnrollmentStatus.Completed, FinalExamMark = 88 });
        await db.SaveChangesAsync();
        var rec = await Svc(db).BuildAsync(s.Id);
        Assert.Equal("DeansList", rec.Terms[0].Standing);
    }
}
