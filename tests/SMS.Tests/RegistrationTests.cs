using Microsoft.EntityFrameworkCore;
using SMS.Infrastructure.Calendar;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;
using SMS.Infrastructure.Registration;
using Xunit;

namespace SMS.Tests;

public class RegistrationTests
{
    static SmsDbContext NewDb() => new(new DbContextOptionsBuilder<SmsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    static async Task<(Programme prog, Term term, Course c1, Course c2, List<Student> studs)> Seed(SmsDbContext db, int nStudents = 3)
    {
        var camp = new Campus { Code = "M", Name = "Main" }; var sch = new School { Code = "S", Name = "Sci", Campus = camp };
        var prog = new Programme { Code = "P", Name = "Prog", School = sch, CreditsRequired = 120 };
        var term = new Term { Name = "Fall", Year = 2026, Type = TermType.Semester, IsActive = true };
        var c1 = new Course { Code = "CS101", Title = "Intro", Credits = 3, Programme = prog };
        var c2 = new Course { Code = "CS102", Title = "Data", Credits = 3, Programme = prog };
        var studs = new List<Student>();
        for (int i = 0; i < nStudents; i++) { var s = new Student { StudentNumber = $"S{i}", FirstName = "F" + i, LastName = "L", Email = $"s{i}@x.edu", Status = StudentStatus.Active, Programme = prog }; studs.Add(s); db.Students.Add(s); }
        db.AddRange(camp, sch, prog, term, c1, c2); await db.SaveChangesAsync();
        return (prog, term, c1, c2, studs);
    }

    [Fact]
    public async Task Capacity_full_waitlists_then_drop_promotes_next()
    {
        using var db = NewDb(); var (_, term, c1, _, studs) = await Seed(db, 3);
        var svc = new RegistrationService(db, new AcademicCalendarService(db));
        var sec = await svc.AddSectionAsync(c1.Id, term.Id, "01", capacity: 1, staffFacultyId: null);

        var r1 = await svc.RegisterAsync(studs[0].Id, sec.Id);
        var r2 = await svc.RegisterAsync(studs[1].Id, sec.Id);
        Assert.Equal(EnrollmentStatus.Registered, r1.Status);
        Assert.Equal(EnrollmentStatus.Waitlisted, r2.Status);   // section full

        await svc.DropAsync(studs[0].Id, sec.Id);               // frees a seat
        var sched = await svc.StudentScheduleAsync(studs[1].Id, term.Id);
        Assert.Single(sched);
        var roster = await svc.RosterAsync(sec.Id);
        Assert.Contains(roster, x => x.StudentId == studs[1].Id && x.Status == "Registered");  // promoted
    }

    [Fact]
    public async Task Active_hold_blocks_registration_until_released()
    {
        using var db = NewDb(); var (_, term, c1, _, studs) = await Seed(db, 1);
        var svc = new RegistrationService(db, new AcademicCalendarService(db));
        var sec = await svc.AddSectionAsync(c1.Id, term.Id, "01", 30, null);
        var hold = await svc.PlaceHoldAsync(studs[0].Id, HoldType.Financial, "Owes fees", "fin");

        var blocked = await svc.RegisterAsync(studs[0].Id, sec.Id);
        Assert.False(blocked.Success);
        Assert.Contains("hold", blocked.Message, StringComparison.OrdinalIgnoreCase);

        await svc.ReleaseHoldAsync(hold.Id, "fin");
        var ok = await svc.RegisterAsync(studs[0].Id, sec.Id);
        Assert.True(ok.Success);
    }

    [Fact]
    public async Task Prerequisite_must_be_completed()
    {
        using var db = NewDb(); var (_, term, c1, c2, studs) = await Seed(db, 1);
        var svc = new RegistrationService(db, new AcademicCalendarService(db));
        await svc.AddPrerequisiteAsync(c2.Id, c1.Id);                  // CS102 needs CS101
        var sec2 = await svc.AddSectionAsync(c2.Id, term.Id, "01", 30, null);

        var blocked = await svc.RegisterAsync(studs[0].Id, sec2.Id);
        Assert.False(blocked.Success);
        Assert.Contains("prerequisite", blocked.Message, StringComparison.OrdinalIgnoreCase);

        // complete CS101, then CS102 registration succeeds
        db.Enrollments.Add(new Enrollment { StudentId = studs[0].Id, CourseId = c1.Id, TermId = term.Id, Status = EnrollmentStatus.Completed, LetterGrade = "A" });
        await db.SaveChangesAsync();
        var ok = await svc.RegisterAsync(studs[0].Id, sec2.Id);
        Assert.True(ok.Success);
    }

    [Fact]
    public async Task Cannot_register_twice_for_same_course_in_a_term()
    {
        using var db = NewDb(); var (_, term, c1, _, studs) = await Seed(db, 1);
        var svc = new RegistrationService(db, new AcademicCalendarService(db));
        var a = await svc.AddSectionAsync(c1.Id, term.Id, "01", 30, null);
        var b = await svc.AddSectionAsync(c1.Id, term.Id, "02", 30, null);
        Assert.True((await svc.RegisterAsync(studs[0].Id, a.Id)).Success);
        var dup = await svc.RegisterAsync(studs[0].Id, b.Id);         // same course, other section
        Assert.False(dup.Success);
        Assert.Contains("Already", dup.Message);
    }
}
