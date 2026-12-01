using SMS.Domain.Common;
namespace SMS.Domain.Entities;

/// <summary>A recurring weekly class slot: a course meeting on a weekday at a time, in a room,
/// optionally taught by a staff member.</summary>
public class TimetableSlot : BaseEntity
{
    public int CourseId { get; set; }
    public Course Course { get; set; } = default!;
    public int? TermId { get; set; }
    public Term? Term { get; set; }
    public DayOfWeek Day { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public string? Room { get; set; }
    public int? StaffFacultyId { get; set; }
    public StaffFaculty? StaffFaculty { get; set; }
}
