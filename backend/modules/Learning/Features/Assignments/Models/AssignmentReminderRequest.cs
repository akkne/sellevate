using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Learning.Features.Assignments.Models;

/// <summary>One administrator's request. The original audience and timestamp survive a retry.</summary>
public sealed class AssignmentReminderRequest : ITenantScoped
{
    public Guid OrganizationId { get; set; }
    public Guid RequestId { get; set; }
    public Guid AssignmentId { get; set; }
    public Guid RequestedBy { get; set; }
    public string Scope { get; set; } = string.Empty;
    public Guid[] RecipientIds { get; set; } = [];
    public DateTime RequestedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
}
