namespace SMS.Infrastructure.Identity;

/// <summary>Institution identity conventions. UCC runs Google Workspace (Gmail) with role-based
/// domains, and student numbers of the form YYYYNNNN (4-digit start year + a running 4-digit series).
/// All configurable so the scheme can be changed without touching code.</summary>
public class IdentityOptions
{
    public string StudentEmailDomain { get; set; } = "stu.ucc.edu.jm";
    public string FacultyEmailDomain { get; set; } = "faculty.ucc.edu.jm";
    public string StaffEmailDomain { get; set; } = "ucc.edu.jm";

    /// <summary>Zero-padding width of the per-year running series in a student number (YYYY + NNNN).</summary>
    public int StudentNumberSequenceWidth { get; set; } = 4;
}
