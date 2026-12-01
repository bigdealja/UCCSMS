using SMS.Domain.Common;
namespace SMS.Domain.Entities;

/// <summary>Links a student to a guardian (many-to-many); IsPrimary marks the main contact.</summary>
public class StudentGuardian : BaseEntity
{
    public int StudentId { get; set; }
    public Student Student { get; set; } = default!;
    public int GuardianId { get; set; }
    public Guardian Guardian { get; set; } = default!;
    public bool IsPrimary { get; set; }
}
