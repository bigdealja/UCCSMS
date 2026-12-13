using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Calendar;
using SMS.Infrastructure.Persistence;
using SMS.Infrastructure.Registration;
using Xunit;

namespace SMS.Tests;

public class AcademicCalendarTests
{
    static SmsDbContext NewDb() => new(new DbContextOptionsBuilder<SmsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    static async Task<(Term term, Course c, Student s)> Seed(SmsDbContext db)
    {
        var camp = new Campus { Code = "M", Name = "Main" }; var sch = new School { Code = "S", Name = "Sci", Campus = camp };
        var prog = new Programme { Code = "P", Name = "BSc", School = sch, CreditsRequired = 120 };
        var term = new Term { Name = "Fall", Year = 2026, Type = TermType.Semester, IsActive = true };
        var c = new Course { Code = "CS101", Title = "Intro", Credits = 3, Programme = prog };
        var s = new Student { StudentNumber = "S1", FirstName = "A", LastName = "L", Email = "a@x.edu", Status = StudentStatus.Active, Programme = prog };
        db.AddRange(camp, sch, prog, term, c, s); await db.SaveChangesAsync();
        return (term, c, s);
    }

    [Fact]
    public async Task Window_reports_open_closed_from_deadlines()
    {
        using var db = NewDb(); var (term, _, _) = await Seed(db);
        var cal = new AcademicCalendarService(db);
        await cal.AddAsync(term.Id, "Add/drop", CalendarEventType.AddDropDeadline, Today.AddDays(-1), null, null);
        await cal.AddAsync(term.Id, "Withdrawal", CalendarEventType.WithdrawalDeadline, Today.AddDays(10), null, null);
        var w = await cal.WindowAsync(term.Id);
        Assert.False(w.RegistrationOpen);   // add/drop passed
        Assert.True(w.WithdrawalOpen);      // withdrawal still open
    }

    [Fact]
    public async Task Registration_blocked_after_add_drop_deadline()
    {
        using var db = NewDb(); var (term, c, s) = await Seed(db);
        var cal = new AcademicCalendarService(db);
        var reg = new RegistrationService(db, cal);
        var sec = await reg.AddSectionAsync(c.Id, term.Id, "01", 30, null);
        await cal.AddAsync(term.Id, "Add/drop", CalendarEventType.AddDropDeadline, Today.AddDays(-1), null, null);

        var r = await reg.RegisterAsync(s.Id, sec.Id);
        Assert.False(r.Success);
        Assert.Contains("add/drop window closed", r.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Drop_after_add_drop_but_within_withdrawal_window_becomes_a_withdrawal()
    {
        using var db = NewDb(); var (term, c, s) = await Seed(db);
        var cal = new AcademicCalendarService(db);
        var reg = new RegistrationService(db, cal);
        var sec = await reg.AddSectionAsync(c.Id, term.Id, "01", 30, null);
        Assert.True((await reg.RegisterAsync(s.Id, sec.Id)).Success);   // registered before any deadline

        await cal.AddAsync(term.Id, "Add/drop", CalendarEventType.AddDropDeadline, Today.AddDays(-5), null, null);
        await cal.AddAsync(term.Id, "Withdrawal", CalendarEventType.WithdrawalDeadline, Today.AddDays(5), null, null);
        var w = await reg.DropAsync(s.Id, sec.Id);
        Assert.True(w.Success);
        Assert.Equal(EnrollmentStatus.Withdrawn, w.Status);
    }

    [Fact]
    public async Task Drop_after_withdrawal_deadline_is_blocked()
    {
        using var db = NewDb(); var (term, c, s) = await Seed(db);
        var cal = new AcademicCalendarService(db);
        var reg = new RegistrationService(db, cal);
        var sec = await reg.AddSectionAsync(c.Id, term.Id, "01", 30, null);
        Assert.True((await reg.RegisterAsync(s.Id, sec.Id)).Success);

        await cal.AddAsync(term.Id, "Add/drop", CalendarEventType.AddDropDeadline, Today.AddDays(-10), null, null);
        await cal.AddAsync(term.Id, "Withdrawal", CalendarEventType.WithdrawalDeadline, Today.AddDays(-1), null, null);
        var blocked = await reg.DropAsync(s.Id, sec.Id);
        Assert.False(blocked.Success);
        Assert.Contains("withdrawal deadline passed", blocked.Message, StringComparison.OrdinalIgnoreCase);
    }
}
