using Microsoft.EntityFrameworkCore.Design;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Social.Infrastructure.Data;

/// <summary>Builds a model for the EF tools in the module schema, without an HTTP request.</summary>
internal sealed class SocialDbContextFactory : IDesignTimeDbContextFactory<SocialDbContext>
{
    public SocialDbContext CreateDbContext(string[] arguments)
    {
        var tenant = new TenantContext();
        tenant.EnterSystemMode();
        return new SocialDbContext(ModulePostgres.DesignTimeOptions<SocialDbContext>(), tenant);
    }
}
