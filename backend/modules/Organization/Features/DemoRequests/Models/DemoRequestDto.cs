namespace Sellevate.Organization.Features.DemoRequests.Models;

/// <summary>
/// The admin view joins a lead to its organization inside this module. The invite expiry
/// belongs to Identity and is only returned by the original provisioning request.
/// </summary>
public sealed record DemoRequestDto(
    Guid Id,
    string FullName,
    string WorkEmail,
    string Phone,
    string CompanyName,
    string? JobTitle,
    string SalesTeamSize,
    string? Comment,
    string Status,
    DateTime ConsentGivenAt,
    DateTime? MarketingConsentGivenAt,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    Guid? OrganizationId,
    string? OrganizationName,
    string? OrganizationSlug,
    string ProvisioningState,
    Guid? BootstrapInviteId,
    string? BootstrapAdminEmail,
    DateTime? ProvisionedAt);
