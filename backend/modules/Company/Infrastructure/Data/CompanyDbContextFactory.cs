using Microsoft.EntityFrameworkCore.Design;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Company.Infrastructure.Data;

/// <summary>Builds a model for the EF tools in the module schema, without an HTTP request.</summary>
public sealed class CompanyDbContextFactory : IDesignTimeDbContextFactory<CompanyDbContext>
{
    public CompanyDbContext CreateDbContext(string[] arguments)
    {
        var tenant = new TenantContext();
        tenant.EnterSystemMode();
        return new CompanyDbContext(ModulePostgres.DesignTimeOptions<CompanyDbContext>(), tenant);
    }
}
