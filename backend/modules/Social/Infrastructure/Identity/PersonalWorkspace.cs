using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Social.Infrastructure.Identity;

internal sealed class PersonalScopeSelection
{
    internal bool Enabled { get; set; }
}

/// <summary>Provides a second scoped storage session while retaining the signed Identity organization.</summary>
internal sealed class PersonalWorkspace(IServiceScopeFactory factory, IHttpContextAccessor accessor,
    TenantContext identity, [FromKeyedServices(PersonalFriendScopeAttribute.StorageKey)] ITenantContext current) : IDisposable
{
    private IServiceScope? _personal;

    internal bool Available => current.OrganizationId != PersonalFriendScopeAttribute.PartitionId &&
        PersonalFriendScopeAttribute.AllowsPersonal(accessor.HttpContext, identity);

    internal T Get<T>() where T : notnull
    {
        if (!Available)
        {
            throw new InvalidOperationException("Personal friendship scope is unavailable.");
        }

        if (_personal is null)
        {
            _personal = factory.CreateScope();
            _personal.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(identity.OrganizationId!.Value);
            _personal.ServiceProvider.GetRequiredService<PersonalScopeSelection>().Enabled = true;
        }

        return _personal.ServiceProvider.GetRequiredService<T>();
    }

    public void Dispose() => _personal?.Dispose();
}
