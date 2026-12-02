using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Curriculum;
using SMS.Infrastructure.Persistence;
using Xunit;

namespace SMS.Tests;

public class DegreeAuditTests
{
    static SmsDbContext NewDb() => new(new DbContextOptionsBuilder<SmsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    static async Task<(Programme prog, Term term, Course c1, Course c2, Course c3, Student s)> Seed(SmsDbContext db)
    {
        var camp = new Campus { Code = "M", Name = "Main" }; var sch = new School { Code = "S", Name = "Sci", Campus = camp };
        var prog = new Programme { Code = "P", Name = "BSc", School = sch, CreditsRequired = 9 };
        var term = new Term { Name = "Fall", Year = 2026, Type = TermType.Semester };
        var c1 = new Course { Code = "CS101", Title = "Intro", Credits = 3, Programme = prog };
        var c2 = new Course { Code = "CS102", Title = "Data", Credits = 3, Programme = prog };
        var c3 = new Course { Code = "CS201", Title = "Algos", Credits = 3, Programme = prog };
        var s = new Student { StudentNumber = "S1", FirstName = "A", LastName = "L", Email = "a@x.edu", Status = StudentStatus.Active, Programme = prog };
        db.AddRange(camp, sch, prog, term, c1, c2, c3, s); await db.SaveChangesAsync();
        return (prog, term, c1, c2, c3, s);
    }
    static async Task Complete(SmsDbContext db, int sid, int courseId, int termId)
    { db.Enrollments.Add(new Enrollment { StudentId = sid, CourseId = courseId, TermId = termId, Status = EnrollmentStatus.Completed, LetterGrade = "A" }); await db.SaveChangesAsync(); }

    [Fact]
    public async Task AllOf_requirement_lists_remaining_and_blocks_eligibility()
    {
        using var db = NewDb(); var (prog, term, c1, c2, c3, s) = await Seed(db);
        var svc = new DegreeAuditService(db);
        await svc.AddRequirementAsync(prog.Id, "Core", RequirementKind.AllOf, 0, new[] { c1.Id, c2.Id });
        await Complete(db, s.Id, c1.Id, term.Id);          // CS101 done, CS102 not

        var audit = await svc.AuditAsync(s.Id);
        var core = audit.Requirements.Single();
        Assert.False(core.Satisfied);
        Assert.Contains("CS102", core.Remaining);
        Assert.Contains("CS101", core.Completed);
        Assert.False(audit.Eligible);                      // requirement unmet + credits short
    }

    [Fact]
    public async Task CreditsFrom_requirement_satisfied_by_enough_credits()
    {
        using var db = NewDb(); var (prog, term, c1, c2, c3, s) = await Seed(db);
        var svc = new DegreeAuditService(db);
        await svc.AddRequirementAsync(prog.Id, "Electives", RequirementKind.CreditsFrom, 3, new[] { c2.Id, c3.Id });
        await Complete(db, s.Id, c3.Id, term.Id);          // 3 credits from the pool

        var audit = await svc.AuditAsync(s.Id);
        Assert.True(audit.Requirements.Single().Satisfied); // 3 >= 3
    }

    [Fact]
    public async Task Eligible_when_all_requirements_met_and_credits_reached()
    {
        using var db = NewDb(); var (prog, term, c1, c2, c3, s) = await Seed(db);
        var svc = new DegreeAuditService(db);
        await svc.AddRequirementAsync(prog.Id, "Core", RequirementKind.AllOf, 0, new[] { c1.Id, c2.Id });
        await svc.AddRequirementAsync(prog.Id, "Electives", RequirementKind.CreditsFrom, 3, new[] { c3.Id });
        await Complete(db, s.Id, c1.Id, term.Id); await Complete(db, s.Id, c2.Id, term.Id); await Complete(db, s.Id, c3.Id, term.Id);

        var audit = await svc.AuditAsync(s.Id);
        Assert.True(audit.AllRequirementsMet);
        Assert.Equal(9, audit.CreditsCompleted);
        Assert.True(audit.Eligible);
    }
}
