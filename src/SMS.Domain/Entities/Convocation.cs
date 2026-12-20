using SMS.Domain.Common;
namespace SMS.Domain.Entities;

/// <summary>A graduation / convocation ceremony that approved graduands are assigned to.</summary>
public class Convocation : BaseEntity
{
    public string Name { get; set; } = default!;
    public DateOnly Date { get; set; }
    public string? Venue { get; set; }
    public ICollection<GraduationApplication> Graduands { get; set; } = new List<GraduationApplication>();
}
