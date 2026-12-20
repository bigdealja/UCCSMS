using SMS.Domain.Common;
using SMS.Domain.Enums;
namespace SMS.Domain.Entities;

/// <summary>A scheduled thesis defense / viva, its examining panel and recorded outcome.</summary>
public class ThesisDefense : BaseEntity
{
    public int ThesisProjectId { get; set; }
    public ThesisProject ThesisProject { get; set; } = default!;
    public DateTimeOffset ScheduledUtc { get; set; }
    public string? Venue { get; set; }
    public string? Panel { get; set; }   // examining panel, free text (names/titles)
    public DefenseOutcome Outcome { get; set; } = DefenseOutcome.Scheduled;
    public string? Notes { get; set; }
    public string? DecidedBy { get; set; }
    public DateTimeOffset? DecidedUtc { get; set; }
}
