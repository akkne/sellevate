using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Identity.Eventing;
using Sellevate.Identity.Features.Auth;
using Sellevate.Identity.Features.Avatars;
using Sellevate.Identity.Features.Invites;
using Sellevate.Identity.Features.Membership;
using Sellevate.Identity.Features.Onboarding;
using Sellevate.Identity.Features.Organizations;
using Sellevate.Identity.Features.PlatformAdmin;
using Sellevate.Identity.Features.Profile;
using Sellevate.Identity.Infrastructure;
using Sellevate.Identity.Infrastructure.Data;

namespace Sellevate.Identity;

public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(
        this IServiceCollection services,
        IConfiguration configuration,
        bool runWorkers)
    {
        services.AddIdentityDataAccess(configuration);
        services.AddScoped<IUserEventPublisher, UserEventPublisher>();
        services.AddSingleton<LocalEventHandler, OrganizationReplicaHandler>();
        services.AddScoped<IIdentityDirectory, IdentityDirectory>();
        services.AddScoped<IIdentityNotifications, IdentityNotifications>();
        services.AddScoped<TeamDirectory>();
        services.AddExceptionHandler<IdentityExceptionHandler>();

        return services
            .AddAvatarStorage(configuration)
            .AddAuthenticationFeatureServices(configuration, runWorkers)
            .AddInviteFeatureServices(configuration)
            .AddOnboardingFeatureServices()
            .AddOrganizationBootstrapFeatureServices()
            .AddPlatformAdminFeatureServices(configuration)
            .AddProfileFeatureServices();
    }

    /// <summary>
    /// Called by the host only for a new installation with a pending seed. A failure must reach
    /// the host so the installation stays pending and the same seed can safely resume.
    /// </summary>
    public static async Task InitializeIdentityAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().EnterSystemMode();
        var cancellationToken = app.Lifetime.ApplicationStopping;

        await services.GetRequiredService<SuperAdminSeeder>().SeedAsync(cancellationToken);
        await services.GetRequiredService<DefaultAvatarSeeder>().SeedAsync(cancellationToken);
    }
}
