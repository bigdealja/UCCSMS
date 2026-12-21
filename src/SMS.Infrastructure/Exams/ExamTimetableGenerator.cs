using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.Exams;

public record GenerateRequest(
    int TermId,
    DateOnly StartDate,
    DateOnly EndDate,
    IReadOnlyList<TimeOnly> SlotTimes,
    int MaxExamsPerDay = 2,
    int DefaultDurationMinutes = 120,
    bool IncludeSaturday = false,   // NCU observes the Sabbath; Saturdays are excluded by default
    bool IncludeSunday = true,
    bool RescheduleAll = true);     // false = only place exams that have no date yet

public record RoomPlacement(int RoomId, string RoomCode, int Seats);
public record PlannedExam(int ExamId, string Title, string Course, DateTimeOffset Start, int DurationMinutes,
    int Candidates, IReadOnlyList<RoomPlacement> Rooms);
public record UnplacedExam(int ExamId, string Title, string Course, int Candidates, string Reason);
public record TimetablePlan(IReadOnlyList<PlannedExam> Planned, IReadOnlyList<UnplacedExam> Unplaced, int SlotsConsidered);

/// <summary>Automatic exam-timetable generation. Given a term, a date window and the daily sitting
/// times, it places the most-constrained exams first into the earliest sitting that is free of student
/// clashes (and within the per-day limit) and has enough room capacity — so the result is clash-free by
/// construction. It only proposes; staff review and then apply it. Rebuilds rosters from registered
/// enrolments, so selecting modules + registering students is all the input it needs.</summary>
public class ExamTimetableGenerator
{
    private readonly SmsDbContext _db;
    private readonly ExamSchedulingService _scheduling;
    public ExamTimetableGenerator(SmsDbContext db, ExamSchedulingService scheduling) { _db = db; _scheduling = scheduling; }

