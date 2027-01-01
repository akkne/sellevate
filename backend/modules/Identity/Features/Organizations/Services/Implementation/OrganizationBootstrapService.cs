using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Identity.Features.Auth.Models;
using Sellevate.Identity.Features.Invites.Models;
using Sellevate.Identity.Features.Invites.Services.Abstract;
using Sellevate.Identity.Features.Membership.Models;
using Sellevate.Identity.Features.Organizations.Constants;
using Sellevate.Identity.Features.Organizations.Models;
using Sellevate.Identity.Features.PlatformAdmin.Constants;
using Sellevate.Identity.Features.PlatformAdmin.Services.Implementation;
using Sellevate.Identity.Infrastructure.Data;

namespace Sellevate.Identity.Features.Organizations.Services.Implementation;

/// <summary>
/// Provisions an administrator from a demo request. Validate the platform actor before touching
/// the local organization projection, then issue the invite in an isolated tenant scope.
/// </summary>
internal sealed class OrganizationBootstrapService(
    IdentityDbContext databaseContext,
    IServiceScopeFactory serviceScopeFactory,
    ILogger<OrganizationBootstrapService> logger) : IIdentityBootstrap
{
    public async Task EnsureAuthorizedAsync(Guid actorUserId, CancellationToken cancellationToken = default)
    {
        if (actorUserId == Guid.Empty || !await databaseContext.Users.AnyAsync(
                user => user.Id == actorUserId && user.Role == UserRole.SuperAdmin, cancellationToken))
        {
            throw new UnauthorizedAccessException(OrganizationBootstrapConstants.ActorNotAuthorizedMessage);
        }
    }

    public async Task<IdentityBootstrapInvite> BootstrapAdministratorAsync(
        Guid organizationId,
        string organizationName,
        string organizationSlug,
        string email,
        string? role,
        Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        await EnsureAuthorizedAsync(actorUserId, cancellationToken);

        if (organizationId == Guid.Empty)
        {
            throw new ArgumentException("An organization ID is required.", nameof(organizationId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(organizationName);
        ArgumentException.ThrowIfNullOrWhiteSpace(organizationSlug);
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        var normalizedEmail = email.Trim().ToLowerInvariant();
        if (!new EmailAddressAttribute().IsValid(normalizedEmail))
        {
            throw new ArgumentException("A valid administrator email is required.", nameof(email));
        }

        var requestedRole = PlatformAdminService.ResolveBootstrapRole(role);
        await EnsureOrganizationReplicaAsync(organizationId, organizationName, organizationSlug, cancellationToken);

        await using var organizationScope = serviceScopeFactory.CreateAsyncScope();
        var scopedTenantContext = organizationScope.ServiceProvider.GetRequiredService<TenantContext>();
        scopedTenantContext.SetOrganization(organizationId);
        var scopedDatabaseContext = organizationScope.ServiceProvider.GetRequiredService<IdentityDbContext>();

        var pendingInvite = await FindPendingAdministratorInviteAsync(
            scopedDatabaseContext, normalizedEmail, cancellationToken);

        if (pendingInvite is not null)
        {
            return ToResponse(pendingInvite);
        }

        var inviteService = organizationScope.ServiceProvider.GetRequiredService<IInviteService>();

        CreateInvitesResponseDto createInvitesResponse;
        try
        {
            createInvitesResponse = await inviteService.CreateAsync(
                new CreateInvitesRequestDto(normalizedEmail, Emails: null, Role: requestedRole.ToString()),
                actorUserId,
                cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "Checking for a committed administrator invitation after a bootstrap failure "
                + "OrganizationId={OrganizationId} ActorId={ActorId} ExceptionType={ExceptionType}",
                organizationId, actorUserId, exception.GetType().Name);

            var recoveredInvite = await FindPendingAdministratorInviteAsync(
                scopedDatabaseContext, normalizedEmail, cancellationToken);
            if (recoveredInvite is null)
            {
                throw;
            }

            return ToResponse(recoveredInvite);
        }

        if (createInvitesResponse.Created.Count == 0)
        {
            var rejectionReason = createInvitesResponse.Rejected.Count > 0
                ? createInvitesResponse.Rejected[0].Reason
                : "unknown";
            throw new ArgumentException($"The address could not be invited: {rejectionReason}.", nameof(email));
        }

        var createdInvite = createInvitesResponse.Created[0];

        logger.LogWarning(
            "Demo-request bootstrap invited {Role} InviteId={InviteId} OrganizationId={OrganizationIdentifier} "
            + "ActorUserId={ActorUserId}",
            requestedRole, createdInvite.Id, organizationId, actorUserId);

        return new IdentityBootstrapInvite(createdInvite.Id, createdInvite.Email, createdInvite.ExpiresAt);
    }

    /// <summary>
    /// Registry events already update this projection atomically. An older lead snapshot must never
    /// overwrite a concurrent rename while the invitation is being prepared.
    /// </summary>
    private async Task EnsureOrganizationReplicaAsync(
        Guid organizationId, string organizationName, string organizationSlug, CancellationToken cancellationToken)
    {
        var existingReplica = await databaseContext.OrganizationReplicas.AsNoTracking()
            .SingleOrDefaultAsync(row => row.OrganizationId == organizationId, cancellationToken);

        if (existingReplica is not null)
        {
            if (existingReplica.Status == OrganizationReplicaStatus.Suspended)
            {
                throw new UnauthorizedAccessException(PlatformAdminConstants.OrganizationSuspendedMessage);
            }

            return;
        }

        databaseContext.OrganizationReplicas.Add(new OrganizationReplica
        {
            OrganizationId = organizationId,
            Name = organizationName,
            Slug = organizationSlug,
            Status = OrganizationReplicaStatus.Active,
            UpdatedAt = DateTime.UtcNow,
        });

        await databaseContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Match retries by email so a new administrator can join an existing organization.
    /// The transaction applies SET LOCAL app.organization_id before reading protected invites.
    /// </summary>
    private static async Task<Invite?> FindPendingAdministratorInviteAsync(
        IdentityDbContext scopedDatabaseContext, string normalizedEmail, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;

        await using var transaction = await scopedDatabaseContext.Database.BeginTransactionAsync(cancellationToken);

        var pendingInvite = await scopedDatabaseContext.Invites
            .Where(
                invite => invite.Email == normalizedEmail
                    && (invite.Role == OrgRole.TenancyAdmin || invite.Role == OrgRole.TenancySuperAdmin)
                    && invite.AcceptedAt == null
                    && invite.RevokedAt == null
                    && invite.ExpiresAt > now)
            .OrderByDescending(invite => invite.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return pendingInvite;
    }

    private static IdentityBootstrapInvite ToResponse(Invite invite)
        => new(invite.Id, invite.Email, invite.ExpiresAt);
}
