using System.Text;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Organization.Eventing;
using Sellevate.Organization.Features.Organizations.Exceptions;
using Sellevate.Organization.Features.Organizations.Models;
using Sellevate.Organization.Features.Organizations.Services.Abstract;
using Sellevate.Organization.Infrastructure.Data;
using OrganizationEntity = Sellevate.Organization.Features.Organizations.Models.Organization;

namespace Sellevate.Organization.Features.Organizations.Services.Implementation;

/// <summary>
/// Platform registry. The registry row and Identity's projection share a single transaction.
/// Profile edits use a separate tenant-scoped service.
/// </summary>
internal sealed class OrganizationService(
    OrganizationDbContext databaseContext, IModuleEvents events, IOrganizationAccess access)
    : IOrganizationService
{
    public async Task<OrganizationDetailDto> CreateOrganizationAsync(
        CreateOrganizationRequestDto request, CancellationToken cancellationToken = default)
    {
        await access.RequireAsync(AuthorizationPolicies.RequireSuperAdministrator);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Name);

        var slug = await ResolveAvailableSlugAsync(
            databaseContext, request.Slug, request.Name, excludingOrganizationId: null, cancellationToken);

        var now = DateTime.UtcNow;
        var organization = new OrganizationEntity
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            Slug = slug,
            Status = OrganizationStatus.Active,
            CreatedAt = now,
            UpdatedAt = now,
        };

        databaseContext.Organizations.Add(organization);
        events.Raise(Topics.OrganizationCreated,
            new OrganizationCreatedEvent(organization.Id, organization.Name, organization.Slug));
        await SaveRegistryAsync(databaseContext, slug, cancellationToken);

        return ToDetailDto(organization);
    }

    public async Task<IReadOnlyList<OrganizationSummaryDto>> ListOrganizationsAsync(CancellationToken cancellationToken = default)
    {
        await access.RequireAsync(AuthorizationPolicies.RequirePlatformAdministrator);
        var organizations = await databaseContext.Organizations
            .AsNoTracking()
            .OrderByDescending(organization => organization.CreatedAt)
            .ToListAsync(cancellationToken);

        return organizations.Select(ToSummaryDto).ToList();
    }

    public async Task<OrganizationDetailDto?> GetOrganizationAsync(
        Guid organizationId, CancellationToken cancellationToken = default)
    {
        await access.RequireAsync(AuthorizationPolicies.RequirePlatformAdministrator);
        var organization = await databaseContext.Organizations.AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == organizationId, cancellationToken);
        return organization is null ? null : ToDetailDto(organization);
    }

    public Task<OrganizationDetailDto?> UpdateOrganizationAsync(
        Guid organizationId, UpdateOrganizationRequestDto request, CancellationToken cancellationToken = default)
        => ChangeOrganizationAsync(organizationId, request, status: null, cancellationToken);

    public Task<OrganizationDetailDto?> SuspendOrganizationAsync(
        Guid organizationId, CancellationToken cancellationToken = default)
        => ChangeOrganizationAsync(organizationId, null, OrganizationStatus.Suspended, cancellationToken);

    public Task<OrganizationDetailDto?> ReactivateOrganizationAsync(
        Guid organizationId, CancellationToken cancellationToken = default)
        => ChangeOrganizationAsync(organizationId, null, OrganizationStatus.Active, cancellationToken);

    /// <summary>
    /// A rename racing a suspension must project the status that actually won the row lock.
    /// </summary>
    private async Task<OrganizationDetailDto?> ChangeOrganizationAsync(
        Guid organizationId, UpdateOrganizationRequestDto? request, OrganizationStatus? status, CancellationToken cancellationToken)
    {
        await access.RequireAsync(AuthorizationPolicies.RequirePlatformAdministrator);
        await using var transaction = await databaseContext.Database.BeginTransactionAsync(cancellationToken);

        var organization = databaseContext.Database.IsRelational()
            ? await databaseContext.Organizations
                .FromSqlInterpolated($"""SELECT * FROM "organization"."Organizations" WHERE "Id" = {organizationId} FOR UPDATE""")
                .SingleOrDefaultAsync(cancellationToken)
            : await databaseContext.Organizations.FindAsync([organizationId], cancellationToken);
        if (organization is null)
        {
            return null;
        }

        if (request is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(request.Name);
            organization.Slug = await ResolveAvailableSlugAsync(
                databaseContext, request.Slug, request.Name, excludingOrganizationId: organizationId, cancellationToken);
            organization.Name = request.Name.Trim();
        }

        organization.Status = status ?? organization.Status;
        organization.UpdatedAt = DateTime.UtcNow;
        if (status == OrganizationStatus.Suspended)
        {
            events.Raise(Topics.OrganizationSuspended, new OrganizationSuspendedEvent(organization.Id, organization.Name));
        }
        else
        {
            events.Raise(Topics.OrganizationUpdated, new OrganizationUpdatedEvent(
                organization.Id, organization.Name, organization.Slug, organization.Status.ToString()));
        }

        await SaveRegistryAsync(databaseContext, organization.Slug, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ToDetailDto(organization);
    }

    internal static async Task SaveRegistryAsync(OrganizationDbContext database, string slug, CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, SchemaName: "organization", ConstraintName: "IX_Organizations_Slug" })
        {
            throw new OrganizationSlugConflictException(slug);
        }
    }

    internal static async Task<string> ResolveAvailableSlugAsync(
        OrganizationDbContext databaseContext,
        string? requestedSlug,
        string fallbackSource,
        Guid? excludingOrganizationId,
        CancellationToken cancellationToken)
    {
        var slug = NormalizeSlug(string.IsNullOrWhiteSpace(requestedSlug) ? fallbackSource : requestedSlug);

        var slugIsTaken = await databaseContext.Organizations
            .AsNoTracking()
            .AnyAsync(
                candidate => candidate.Slug == slug
                    && (excludingOrganizationId == null || candidate.Id != excludingOrganizationId),
                cancellationToken);

        if (slugIsTaken)
        {
            throw new OrganizationSlugConflictException(slug);
        }

        return slug;
    }

    private static string NormalizeSlug(string value)
    {
        var lowered = value.Trim().ToLowerInvariant();
        var slugBuilder = new StringBuilder(lowered.Length);
        var previousWasDash = false;

        foreach (var character in lowered)
        {
            if (char.IsLetterOrDigit(character))
            {
                slugBuilder.Append(character);
                previousWasDash = false;
            }
            else if (!previousWasDash && slugBuilder.Length > 0)
            {
                slugBuilder.Append('-');
                previousWasDash = true;
            }
        }

        var slug = slugBuilder.ToString().TrimEnd('-');
        return string.IsNullOrEmpty(slug) ? Guid.NewGuid().ToString("N") : slug;
    }

    private static OrganizationSummaryDto ToSummaryDto(OrganizationEntity organization) => new(
        organization.Id,
        organization.Name,
        organization.Slug,
        organization.Status.ToString(),
        organization.CreatedAt);

    private static OrganizationDetailDto ToDetailDto(OrganizationEntity organization) => new(
        organization.Id,
        organization.Name,
        organization.Slug,
        organization.Status.ToString(),
        organization.CreatedAt,
        organization.UpdatedAt);
}
