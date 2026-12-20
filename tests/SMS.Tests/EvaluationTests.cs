using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Evaluations;
using SMS.Infrastructure.Persistence;
using Xunit;

namespace SMS.Tests;

public class EvaluationTests
{
    static SmsDbContext NewDb() => new(new DbContextOptionsBuilder<SmsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    static async Task<(CourseSection sec, Student s, EvaluationQuestion rate, EvaluationQuestion text)> Seed(SmsDbContext db)
    {
        var camp = new Campus { Code = "M", Name = "Main" }; var sch = new School { Code = "S", Name = "Sci", Campus = camp };
        var prog = new Programme { Code = "P", Name = "BSc", School = sch, CreditsRequired = 120 };
        var term = new Term { Name = "Fall", Year = 2026, Type = TermType.Semester, IsActive = true };
        var c = new Course { Code = "CS101", Title = "Intro", Credits = 3, Programme = prog };
        var sec = new CourseSection { Course = c, Term = term, SectionCode = "01", Capacity = 30 };
        var s = new Student { StudentNumber = "S1", FirstName = "A", LastName = "L", Email = "a@x.edu", Status = StudentStatus.Active, Programme = prog };
        var rate = new EvaluationQuestion { Text = "Clear?", Type = EvalQuestionType.Rating, SortOrder = 1 };
        var text = new EvaluationQuestion { Text = "Comments?", Type = EvalQuestionType.Text, SortOrder = 2 };
        db.AddRange(camp, sch, prog, term, c, sec, s, rate, text);
        db.Enrollments.Add(new Enrollment { Student = s, Course = c, Term = term, CourseSection = sec, Status = EnrollmentStatus.Registered });
        await db.SaveChangesAsync();
        return (sec, s, rate, text);
    }

    [Fact]
    public async Task Submit_then_results_average_and_comments()
    {
        using var db = NewDb(); var (sec, s, rate, text) = await Seed(db);
        var svc = new EvaluationService(db);
        await svc.SubmitAsync(sec.Id, s.Id, new[] { new AnswerInput(rate.Id, 4, null), new AnswerInput(text.Id, null, "Great course") });

        var r = await svc.ResultsAsync(sec.Id);
        Assert.Equal(1, r.Responses);
        var rq = r.Questions.First(q => q.QuestionId == rate.Id);
        Assert.Equal(4, rq.AverageRating);
        var tq = r.Questions.First(q => q.QuestionId == text.Id);
        Assert.Contains("Great course", tq.Comments);
    }

    [Fact]
    public async Task Cannot_submit_twice()
    {
        using var db = NewDb(); var (sec, s, rate, _) = await Seed(db);
        var svc = new EvaluationService(db);
        await svc.SubmitAsync(sec.Id, s.Id, new[] { new AnswerInput(rate.Id, 5, null) });
        Assert.True(await svc.HasCompletedAsync(sec.Id, s.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SubmitAsync(sec.Id, s.Id, new[] { new AnswerInput(rate.Id, 1, null) }));
    }

    [Fact]
    public async Task Only_enrolled_students_can_evaluate()
    {
        using var db = NewDb(); var (sec, _, rate, _) = await Seed(db);
        var other = new Student { StudentNumber = "S2", FirstName = "B", LastName = "M", Email = "b@x.edu", Status = StudentStatus.Active, ProgrammeId = sec.Course.ProgrammeId };
        db.Students.Add(other); await db.SaveChangesAsync();
        var svc = new EvaluationService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SubmitAsync(sec.Id, other.Id, new[] { new AnswerInput(rate.Id, 5, null) }));
    }

    [Fact]
    public async Task Responses_are_anonymous_not_linked_to_the_student()
    {
        using var db = NewDb(); var (sec, s, rate, _) = await Seed(db);
        var svc = new EvaluationService(db);
        await svc.SubmitAsync(sec.Id, s.Id, new[] { new AnswerInput(rate.Id, 5, null) });
        // the response carries no student id; only the separate completion record does
        var resp = await db.EvaluationResponses.FirstAsync();
        Assert.Equal(sec.Id, resp.CourseSectionId);
        Assert.True(await db.EvaluationCompletions.AnyAsync(c => c.StudentId == s.Id && c.CourseSectionId == sec.Id));
    }
}
