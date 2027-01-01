using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Learning.Features.Techniques.Services.Abstract;
using Sellevate.Learning.Features.Techniques.Services.Implementation;

namespace Sellevate.Learning.Features.Techniques;

/// <summary>Reads learner content, records progress and meters AI in the same workspace.
/// Platform staff using the learner screen also get an ordinary tenant scope.</summary>
public sealed class GuidebookWorkspace(IServiceScopeFactory scopeFactory, ITenantContext requestTenant) : IDisposable
{
    private readonly IServiceScope _learnerScope = scopeFactory.CreateScope();

    internal ITechniqueService Library => _learnerScope.ServiceProvider.GetRequiredService<ITechniqueService>();
    internal TechniqueRecommender Recommendations => _learnerScope.ServiceProvider.GetRequiredService<TechniqueRecommender>();

    internal void SelectLearner(Guid userId) =>
        _learnerScope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(requestTenant.OrganizationId ?? userId);

    public void Dispose() => _learnerScope.Dispose();
}
