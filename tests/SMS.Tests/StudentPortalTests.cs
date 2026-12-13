using Microsoft.EntityFrameworkCore;
using SMS.Infrastructure.Calendar;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Accounting;
using SMS.Infrastructure.Billing;
using SMS.Infrastructure.Curriculum;
using SMS.Infrastructure.Finance;
using SMS.Infrastructure.Persistence;
using SMS.Infrastructure.Portal;
using SMS.Infrastructure.Registration;
using SMS.Infrastructure.SchoolOps;
using Xunit;

namespace SMS.Tests;

public class StudentPortalTests
{
    static SmsDbContext NewDb() => new(new DbContextOptionsBuilder<SmsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    static StudentPortalService NewSvc(SmsDbContext db)
    {
        var finance = new FinanceService(db, new NullAccountingProvider());
        return new StudentPortalService(db, new RegistrationService(db, new AcademicCalendarService(db)), new BillingService(db, finance), new DegreeAuditService(db), new NoticeService(db));
    }

    [Fact]
    public async Task Portal_aggregates_schedule_grades_account_and_self_registration()
    {
        using var db = NewDb();
        var camp = new Campus { Code = "M", Name = "Main" }; var sch = new School { Code = "S", Name = "Sci", Campus = camp };
        var prog = new Programme { Code = "P", Name = "BSc", School = sch, CreditsRequired = 6 };
        var term = new Term { Name = "Fall", Year = 2026, Type = TermType.Semester, IsActive = true };
        var c1 = new Course { Code = "CS101", Title = "Intro", Credits = 3, Programme = prog };
        var c2 = new Course { Code = "CS102", Title = "Data", Credits = 3, Programme = prog };
        var s = new Student { StudentNumber = "S0001", FirstName = "Ada", LastName = "L", Email = "a@x.edu", Status = StudentStatus.Active, Programme = prog };
        db.AddRange(camp, sch, prog, term, c1, c2, s);
        db.Enrollments.Add(new Enrollment { Student = s, Course = c1, Term = term, Status = EnrollmentStatus.Completed, LetterGrade = "A" });
        db.Notices.Add(new Notice { Title = "Welcome", Body = "Hi", Audience = NoticeAudience.Students });
        await db.SaveChangesAsync();

        var svc = NewSvc(db);
        var sec = await new RegistrationService(db, new AcademicCalendarService(db)).AddSectionAsync(c2.Id, term.Id, "01", 30, null);

        // resolve "me" by student number
        Assert.Equal(s.Id, await svc.ResolveStudentIdAsync("S0001"));

        var before = await svc.GetAsync(s.Id);
        Assert.Equal("Ada L", before.Name);
        Assert.Single(before.Grades);                       // completed CS101
        Assert.Contains(before.OpenSections, x => x.Id == sec.Id);  // CS102 open to register
        Assert.False(before.Blocked);
        Assert.Contains(before.Notices, n => n.Title == "Welcome");

        // self-register into CS102
        var r = await svc.RegisterAsync(s.Id, sec.Id);
        Assert.True(r.Success);
        var after = await svc.GetAsync(s.Id);
        Assert.Single(after.Schedule);                      // now enrolled in CS102
        Assert.DoesNotContain(after.OpenSections, x => x.Id == sec.Id);
    }
}
