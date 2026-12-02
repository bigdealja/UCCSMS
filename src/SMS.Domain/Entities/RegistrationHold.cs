using SMS.Domain.Common;
using SMS.Domain.Enums;
namespace SMS.Domain.Entities;

/// <summary>A block on a student that prevents registration until released (financial, academic,
/// outstanding documents, conduct, ...).</summary>
public class RegistrationHold : BaseEntity
{
    public int StudentId { get; set; }
    public Student Student { get; set; } = default!;
    public HoldType Type { get; set; }
    public string Reason { get; set; } = default!;
    public bool Active { get; set; } = true;
    public string? PlacedBy { get; set; }
    public DateTimeOffset PlacedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ReleasedUtc { get; set; }
    public string? ReleasedBy { get; set; }
}
