using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Gamification.Features.Gamification.Models;

/// <summary>
/// A learner's first completion of a given activity. A failed exercise still counts towards
/// the streak, so the XP ledger alone cannot prove that an attempt has already been processed.
/// </summary>
internal sealed class CompletedActivity : ITenantScoped
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid UserId { get; set; }
    public required string Kind { get; set; }
    public required string SubjectId { get; set; }
    public DateTime CompletedAt { get; set; }
}