    public async Task<TimetablePlan> GenerateAsync(GenerateRequest req, CancellationToken ct = default)
    {
        if (req.StartDate > req.EndDate) throw new InvalidOperationException("Start date must be on or before the end date.");
        if (req.SlotTimes.Count == 0) throw new InvalidOperationException("Provide at least one daily sitting time.");

        var exams = await _db.Exams.AsNoTracking().Include(e => e.Course)
            .Where(e => e.TermId == req.TermId)
            .Where(e => req.RescheduleAll || e.ScheduledStart == null)
            .ToListAsync(ct);

        // Candidate rosters: registered students per exam's course+term.
        var roster = new Dictionary<int, HashSet<int>>();
        foreach (var e in exams)
            roster[e.Id] = (await _db.Enrollments.AsNoTracking()
                .Where(en => en.CourseId == e.CourseId && en.TermId == req.TermId && en.Status == EnrollmentStatus.Registered)
                .Select(en => en.StudentId).ToListAsync(ct)).ToHashSet();

        var rooms = await _db.Rooms.AsNoTracking().Where(r => r.IsActive).OrderByDescending(r => r.Capacity).ToListAsync(ct);
        int totalCapacity = rooms.Sum(r => r.Capacity);

        // Discrete sittings in the window (each date × slot time), earliest first.
        var slots = new List<DateTimeOffset>();
        for (var day = req.StartDate; day <= req.EndDate; day = day.AddDays(1))
        {
            if (day.DayOfWeek == DayOfWeek.Saturday && !req.IncludeSaturday) continue;
            if (day.DayOfWeek == DayOfWeek.Sunday && !req.IncludeSunday) continue;
            foreach (var t in req.SlotTimes.OrderBy(x => x))
                slots.Add(new DateTimeOffset(day.ToDateTime(t), TimeSpan.Zero));
        }

        // Place the most-constrained (largest cohort) exams first.
        var toPlace = exams.Where(e => roster[e.Id].Count > 0).OrderByDescending(e => roster[e.Id].Count).ToList();

        var studentBusy = new Dictionary<int, HashSet<DateTimeOffset>>();          // student -> sittings taken
        var studentPerDay = new Dictionary<(int, DateOnly), int>();                 // (student,day) -> count
        var roomsUsed = new Dictionary<DateTimeOffset, HashSet<int>>();             // sitting -> rooms in use
        var planned = new List<PlannedExam>();
        var unplaced = new List<UnplacedExam>();

        foreach (var e in toPlace)
        {
            var students = roster[e.Id];
            int need = students.Count;
            int duration = e.DurationMinutes > 0 ? e.DurationMinutes : req.DefaultDurationMinutes;
            bool placed = false;

            foreach (var slot in slots)
            {
                var day = DateOnly.FromDateTime(slot.Date);
                // student feasibility: nobody already sitting this slot, nobody over the daily cap
                bool studentOk = true;
                foreach (var s in students)
                {
                    if (studentBusy.TryGetValue(s, out var busy) && busy.Contains(slot)) { studentOk = false; break; }
                    if (studentPerDay.TryGetValue((s, day), out var c) && c >= req.MaxExamsPerDay) { studentOk = false; break; }
                }
                if (!studentOk) continue;

                // room feasibility: cover the cohort with rooms still free this slot (largest first)
                var used = roomsUsed.TryGetValue(slot, out var u) ? u : new HashSet<int>();
                var pick = new List<RoomPlacement>();
                int remaining = need;
                foreach (var r in rooms)
                {
                    if (used.Contains(r.Id)) continue;
                    int seats = Math.Min(remaining, r.Capacity);
                    pick.Add(new RoomPlacement(r.Id, r.Code, seats));
                    remaining -= seats;
                    if (remaining <= 0) break;
                }
                if (remaining > 0) continue;   // not enough free room capacity this slot

                // commit
                foreach (var s in students)
                {
                    if (!studentBusy.TryGetValue(s, out var busySet)) studentBusy[s] = busySet = new HashSet<DateTimeOffset>();
                    busySet.Add(slot);
                    studentPerDay[(s, day)] = studentPerDay.TryGetValue((s, day), out var c) ? c + 1 : 1;
                }
                var slotRooms = roomsUsed[slot] = used;
                foreach (var p in pick) slotRooms.Add(p.RoomId);
                planned.Add(new PlannedExam(e.Id, e.Title, e.Course.Code, slot, duration, need, pick));
                placed = true;
                break;
            }

            if (!placed)
                unplaced.Add(new UnplacedExam(e.Id, e.Title, e.Course.Code, need,
                    need > totalCapacity
                        ? $"Needs {need} seats but total room capacity is {totalCapacity}."
                        : "No clash-free sitting available in the window; widen the dates or add sitting times."));
        }

        return new TimetablePlan(planned.OrderBy(p => p.Start).ToList(), unplaced, slots.Count);
    }

    /// <summary>Persist a reviewed plan: set each exam's start/duration/status and (re)write its room
    /// allocations, then return any residual clashes as a confirmation (should be empty).</summary>
    public async Task<IReadOnlyList<Clash>> ApplyAsync(int termId, IReadOnlyList<PlannedExam> plan, CancellationToken ct = default)
    {
        var ids = plan.Select(p => p.ExamId).ToHashSet();
        var exams = await _db.Exams.Where(e => ids.Contains(e.Id)).ToListAsync(ct);
        var existing = await _db.ExamRoomAllocations.Where(a => ids.Contains(a.ExamId)).ToListAsync(ct);
        _db.ExamRoomAllocations.RemoveRange(existing);

        foreach (var p in plan)
        {
            var e = exams.FirstOrDefault(x => x.Id == p.ExamId);
            if (e is null) continue;
            e.ScheduledStart = p.Start;
            if (p.DurationMinutes > 0) e.DurationMinutes = p.DurationMinutes;
            e.Status = ExamStatus.Scheduled;
            e.Room = string.Join(", ", p.Rooms.Select(r => r.RoomCode));
            foreach (var r in p.Rooms)
                _db.ExamRoomAllocations.Add(new ExamRoomAllocation { ExamId = e.Id, RoomId = r.RoomId, SeatsAllocated = r.Seats });
        }
        await _db.SaveChangesAsync(ct);
        return await _scheduling.DetectClashesAsync(termId, ct);
    }
}
