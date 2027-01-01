namespace Sellevate.Organization.Features.DemoRequests.Models;

/// <summary>
/// Result of a successful <c>POST /admin/demo-requests/{id}/provision</c>. On a replay
/// <see cref="AlreadyProvisioned"/> is true and <see cref="InviteExpiresAt"/> is null.
/// The latter is owned by Identity and is never stored on the lead.
/// </summary>
public sealed record DemoRequestProvisioningResultDto(
    Guid DemoRequestId,
    string Status,
    string ProvisioningState,
    ProvisionedOrganizationDto Organization,
    Guid InviteId,
    string InviteEmail,
    DateTime? InviteExpiresAt,
    bool AlreadyProvisioned);
