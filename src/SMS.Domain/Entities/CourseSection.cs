using SMS.Domain.Common;
namespace SMS.Domain.Entities;

/// <summary>A specific offering of a course in a term (a "section"): its own capacity, instructor
/// and open/closed state. Students register into a section, not the bare course.</summary>
public class CourseSection : BaseEntity
{
    public int CourseId { get; set; }
    public Course Course { get; set; } = default!;
    public int TermId { get; set; }
    public Term Term { get; set; } = default!;
    public string SectionCode { get; set; } = "01";
    public int Capacity { get; set; } = 30;
    public int? StaffFacultyId { get; set; }
    public StaffFaculty? StaffFaculty { get; set; }
    public bool IsOpen { get; set; } = true;
}
