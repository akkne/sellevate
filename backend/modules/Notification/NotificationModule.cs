using Sellevate.BuildingBlocks.Messaging;
using Sellevate.Notification.Common.Constants;
using Sellevate.Notification.Eventing;
using Sellevate.Notification.Features.Notifications.Emails;
using Sellevate.Notification.Features.Notifications.Emails.Delayed;
using Sellevate.Notification.Features.Notifications.Emails.Templates;
using Sellevate.Notification.Features.Notifications.Services.Abstract;
using Sellevate.Notification.Features.Notifications.Services.Implementation;
using Sellevate.Notification.Features.Users;
using Sellevate.Notification.Infrastructure.Configuration;

namespace Sellevate.Notification;

/// <summary>
/// The service's single composition root. Lifetimes are not incidental: the store, the mapper, the
/// user directory and the delayed-email scheduler are stateless singletons, while
/// <c>NotificationService</c> and the email dispatcher are scoped because they resolve the ambient
/// <c>ITenantContext</c> — which is why the store takes the organization as a parameter instead.
/// </summary>
public static class NotificationModule
{
    public static IServiceCollection AddNotificationModule(
        this IServiceCollection services,
        IConfiguration configuration,
        bool runWorkers)
    {
        services.Configure<NotificationStorageConfiguration>(
            configuration.GetSection(NotificationStorageConfiguration.SectionName));
        services.Configure<NotificationEmailConfiguration>(
            configuration.GetSection(NotificationEmailConfiguration.SectionName));

        services.AddSingleton<INotificationStore, RedisNotificationStore>();
        services.AddSingleton<INotificationPreferencesStore, RedisNotificationPreferencesStore>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddSingleton<INotificationEventMapper, NotificationEventMapper>();

        AddEmailNotifications(services, configuration);

        services.AddSingleton<LocalEventHandler, NotificationEventHandler>();
        services.AddSingleton<LocalEventHandler, UserReplicaHandler>();
        if (runWorkers)
        {
            services.AddHostedService<DelayedChatEmailDispatcherService>();
            services.AddHostedService<NotificationRecoveryService>();
        }

        return services;
    }

    /// <summary>
    /// The host supplies the shared email transport. Identity revalidates the recipient.
    /// This module maintains the existing Redis projection and the notification templates.
    /// The templates are registered as a collection so the renderer can index them by type; the
    /// generic fallback is registered on its own concrete type so it stays out of that index.
    /// </summary>
    private static void AddEmailNotifications(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IUserDirectory, RedisUserDirectory>();

        services.AddSingleton<INotificationEmailTemplate, FriendRequestEmailTemplate>();
        services.AddSingleton<INotificationEmailTemplate, FriendRequestAcceptedEmailTemplate>();
        services.AddSingleton<INotificationEmailTemplate, ChatMessageEmailTemplate>();
        services.AddSingleton<INotificationEmailTemplate, DiscussReplyEmailTemplate>();
        services.AddSingleton<INotificationEmailTemplate, WelcomeEmailTemplate>();
        services.AddSingleton<GenericNotificationEmailTemplate>();

        services.AddSingleton<INotificationEmailRenderer>(serviceProvider => new NotificationEmailRenderer(
            serviceProvider.GetServices<INotificationEmailTemplate>(),
            serviceProvider.GetRequiredService<GenericNotificationEmailTemplate>(),
            ResolveFrontendBaseUrl(configuration)));

        services.AddScoped<INotificationEmailDispatcher, NotificationEmailDispatcher>();
        services.AddSingleton<IDelayedChatEmailScheduler, RedisDelayedChatEmailScheduler>();
    }

    /// <summary>
    /// The origin absolute links in emails are built against. <see cref="ConfigurationKeys.FrontendUrl"/>
    /// doubles as the CORS allow-list and may therefore carry a comma-separated list; the first entry
    /// is the canonical UI.
    /// </summary>
    private static string ResolveFrontendBaseUrl(IConfiguration configuration)
    {
        var configured = configuration[ConfigurationKeys.FrontendUrl] ?? ConfigurationKeys.DefaultFrontendUrl;
        return configured
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault() ?? ConfigurationKeys.DefaultFrontendUrl;
    }
}
