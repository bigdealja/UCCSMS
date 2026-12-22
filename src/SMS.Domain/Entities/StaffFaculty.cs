using SMS.Domain.Common;
namespace SMS.Domain.Entities;

/// <summary>Staff/faculty member (legacy: StaffFacFirstName/LastName in ReportLogins).</summary>
public class StaffFaculty : BaseEntity
{
    public string StaffNumber { get; set; } = default!;
    public string FirstName { get; set; } = default!;
    public string LastName { get; set; } = default!;
    public string? Email { get; set; }
    public string? Department { get; set; }
    public string? Title { get; set; }   // e.g. Lecturer, Professor, Teacher
    public bool IsActive { get; set; } = true;
    /// <summary>Teaching faculty (true) vs administrative/support staff (false) — selects the e-mail domain
    /// (@faculty.ucc.edu.jm vs @ucc.edu.jm).</summary>
    public bool IsFaculty { get; set; }
}
