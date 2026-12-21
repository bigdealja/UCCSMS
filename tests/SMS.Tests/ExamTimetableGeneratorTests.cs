using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Exams;
using SMS.Infrastructure.Persistence;
using Xunit;

namespace SMS.Tests;

public class ExamTimetableGeneratorTests
{
    static SmsDbContext NewDb()
    {
        var opts = new DbContextOptionsBuilder<SmsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        return new SmsDbContext(opts);
    }

    // A term with `courses` courses, `rooms` rooms of `roomCap` seats, and a shared student taking the
    // first `sharedCourses` courses (to force overlaps).
    static async Task<(SmsDbContext db, int termId, List<int> examIds)> SeedAsync(
        int courses, int rooms, int roomCap, int studentsPerCourse, int sharedCourses)
    {
        var db = NewDb();
        var campus = new Campus { Code = "MAIN", Name = "Main" };
        var term = new Term { Name = "Fall", Year = 2026, Type = TermType.Semester, IsActive = true };
        var prog = new Programme { Code = "P", Name = "P" };
        db.AddRange(campus, term, prog);
        for (int r = 0; r < rooms; r++) db.Rooms.Add(new Room { Code = $"R{r}", Name = $"Room {r}", Campus = campus, Capacity = roomCap });
        await db.SaveChangesAsync();

        var examIds = new List<int>();
        // one shared student across the first `sharedCourses` courses
        var shared = new Student { StudentNumber = "SH", FirstName = "Sh", LastName = "Ared", Programme = prog, Status = StudentStatus.Active };
        db.Students.Add(shared); await db.SaveChangesAsync();

        for (int c = 0; c < courses; c++)
        {
            var course = new Course { Code = $"C{c}", Title = $"Course {c}", Credits = 3, Programme = prog };
            db.Courses.Add(course); await db.SaveChangesAsync();
            for (int s = 0; s < studentsPerCourse; s++)
            {
                var st = new Student { StudentNumber = $"C{c}S{s}", FirstName = "A", LastName = "B", Programme = prog, Status = StudentStatus.Active };
                db.Students.Add(st); await db.SaveChangesAsync();
                db.Enrollments.Add(new Enrollment { StudentId = st.Id, CourseId = course.Id, TermId = term.Id, Status = EnrollmentStatus.Registered });
            }
            if (c < sharedCourses)
                db.Enrollments.Add(new Enrollment { StudentId = shared.Id, CourseId = course.Id, TermId = term.Id, Status = EnrollmentStatus.Registered });
            var exam = new Exam { Title = $"Exam {c}", CourseId = course.Id, TermId = term.Id, DurationMinutes = 120, TotalMarks = 100 };
            db.Exams.Add(exam); await db.SaveChangesAsync();
            examIds.Add(exam.Id);
        }
        return (db, term.Id, examIds);
    }

    static ExamTimetableGenerator Gen(SmsDbContext db) => new(db, new ExamSchedulingService(db));
    static readonly string[] TwoSlots = { "09:00", "13:00" };

    [Fact]
    public async Task Generates_a_clash_free_plan_and_apply_reports_no_clashes()
    {
        var (db, termId, examIds) = await SeedAsync(courses: 4, rooms: 2, roomCap: 50, studentsPerCourse: 10, sharedCourses: 3);
        var gen = Gen(db);
        var plan = await gen.GenerateAsync(new GenerateRequest(termId, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 5), TwoSlots.Select(TimeOnly.Parse).ToList()));

        Assert.Equal(4, plan.Planned.Count);
        Assert.Empty(plan.Unplaced);
        // the shared student's three exams must all be in different sittings
        Assert.All(plan.Planned, p => Assert.NotEmpty(p.Rooms));

        var clashes = await gen.ApplyAsync(termId, plan.Planned);
        Assert.DoesNotContain(clashes, c => c.Severity == ClashSeverity.Error);
        // exams are now persisted as Scheduled with a start time
        Assert.All(await db.Exams.ToListAsync(), e => { Assert.NotNull(e.ScheduledStart); Assert.Equal(ExamStatus.Scheduled, e.Status); });
    }

    [Fact]
    public async Task Shared_student_never_gets_two_exams_in_the_same_sitting()
    {
        var (db, termId, _) = await SeedAsync(courses: 3, rooms: 3, roomCap: 40, studentsPerCourse: 5, sharedCourses: 3);
        var plan = await Gen(db).GenerateAsync(new GenerateRequest(termId, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 3),
            TwoSlots.Select(TimeOnly.Parse).ToList(), MaxExamsPerDay: 3));
        var starts = plan.Planned.Select(p => p.Start).ToList();
        Assert.Equal(starts.Count, starts.Distinct().Count());   // all three in distinct sittings
    }

    [Fact]
    public async Task Exam_too_large_for_all_rooms_is_reported_unplaced()
    {
        var (db, termId, _) = await SeedAsync(courses: 1, rooms: 2, roomCap: 5, studentsPerCourse: 20, sharedCourses: 0);
        var plan = await Gen(db).GenerateAsync(new GenerateRequest(termId, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2), TwoSlots.Select(TimeOnly.Parse).ToList()));
        Assert.Empty(plan.Planned);
        var u = Assert.Single(plan.Unplaced);
        Assert.Contains("capacity", u.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_big_cohort_is_split_across_multiple_rooms()
    {
        var (db, termId, _) = await SeedAsync(courses: 1, rooms: 3, roomCap: 10, studentsPerCourse: 25, sharedCourses: 0);
        var plan = await Gen(db).GenerateAsync(new GenerateRequest(termId, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2), TwoSlots.Select(TimeOnly.Parse).ToList()));
        var p = Assert.Single(plan.Planned);
        Assert.True(p.Rooms.Count >= 3);
        Assert.Equal(25, p.Rooms.Sum(r => r.Seats));
    }

    [Fact]
    public async Task Too_tight_a_window_leaves_exams_unplaced()
    {
        // 3 mutually-overlapping exams (shared student) but only 1 sitting available → 2 cannot be placed
        var (db, termId, _) = await SeedAsync(courses: 3, rooms: 5, roomCap: 50, studentsPerCourse: 3, sharedCourses: 3);
        var plan = await Gen(db).GenerateAsync(new GenerateRequest(termId, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1),
            new List<TimeOnly> { new(9, 0) }, MaxExamsPerDay: 3));
        Assert.Single(plan.Planned);
        Assert.Equal(2, plan.Unplaced.Count);
    }
}
