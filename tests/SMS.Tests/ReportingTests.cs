using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.AcademicRecords;
using SMS.Infrastructure.Grading;
using SMS.Infrastructure.Persistence;
using SMS.Infrastructure.Reporting;
using Xunit;

namespace SMS.Tests;

public class ReportingTests
{
    static SmsDbContext NewDb() => new(new DbContextOptionsBuilder<SmsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    static ReportingService Svc(SmsDbContext db) => new(db, new AcademicRecordService(db, new GradingService(db)));

    static async Task<(Programme prog, Term term, Course c)> Seed(SmsDbContext db)
    {
        var camp = new Campus { Code = "M", Name = "Main" }; var sch = new School { Code = "S", Name = "Sci", Campus = camp };
        var prog = new Programme { Code = "P", Name = "BSc", School = sch, CreditsRequired = 120, Level = ProgrammeLevel.Bachelors };
        var scheme = new GradeScheme { Name = "UG", Level = ProgrammeLevel.Bachelors, EffectiveFrom = new DateOnly(2020,1,1), IsActive = true, Bands =
        {
            new GradeBand { Letter = "A", MinPercent = 80, MaxPercent = 100, QualityPoints = 4, IsPass = true },
            new GradeBand { Letter = "F", MinPercent = 0, MaxPercent = 49, QualityPoints = 0, IsPass = false },
        }};
        var term = new Term { Name = "Fall", Year = 2026, Type = TermType.Semester, IsActive = true };
        var c = new Course { Code = "CS101", Title = "Intro", Credits = 3, Programme = prog };
        db.AddRange(camp, sch, prog, scheme, term, c); await db.SaveChangesAsync();
        return (prog, term, c);
    }

    [Fact]
    public async Task Overview_aggregates_status_grades_passrate_funnel_and_finance()
    {
        using var db = NewDb(); var (prog, term, c) = await Seed(db);
        var active = new Student { StudentNumber = "S1", FirstName = "A", LastName = "L", Email = "a@x.edu", Status = StudentStatus.Active, Programme = prog };
        var grad = new Student { StudentNumber = "S2", FirstName = "B", LastName = "M", Email = "b@x.edu", Status = StudentStatus.Graduated, Programme = prog };
        db.AddRange(active, grad);
        db.Enrollments.AddRange(
            new Enrollment { Student = active, Course = c, Term = term, Status = EnrollmentStatus.Completed, LetterGrade = "A", FinalExamMark = 90 },
            new Enrollment { Student = grad, Course = c, Term = term, Status = EnrollmentStatus.Completed, LetterGrade = "F", FinalExamMark = 30 });
        db.Leads.Add(new Lead { FirstName = "P", LastName = "Q", Status = LeadStatus.New });
        db.Applications.AddRange(
            new AdmissionApplication { ApplicationNumber = "A1", FirstName = "P", LastName = "Q", ProgrammeId = prog.Id, IntakeTermId = term.Id, Status = ApplicationStatus.Accepted },
            new AdmissionApplication { ApplicationNumber = "A2", FirstName = "R", LastName = "S", ProgrammeId = prog.Id, IntakeTermId = term.Id, Status = ApplicationStatus.Declined });
        db.FinancialTransactions.AddRange(
            new FinancialTransaction { Student = active, Type = TransactionType.Charge, Amount = 1000m },
            new FinancialTransaction { Student = active, Type = TransactionType.Payment, Amount = -400m });
        await db.SaveChangesAsync();

        var o = await Svc(db).OverviewAsync();
        Assert.Equal(2, o.TotalStudents);
        Assert.Equal(1, o.Graduates);
        Assert.Contains(o.StudentsByStatus, x => x.Name == "Active" && x.Count == 1);
        Assert.Contains(o.GradeDistribution, x => x.Name == "A" && x.Count == 1);
        var pr = Assert.Single(o.PassRates);
        Assert.Equal(2, pr.Graded); Assert.Equal(1, pr.Passed); Assert.Equal(50.0, pr.PassRate);   // A passes, F fails
        Assert.Equal(2, o.Admissions.Applications);
        Assert.Equal(1, o.Admissions.Accepted);
        Assert.Equal(1000m, o.Finance.Charges);
        Assert.Equal(400m, o.Finance.Payments);
        Assert.Equal(600m, o.Finance.Outstanding);   // 1000 - 400
    }

    [Fact]
    public async Task Enrolment_csv_has_header_and_rows()
    {
        using var db = NewDb(); var (prog, _, _) = await Seed(db);
        db.Students.Add(new Student { StudentNumber = "S9", FirstName = "Zoe", LastName = "X", Email = "z@x.edu", Status = StudentStatus.Active, Programme = prog });
        await db.SaveChangesAsync();
        var csv = await Svc(db).EnrolmentCsvAsync();
        Assert.StartsWith("StudentNumber,FirstName,LastName,Programme,Status", csv);
        Assert.Contains("S9,Zoe,X,BSc,Active", csv);
    }
}
