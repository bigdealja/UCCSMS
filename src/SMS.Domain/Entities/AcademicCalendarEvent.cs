using SMS.Domain.Common;
using SMS.Domain.Enums;
namespace SMS.Domain.Entities;

/// <summary>A dated event on a term's academic calendar. Deadline-type events (AddDrop, Withdrawal,
/// exam window) are enforced by the registration workflow.</summary>
public class AcademicCalendarEvent : BaseEntity
{
    public int TermId { get; set; }
    public Term Term { get; set; } = default!;
    public string Name { get; set; } = default!;
    public CalendarEventType Type { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string? Notes { get; set; }
}
