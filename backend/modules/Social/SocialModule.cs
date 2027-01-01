using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Social.Contracts.Storage;
using Sellevate.Social.Eventing;
using Sellevate.Social.Features.Chat.Services.Abstract;
using Sellevate.Social.Features.Discuss;
using Sellevate.Social.Features.Friends;
using Sellevate.Social.Features.Friends.Services.Abstract;
using Sellevate.Social.Infrastructure.Data;
using Sellevate.Social.Infrastructure.Identity;
using Sellevate.Social.Infrastructure.Mongo;
using Sellevate.Social.Infrastructure.Storage;

namespace Sellevate.Social;

public static class SocialModule
{
    public static IServiceCollection AddSocialModule(
        this IServiceCollection services, IConfiguration configuration, bool runWorkers)
    {
        services.AddModuleDbContext<SocialDbContext>((provider, options) =>
        {
            var storage = provider.GetRequiredKeyedService<ITenantContext>(PersonalFriendScopeAttribute.StorageKey);
            options.UseModulePostgres<SocialDbContext>(provider, configuration)
                .AddInterceptors(new TenantSaveChangesInterceptor(storage), new TenantConnectionInterceptor(storage));
        });

        services.AddScoped<ITeamChatAccess, TeamChatAccess>();
        services.AddScoped<IFriendDirectory, FriendDirectoryAdapter>();
        services.AddScoped<ISocialEventPublisher, SocialEventPublisher>();
        services.AddSingleton<LocalEventHandler, UserReplicaHandler>();

        if (runWorkers)
        {
            services.AddScoped<SocialNotificationRecovery>();
            services.AddHostedService<SocialNotificationRecoveryService>();
        }

        return services.AddSocialMongo(configuration)
            .AddSocialObjectStorage(configuration)
            .AddFriendFeatureServices()
            .AddDiscussFeatureServices();
    }

    public static async Task InitializeSocialAsync(this WebApplication app)
    {
        var storage = app.Services.GetRequiredService<IObjectStorage>();
        await storage.EnsureBucketExistsAsync(app.Lifetime.ApplicationStopping);
    }
}
