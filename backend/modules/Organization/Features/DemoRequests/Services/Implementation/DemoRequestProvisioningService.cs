using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Organization.Eventing;
using Sellevate.Organization.Features.DemoRequests.Exceptions;
using Sellevate.Organization.Features.DemoRequests.Models;
using Sellevate.Organization.Features.DemoRequests.Services.Abstract;
using Sellevate.Organization.Features.Organizations.Exceptions;
using Sellevate.Organization.Features.Organizations.Models;
using Sellevate.Organization.Features.Organizations.Services.Abstract;
using Sellevate.Organization.Features.Organizations.Services.Implementation;
using Sellevate.Organization.Infrastructure.Data;
using DemoRequestEntity = Sellevate.Organization.Features.DemoRequests.Models.DemoRequest;
using OrganizationEntity = Sellevate.Organization.Features.Organizations.Models.Organization;

namespace Sellevate.Organization.Features.DemoRequests.Services.Implementation;

/// <summary>
/// Commit the lead, registry entry and Identity projection together. The invitation is a
/// separate, retryable step because it sends email. A session lock serializes double-clicks
/// across replicas without holding a SQL transaction while the email provider responds.
/// </summary>
internal sealed class DemoRequestProvisioningService(
    OrganizationDbContext databaseContext,
    IIdentityBootstrap identity,
    IModuleEvents events,
    IOrganizationAccess access,
    IDemoRequestProvisioningLock provisioningLock,
    ILogger<DemoRequestProvisioningService> logger) : IDemoRequestProvisioningService
{
    public async Task<DemoRequestProvisioningResultDto?> ProvisionAsync(
        Guid demoRequestId,
        ProvisionDemoRequestRequestDto request,
        Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await access.RequireAsync(AuthorizationPolicies.RequireSuperAdministrator, actorUserId);

        try
        {
            return await provisioningLock.RunAsync(
                demoRequestId,
                () => ProvisionOnceAsync(demoRequestId, request, actorUserId, cancellationToken),
                cancellationToken);
        }
        catch (UnauthorizedAccessException)
        {
            throw new OrganizationAccessDeniedException();
        }
    }

    /// <summary>
    /// Recover an invite committed by a previous interrupted call. The email was fixed when the
    /// organization was created and cannot be changed by a retry.
    /// </summary>
    private async Task<DemoRequestProvisioningResultDto?> ProvisionOnceAsync(
        Guid id, ProvisionDemoRequestRequestDto request, Guid actorUserId, CancellationToken cancellationToken)
    {
        await identity.EnsureAuthorizedAsync(actorUserId, cancellationToken);

        var lead = await PrepareOrganizationAsync(id, request, cancellationToken);
        if (lead is null)
        {
            return null;
        }

        var organization = await databaseContext.Organizations.AsNoTracking()
            .Where(item => item.Id == lead.OrganizationId)
            .Select(item => new ProvisionedOrganizationDto(item.Id, item.Name, item.Slug))
            .SingleAsync(cancellationToken);
        if (lead.ProvisioningState == DemoRequestProvisioningState.AdminInvited)
        {
            return new DemoRequestProvisioningResultDto(
                lead.Id, lead.Status.ToString(), lead.ProvisioningState.ToString(), organization,
                lead.BootstrapInviteId!.Value, lead.BootstrapAdminEmail!, InviteExpiresAt: null, AlreadyProvisioned: true);
        }

        IdentityBootstrapInvite invite;
        try
        {
            invite = await identity.BootstrapAdministratorAsync(
                organization.Id, organization.Name, organization.Slug, lead.BootstrapAdminEmail!,
                request.Role, actorUserId, cancellationToken);
        }
        catch (Exception exception) when (exception is not (ArgumentException or UnauthorizedAccessException)
            && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "Invitation failed for demo request {DemoRequestId} in organization {OrganizationId} ({ExceptionType})",
                lead.Id, organization.Id, exception.GetType().Name);
            throw new DemoRequestInviteFailedException(organization.Id);
        }

        lead.BootstrapInviteId = invite.InviteId;
        lead.ProvisioningState = DemoRequestProvisioningState.AdminInvited;
        lead.ProvisionedAt = DateTime.UtcNow;
        lead.UpdatedAt = lead.ProvisionedAt.Value;
        await databaseContext.SaveChangesAsync(cancellationToken);

        return new DemoRequestProvisioningResultDto(
            lead.Id, lead.Status.ToString(), lead.ProvisioningState.ToString(), organization,
            invite.InviteId, invite.Email, invite.ExpiresAt, AlreadyProvisioned: false);
    }

    private async Task<DemoRequestEntity?> PrepareOrganizationAsync(
        Guid id, ProvisionDemoRequestRequestDto request, CancellationToken cancellationToken)
    {
        await using var transaction = await databaseContext.Database.BeginTransactionAsync(cancellationToken);
        var lead = await DemoRequestService.LoadForUpdateAsync(databaseContext, id, cancellationToken);
        if (lead is null || lead.OrganizationId is not null)
        {
            await transaction.CommitAsync(cancellationToken);
            return lead;
        }

        var name = string.IsNullOrWhiteSpace(request.OrganizationName) ? lead.CompanyName : request.OrganizationName.Trim();
        var email = string.IsNullOrWhiteSpace(request.AdminEmail) ? lead.WorkEmail : request.AdminEmail.Trim().ToLowerInvariant();
        if (email.Length > 320 || !new EmailAddressAttribute().IsValid(email))
        {
            throw new ArgumentException("Укажите корректный адрес администратора.");
        }

        var slug = await OrganizationService.ResolveAvailableSlugAsync(
            databaseContext, request.Slug, name, excludingOrganizationId: null, cancellationToken);
        var now = DateTime.UtcNow;
        var organization = new OrganizationEntity
        {
            Id = Guid.NewGuid(),
            Name = name,
            Slug = slug,
            Status = OrganizationStatus.Active,
            CreatedAt = now,
            UpdatedAt = now,
        };
        databaseContext.Organizations.Add(organization);
        lead.OrganizationId = organization.Id;
        lead.ProvisioningState = DemoRequestProvisioningState.OrganizationCreated;
        lead.Status = DemoRequestStatus.Approved;
        lead.BootstrapAdminEmail = email;
        lead.UpdatedAt = now;

        events.Raise(Topics.OrganizationCreated, new OrganizationCreatedEvent(organization.Id, name, slug));
        await OrganizationService.SaveRegistryAsync(databaseContext, slug, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return lead;
    }
}
