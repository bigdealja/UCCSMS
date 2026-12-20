using SMS.Domain.Common;
using SMS.Domain.Enums;
namespace SMS.Domain.Entities;

/// <summary>A student's application to graduate in a term. Moves through clearance (academic,
/// financial, holds) to approval; on approval a certificate number is issued and the student is
/// conferred (Graduated), optionally assigned to a convocation.</summary>
public class GraduationApplication : BaseEntity
{
    public int StudentId { get; set; }
    public Student Student { get; set; } = default!;
    public int TermId { get; set; }
    public Term Term { get; set; } = default!;
    public DateTimeOffset AppliedUtc { get; set; } = DateTimeOffset.UtcNow;
    public GraduationStatus Status { get; set; } = GraduationStatus.Applied;

    public double? CgpaAtConferral { get; set; }
    public string? CertificateNumber { get; set; }
    public string? DecidedBy { get; set; }
    public DateTimeOffset? DecidedUtc { get; set; }
    public string? Notes { get; set; }

    public int? ConvocationId { get; set; }
    public Convocation? Convocation { get; set; }
}
