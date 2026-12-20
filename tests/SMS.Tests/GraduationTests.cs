using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.AcademicRecords;
using SMS.Infrastructure.Accounting;
using SMS.Infrastructure.Curriculum;
using SMS.Infrastructure.Finance;
using SMS.Infrastructure.Graduation;
using SMS.Infrastructure.Grading;
using SMS.Infrastructure.Persistence;
using Xunit;

namespace SMS.Tests;

public class GraduationTests
{
    static SmsDbContext NewDb() => new(new DbContextOptionsBuilder<SmsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    static GraduationService Svc(SmsDbContext db)
    {
        var grading = new GradingService(db);
        return new GraduationService(db, new DegreeAuditService(db), new AcademicRecordService(db, grading), new FinanceService(db, new NullAccountingProvider()));
    }

    // Programme requiring 6 credits, a 4.0 scheme, one Core requirement over both courses.
    static async Task<(Student s, Term term, Course c1, Course c2)> Seed(SmsDbContext db, bool complete = true)
    {
        var camp = new Campus { Code = "M", Name = "Main" }; var sch = new School { Code = "S", Name = "Sci", Campus = camp };
        var prog = new Programme { Code = "P", Name = "BSc", School = sch, CreditsRequired = 6, Level = ProgrammeLevel.Bachelors };
        var scheme = new GradeScheme { Name = "UG", Level = ProgrammeLevel.Bachelors, EffectiveFrom = new DateOnly(2020,1,1), IsActive = true, Bands =
        {
            new GradeBand { Letter = "A", MinPercent = 80, MaxPercent = 100, QualityPoints = 4, IsPass = true },
            new GradeBand { Letter = "B", MinPercent = 70, MaxPercent = 79.99, QualityPoints = 3, IsPass = true },
            new GradeBand { Letter = "F", MinPercent = 0, MaxPercent = 69.99, QualityPoints = 0, IsPass = false },
        }};
        var term = new Term { Name = "Fall", Year = 2026, Type = TermType.Semester, IsActive = true };
        var c1 = new Course { Code = "C1", Title = "One", Credits = 3, Programme = prog };
        var c2 = new Course { Code = "C2", Title = "Two", Credits = 3, Programme = prog };
        var s = new Student { StudentNumber = "S1", FirstName = "Grad", LastName = "Uand", Email = "g@x.edu", Status = StudentStatus.Active, Programme = prog };
        db.AddRange(camp, sch, prog, scheme, term, c1, c2, s);
        db.ProgramRequirements.Add(new ProgramRequirement { Programme = prog, Name = "Core", Kind = RequirementKind.AllOf, Courses = { new RequirementCourse { Course = c1 }, new RequirementCourse { Course = c2 } } });
        if (complete)
            db.Enrollments.AddRange(
                new Enrollment { Student = s, Course = c1, Term = term, Status = EnrollmentStatus.Completed, LetterGrade = "A", FinalExamMark = 90 },
                new Enrollment { Student = s, Course = c2, Term = term, Status = EnrollmentStatus.Completed, LetterGrade = "B", FinalExamMark = 75 });
        await db.SaveChangesAsync();
        return (s, term, c1, c2);
    }

    [Fact]
    public async Task Clearance_passes_when_requirements_credits_cgpa_balance_and_holds_ok()
    {
        using var db = NewDb(); var (s, _, _, _) = await Seed(db);
        var cl = await Svc(db).ClearanceAsync(s.Id);
        Assert.True(cl.Cleared);
        Assert.All(cl.Checks, c => Assert.True(c.Passed));
    }

    [Fact]
    public async Task Approve_blocked_until_cleared_then_issues_certificate_and_confers()
    {
        using var db = NewDb(); var (s, term, _, _) = await Seed(db);
        var svc = Svc(db);
        var app = await svc.ApplyAsync(s.Id, term.Id);
        // add a hold -> clearance fails -> approve blocked
        db.RegistrationHolds.Add(new RegistrationHold { StudentId = s.Id, Type = HoldType.Financial, Reason = "fees", Active = true });
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.ApproveAsync(app.Id, "registrar"));

        // release the hold -> approve succeeds, certificate issued, student conferred
        var h = await db.RegistrationHolds.FirstAsync(); h.Active = false; await db.SaveChangesAsync();
        var approved = await svc.ApproveAsync(app.Id, "registrar");
        Assert.Equal(GraduationStatus.Approved, approved.Status);
        Assert.False(string.IsNullOrEmpty(approved.CertificateNumber));
        Assert.Equal(StudentStatus.Graduated, (await db.Students.FindAsync(s.Id))!.Status);
    }

    [Fact]
    public async Task Assign_to_convocation_marks_graduated()
    {
        using var db = NewDb(); var (s, term, _, _) = await Seed(db);
        var svc = Svc(db);
        var app = await svc.ApplyAsync(s.Id, term.Id);
        await svc.ApproveAsync(app.Id, "registrar");
        var conv = await svc.CreateConvocationAsync("Fall Convocation", DateOnly.FromDateTime(DateTime.UtcNow), "Arena");
        await svc.AssignToConvocationAsync(app.Id, conv.Id);
        var reloaded = await svc.GetAsync(app.Id);
        Assert.Equal(GraduationStatus.Graduated, reloaded!.Status);
        Assert.Equal(conv.Id, reloaded.ConvocationId);
    }
}
