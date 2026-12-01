using SMS.Domain.Common;
namespace SMS.Domain.Entities;

/// <summary>A parent/guardian who can be linked to one or more students (the parent portal subject).</summary>
public class Guardian : BaseEntity
{
    public string FirstName { get; set; } = default!;
    public string LastName { get; set; } = default!;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Relationship { get; set; }   // Mother, Father, Guardian, ...
    public ICollection<StudentGuardian> Students { get; set; } = new List<StudentGuardian>();
}
