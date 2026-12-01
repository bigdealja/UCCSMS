using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;
using SMS.Infrastructure.SchoolOps;
using Xunit;

namespace SMS.Tests;

public class SchoolOpsTests
{
    static SmsDbContext NewDb() => new(new DbContextOptionsBuilder<SmsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    static async Task<(int studentId, int courseId, int termId)> Seed(SmsDbContext db)
    {
        var camp = new Campus { Code = "M", Name = "Main" }; var sch = new School { Code = "S", Name = "Sci", Campus = camp };
        var prog = new Programme { Code = "P", Name = "Prog", School = sch, CreditsRequired = 120 };
        var term = new Term { Name = "Fall", Year = 2026, Type = TermType.Semester };
        var course = new Course { Code = "CS101", Title = "Intro", Credits = 3, Programme = prog };
        var s = new Student { StudentNumber = "S1", FirstName = "Ada", LastName = "L", Email = "a@x.edu", Status = StudentStatus.Active, Programme = prog };
        db.AddRange(camp, sch, prog, term, course, s); await db.SaveChangesAsync();
        return (s.Id, course.Id, term.Id);
    }

    [Fact]
    public async Task Attendance_marks_are_upserted_and_rate_excludes_excused()
    {
        using var db = NewDb(); var (sid, cid, tid) = await Seed(db);
        var svc = new AttendanceService(db);
        await svc.MarkAsync(cid, new DateOnly(2026,9,1), tid, new[] { new AttendanceMark(sid, AttendanceStatus.Present) });
        await svc.MarkAsync(cid, new DateOnly(2026,9,2), tid, new[] { new AttendanceMark(sid, AttendanceStatus.Absent) });
        await svc.MarkAsync(cid, new DateOnly(2026,9,3), tid, new[] { new AttendanceMark(sid, AttendanceStatus.Excused) });
        // re-mark day 2 -> Late (upsert, not a new row)
        await svc.MarkAsync(cid, new DateOnly(2026,9,2), tid, new[] { new AttendanceMark(sid, AttendanceStatus.Late) });

        var sum = await svc.StudentSummaryAsync(sid);
        Assert.Equal(3, sum.Total);                 // 3 distinct dates, day 2 updated not duplicated
        Assert.Equal(1, sum.Excused);
        // attended = Present(1)+Late(1) = 2; denominator excludes the 1 excused -> 2/2 = 100%
        Assert.Equal(100.0, sum.AttendanceRate);
    }

    [Fact]
    public async Task Timetable_rejects_end_before_start_and_lists_sorted()
    {
        using var db = NewDb(); var (_, cid, tid) = await Seed(db);
        var svc = new TimetableService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.AddAsync(new TimetableSlot { CourseId = cid, TermId = tid, Day = DayOfWeek.Monday, StartTime = new TimeOnly(10,0), EndTime = new TimeOnly(9,0) }));
        await svc.AddAsync(new TimetableSlot { CourseId = cid, TermId = tid, Day = DayOfWeek.Wednesday, StartTime = new TimeOnly(9,0), EndTime = new TimeOnly(10,0) });
        await svc.AddAsync(new TimetableSlot { CourseId = cid, TermId = tid, Day = DayOfWeek.Monday, StartTime = new TimeOnly(9,0), EndTime = new TimeOnly(10,0) });
        var list = await svc.ListAsync(tid);
        Assert.Equal(2, list.Count);
        Assert.Equal(DayOfWeek.Monday, list[0].Day);   // sorted by day
    }

    [Fact]
    public async Task Notices_filter_by_audience_and_exclude_expired_pinned_first()
    {
        using var db = NewDb(); await Seed(db);
        var svc = new NoticeService(db);
        await svc.CreateAsync(new Notice { Title = "All", Body = "b", Audience = NoticeAudience.All });
        await svc.CreateAsync(new Notice { Title = "Staff only", Body = "b", Audience = NoticeAudience.Staff });
        await svc.CreateAsync(new Notice { Title = "Pinned students", Body = "b", Audience = NoticeAudience.Students, Pinned = true });
        await svc.CreateAsync(new Notice { Title = "Expired", Body = "b", Audience = NoticeAudience.Students, ExpiresUtc = DateTimeOffset.UtcNow.AddDays(-1) });

        var forStudents = await svc.ActiveAsync(NoticeAudience.Students);
        Assert.Equal(2, forStudents.Count);                     // All + Pinned students; Staff & Expired excluded
        Assert.Equal("Pinned students", forStudents[0].Title);  // pinned first
        Assert.DoesNotContain(forStudents, n => n.Title == "Staff only" || n.Title == "Expired");
    }

    [Fact]
    public async Task Guardian_link_powers_parent_portal_view()
    {
        using var db = NewDb(); var (sid, cid, tid) = await Seed(db);
        db.FinancialTransactions.Add(new FinancialTransaction { StudentId = sid, Type = TransactionType.Charge, Amount = 1000m });
        db.AttendanceRecords.AddRange(
            new AttendanceRecord { StudentId = sid, CourseId = cid, Date = new DateOnly(2026,9,1), Status = AttendanceStatus.Present },
            new AttendanceRecord { StudentId = sid, CourseId = cid, Date = new DateOnly(2026,9,2), Status = AttendanceStatus.Absent });
        await db.SaveChangesAsync();

        var svc = new GuardianService(db);
        var g = await svc.CreateAsync(new Guardian { FirstName = "P", LastName = "Arent", Relationship = "Mother" });
        await svc.LinkAsync(sid, g.Id, true);
        await svc.LinkAsync(sid, g.Id, true);   // idempotent link

        var view = await svc.ParentViewAsync(g.Id);
        var child = Assert.Single(view.Children);
        Assert.Equal(1000m, child.Balance);
        Assert.Equal(50.0, child.AttendanceRate);   // 1 present of 2
    }
}
