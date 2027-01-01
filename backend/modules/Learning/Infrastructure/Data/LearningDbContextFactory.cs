using Microsoft.EntityFrameworkCore.Design;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Learning.Infrastructure.Data;

/// <summary>Builds a model for the EF tools in the module schema, without an HTTP request.</summary>
internal sealed class LearningDbContextFactory : IDesignTimeDbContextFactory<LearningDbContext>
{
    public LearningDbContext CreateDbContext(string[] arguments)
    {
        var tenant = new TenantContext();
        tenant.EnterSystemMode();
        return new LearningDbContext(ModulePostgres.DesignTimeOptions<LearningDbContext>(), tenant);
    }
}
