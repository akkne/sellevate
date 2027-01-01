using Microsoft.EntityFrameworkCore.Design;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Gamification.Infrastructure.Data;

/// <summary>Builds a model for the EF tools in the module schema, without an HTTP request.</summary>
internal sealed class GamificationDbContextFactory : IDesignTimeDbContextFactory<GamificationDbContext>
{
    public GamificationDbContext CreateDbContext(string[] arguments)
    {
        var tenant = new TenantContext();
        tenant.EnterSystemMode();
        return new GamificationDbContext(ModulePostgres.DesignTimeOptions<GamificationDbContext>(), tenant);
    }
}
