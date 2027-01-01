using Microsoft.EntityFrameworkCore.Design;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Ai.Infrastructure.Data;

/// <summary>Builds a model for the EF tools in the module schema, without an HTTP request.</summary>
internal sealed class AiDbContextFactory : IDesignTimeDbContextFactory<AiDbContext>
{
    public AiDbContext CreateDbContext(string[] arguments)
    {
        var tenant = new TenantContext();
        tenant.EnterSystemMode();
        return new AiDbContext(ModulePostgres.DesignTimeOptions<AiDbContext>(), tenant);
    }
}
