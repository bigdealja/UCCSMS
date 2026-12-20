using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;
using SMS.Infrastructure.Thesis;
using Xunit;

namespace SMS.Tests;

public class ThesisTests
{
    static SmsDbContext NewDb()
    {
        var opts = new DbContextOptionsBuilder<SmsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        return new SmsDbContext(opts);
    }

    static async Task<(SmsDbContext db, int studentId, int t1, int t2)> SeedAsync()
    {
        var db = NewDb();
        var prog = new Programme { Id = 1, Code = "P", Name = "MSc CS" };
        var s = new Student { StudentNumber = "G001", FirstName = "Ada", LastName = "Lovelace", Programme = prog, Status = StudentStatus.Active };
        var t1 = new StaffFaculty { StaffNumber = "T1", FirstName = "Don", LastName = "Knuth", Department = "CS" };
        var t2 = new StaffFaculty { StaffNumber = "T2", FirstName = "Barbara", LastName = "Liskov", Department = "CS" };
        db.Students.Add(s); db.StaffFaculty.AddRange(t1, t2);
        await db.SaveChangesAsync();
        return (db, s.Id, t1.Id, t2.Id);
    }

    static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task Create_adds_primary_supervisor_and_blocks_a_second_active_thesis()
    {
        var (db, sid, t1, _) = await SeedAsync();
        var svc = new ThesisService(db);
        var p = await svc.CreateAsync(sid, "A thesis", ThesisLevel.Masters, "Area", Today, Today.AddDays(365), t1);
        Assert.Equal(ThesisStatus.Proposed, p.Status);
        Assert.Equal(1, await db.ThesisSupervisions.CountAsync(x => x.Role == SupervisionRole.Primary));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.CreateAsync(sid, "Another", ThesisLevel.Masters, null, Today, null, t1));
    }

    [Fact]
    public async Task Cannot_add_a_second_primary_but_can_add_a_co_supervisor()
    {
        var (db, sid, t1, t2) = await SeedAsync();
        var svc = new ThesisService(db);
        var p = await svc.CreateAsync(sid, "T", ThesisLevel.Doctoral, null, Today, null, t1);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.AddSupervisorAsync(p.Id, t2, SupervisionRole.Primary));
        var co = await svc.AddSupervisorAsync(p.Id, t2, SupervisionRole.CoSupervisor);
        Assert.Equal(SupervisionRole.CoSupervisor, co.Role);

        // primary cannot be removed; co can
        var primary = await db.ThesisSupervisions.FirstAsync(x => x.Role == SupervisionRole.Primary);
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.RemoveSupervisorAsync(primary.Id));
        await svc.RemoveSupervisorAsync(co.Id);
        Assert.Equal(1, await db.ThesisSupervisions.CountAsync());
    }

    [Fact]
    public async Task Overdue_milestone_is_flagged_until_completed()
    {
        var (db, sid, t1, _) = await SeedAsync();
        var svc = new ThesisService(db);
        var p = await svc.CreateAsync(sid, "T", ThesisLevel.Masters, null, Today.AddDays(-100), null, t1);
        var m = await svc.AddMilestoneAsync(p.Id, "Draft", Today.AddDays(-5));

        var detail = await svc.GetAsync(p.Id);
        Assert.True(detail!.Milestones.Single().Overdue);

        await svc.CompleteMilestoneAsync(m.Id, Today, "done");
        detail = await svc.GetAsync(p.Id);
        Assert.False(detail!.Milestones.Single().Overdue);
        Assert.Equal("Completed", detail.Milestones.Single().Status);
    }

    [Fact]
    public async Task Scheduling_a_defense_moves_thesis_under_examination_and_outcome_drives_status()
    {
        var (db, sid, t1, _) = await SeedAsync();
        var svc = new ThesisService(db);
        var p = await svc.CreateAsync(sid, "T", ThesisLevel.Masters, null, Today, null, t1);
        await svc.SetStatusAsync(p.Id, ThesisStatus.InProgress);

        var d = await svc.ScheduleDefenseAsync(p.Id, DateTimeOffset.UtcNow.AddDays(30), "Room A", "Panel");
        Assert.Equal(ThesisStatus.UnderExamination, (await db.ThesisProjects.FindAsync(p.Id))!.Status);

        await svc.RecordOutcomeAsync(d.Id, DefenseOutcome.PassedWithMinorRevisions, "dean", "tidy chapter 3");
        Assert.Equal(ThesisStatus.RevisionsRequired, (await db.ThesisProjects.FindAsync(p.Id))!.Status);

        await svc.RecordOutcomeAsync(d.Id, DefenseOutcome.Passed, "dean", null);
        Assert.Equal(ThesisStatus.Passed, (await db.ThesisProjects.FindAsync(p.Id))!.Status);
    }

    [Fact]
    public async Task Supervisor_load_counts_active_theses_per_staff()
    {
        var (db, sid, t1, t2) = await SeedAsync();
        var svc = new ThesisService(db);
        var p = await svc.CreateAsync(sid, "T", ThesisLevel.Masters, null, Today, null, t1);
        await svc.AddSupervisorAsync(p.Id, t2, SupervisionRole.CoSupervisor);

        var load = await svc.SupervisorLoadAsync();
        Assert.Equal(2, load.Count);
        var primary = load.Single(l => l.SupervisorId == t1);
        Assert.Equal(1, primary.ActiveTheses);
        Assert.Equal(1, primary.AsPrimary);
        Assert.Equal(0, load.Single(l => l.SupervisorId == t2).AsPrimary);

        // once passed, it no longer counts as active load
        await svc.SetStatusAsync(p.Id, ThesisStatus.Passed);
        Assert.Empty(await svc.SupervisorLoadAsync());
    }
}
