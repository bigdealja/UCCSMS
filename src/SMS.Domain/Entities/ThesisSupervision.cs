using SMS.Domain.Common;
using SMS.Domain.Enums;
namespace SMS.Domain.Entities;

/// <summary>Assignment of a staff/faculty member to supervise a thesis (one primary, zero or more
/// co-supervisors).</summary>
public class ThesisSupervision : BaseEntity
{
    public int ThesisProjectId { get; set; }
    public ThesisProject ThesisProject { get; set; } = default!;
    public int SupervisorId { get; set; }
    public StaffFaculty Supervisor { get; set; } = default!;
    public SupervisionRole Role { get; set; } = SupervisionRole.Primary;
}
