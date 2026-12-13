using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Calendar;
using SMS.Infrastructure.Faculty;
using SMS.Infrastructure.Persistence;
using SMS.Infrastructure.Registration;
using Xunit;

namespace SMS.Tests;

public class FacultyWorkloadTests
{
    static SmsDbContext NewDb() => new(new DbContextOptionsBuilder<SmsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    static FacultyWorkloadService Svc(SmsDbContext db) => new(db, new RegistrationService(db, new AcademicCalendarService(db)));

    [Fact]
    public async Task Assign_and_aggregate_workload_with_overload_flag()
    {
        using var db = NewDb();
        var camp = new Campus { Code = "M", Name = "Main" }; var sch = new School { Code = "S", Name = "Sci", Campus = camp };
        var prog = new Programme { Code = "P", Name = "BSc", School = sch, CreditsRequired = 120 };
        var term = new Term { Name = "Fall", Year = 2026, Type = TermType.Semester, IsActive = true };
        // four 4-credit courses -> 16 credits if all taught by one person (> 12 cap -> overloaded)
        var courses = Enumerable.Range(1, 4).Select(i => new Course { Code = "C" + i, Title = "C" + i, Credits = 4, Programme = prog }).ToArray();
        var staff = new StaffFaculty { StaffNumber = "T1", FirstName = "Don", LastName = "Knuth", Department = "CS" };
        var stu = new Student { StudentNumber = "S1", FirstName = "A", LastName = "L", Email = "a@x.edu", Status = StudentStatus.Active, Programme = prog };
        db.AddRange(camp, sch, prog, term, staff, stu); db.AddRange(courses); await db.SaveChangesAsync();

        var reg = new RegistrationService(db, new AcademicCalendarService(db));
        var svc = Svc(db);
        var secs = new List<CourseSection>();
        foreach (var c in courses) secs.Add(await reg.AddSectionAsync(c.Id, term.Id, "01", 30, null));
        foreach (var s in secs) await svc.AssignInstructorAsync(s.Id, staff.Id);   // assign all four to one instructor
        await reg.RegisterAsync(stu.Id, secs[0].Id);                                 // one student in the first section

        var load = await svc.WorkloadAsync(term.Id);
        var w = Assert.Single(load);
        Assert.Equal(staff.Id, w.StaffFacultyId);
        Assert.Equal(4, w.Sections);
        Assert.Equal(16, w.Credits);
        Assert.Equal(1, w.Students);
        Assert.True(w.Overloaded);        // 16 > 12 cap

        await svc.AssignInstructorAsync(secs[3].Id, null);   // unassign one section
        var load2 = await svc.WorkloadAsync(term.Id);
        Assert.Equal(3, load2.Single().Sections);
        Assert.False(load2.Single().Overloaded);             // 12 credits, within cap
    }
}
