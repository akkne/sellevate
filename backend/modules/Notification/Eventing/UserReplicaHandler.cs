using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Notification.Common.Constants;
using Sellevate.Notification.Features.Notifications.Models;
using Sellevate.Notification.Features.Notifications.Services.Abstract;
using Sellevate.Notification.Features.Users;
using StackExchange.Redis;

namespace Sellevate.Notification.Eventing;

/// <summary>
/// Welcome notices belong to the recipient's personal scope. Revalidate registrations
/// against Identity so a late event cannot recreate a deleted profile from its payload.
/// </summary>
internal sealed class UserReplicaHandler(
    IServiceScopeFactory scopes, IConnectionMultiplexer redis, ILogger<UserReplicaHandler> logger) : LocalEventHandler(logger)
{
    protected override bool RequiresOrganization => false;
    protected override bool AfterCommit => true;

    protected override IReadOnlyCollection<string> Topics =>
    [
        BuildingBlocks.Eventing.Topics.UserRegistered,
        BuildingBlocks.Eventing.Topics.UserUpdated,
        BuildingBlocks.Eventing.Topics.UserDeleted,
    ];

    protected override async Task HandleAsync(
        EventEnvelope envelope, IServiceProvider scopedServices, CancellationToken cancellationToken)
    {
        var directory = scopedServices.GetRequiredService<IUserDirectory>();
        switch (envelope.Type)
        {
            case BuildingBlocks.Eventing.Topics.UserRegistered:
                if (!redis.IsConnected)
                {
                    Logger.LogWarning("Redis unavailable. Recent registration recovery will retry the welcome notice");
                    return;
                }

                if (envelope.DataAs<UserRegisteredEvent>() is { } registered && registered.UserId != Guid.Empty)
                {
                    await using var system = scopes.CreateAsyncScope();
                    system.ServiceProvider.GetRequiredService<TenantContext>().EnterSystemMode();
                    var contact = await system.ServiceProvider.GetRequiredService<IIdentityNotifications>()
                        .FindAsync(registered.UserId, registered.UserId, cancellationToken);
                    if (contact is not null)
                    {
                        await RegisterAsync(scopes, contact, cancellationToken);
                    }
                }
                break;
            case BuildingBlocks.Eventing.Topics.UserUpdated:
                if (envelope.DataAs<UserUpdatedEvent>() is { } updated)
                {
                    await directory.UpdateDisplayNameAsync(updated.UserId, updated.DisplayName ?? string.Empty, cancellationToken);
                }
                break;
            case BuildingBlocks.Eventing.Topics.UserDeleted:
                if (envelope.DataAs<UserDeletedEvent>() is { } deleted)
                {
                    await directory.RemoveAsync(deleted.UserId, cancellationToken);
                    await scopedServices.GetRequiredService<INotificationPreferencesStore>()
                        .RemoveAsync(deleted.UserId, cancellationToken);
                }
                break;
        }
    }

    internal static async Task RegisterAsync(
        IServiceScopeFactory scopes, NotificationContact contact, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().SetOrganization(contact.UserId);
        await services.GetRequiredService<IUserDirectory>()
            .UpsertAsync(new UserProfile(contact.UserId, contact.Email, contact.DisplayName ?? string.Empty), cancellationToken);

        await services.GetRequiredService<INotificationService>().CreateAsync(
            new CreateNotificationRequest(
                contact.UserId,
                NotificationType.UserWelcome,
                NotificationTitles.Welcome,
                "Аккаунт готов. Можно начинать первую тренировку.",
                NotificationActionRoutes.Home,
                contact.UserId.ToString(),
                SendEmail: true),
            cancellationToken);
    }
}
