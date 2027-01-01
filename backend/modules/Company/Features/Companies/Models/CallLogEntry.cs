using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Company.Features.Companies.Models;

public sealed class CallLogEntry : ITenantScoped
{
    public Guid Id { get; set; }

    /// <summary>
    /// Stamped from the tenant scope. PostgreSQL enforces the organization boundary and CRM
    /// queries also check <see cref="UserId"/> to isolate colleagues within the same tenant.
    /// </summary>
    public Guid OrganizationId { get; set; }

    public Guid CompanyId { get; set; }
    public Guid UserId { get; set; }
    public Guid? ContactId { get; set; }
    public string ContactName { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Outcome { get; set; } = string.Empty;
    public DateTime OccurredAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Company? Company { get; set; }
    public CompanyContact? Contact { get; set; }
}
