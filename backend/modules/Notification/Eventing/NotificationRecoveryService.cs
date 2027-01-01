using Microsoft.Extensions.Options;
using Sellevate.BuildingBlocks.Contracts.Gamification;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Notification.Features.Notifications.Services.Abstract;
using Sellevate.Notification.Infrastructure.Configuration;

namespace Sellevate.Notification.Eventing;

/// <summary>
/// Reconcile recent domain activity after a failed external effect or a process restart.
/// No foreign table access, synthetic republishing, or replay of pre-migration history.
/// </summary>
internal sealed class NotificationRecoveryService(
    IServiceScopeFactory scopes,
    IMonolithActivation activation,
    INotificationEventMapper mapper,
    IOptions<NotificationStorageConfiguration> options,
    ILogger<NotificationRecoveryService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);
    private const int PageSize = 100;
    private DateTime? _lastSuccessfulRun;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await RecoverAsync(DateTime.UtcNow, stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Recent notification recovery failed. The next pass will overlap this interval.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    internal async Task RecoverAsync(DateTime untilUtc, CancellationToken cancellationToken)
    {
        var fromUtc = untilUtc.AddDays(-1);
        if (_lastSuccessfulRun is { } previous && previous - Interval > fromUtc)
        {
            fromUtc = previous - Interval;
        }

        if (fromUtc < activation.SinceUtc)
        {
            fromUtc = activation.SinceUtc;
        }

        if (untilUtc <= fromUtc)
        {
            return;
        }

        await using var system = scopes.CreateAsyncScope();
        var services = system.ServiceProvider;
        services.GetRequiredService<TenantContext>().EnterSystemMode();
        await RestoreRegistrationsAsync(services.GetRequiredService<IIdentityNotifications>(), fromUtc, untilUtc, cancellationToken);
        if (options.Value.RewardsInboxEnabled)
        {
            await RestoreRewardsAsync(services.GetRequiredService<IGamificationRecovery>(), fromUtc, untilUtc, cancellationToken);
        }

        _lastSuccessfulRun = untilUtc;
    }

    private async Task RestoreRegistrationsAsync(
        IIdentityNotifications identity, DateTime fromUtc, DateTime untilUtc, CancellationToken cancellationToken)
    {
        Guid? after = null;
        while (true)
        {
            var contacts = await identity.RegisteredAsync(fromUtc, untilUtc, after, PageSize, cancellationToken);
            foreach (var contact in contacts)
            {
                await UserReplicaHandler.RegisterAsync(scopes, contact, cancellationToken);
            }

            if (contacts.Count < PageSize)
            {
                return;
            }

            after = contacts[^1].UserId;
        }
    }

    private async Task RestoreRewardsAsync(
        IGamificationRecovery rewards, DateTime fromUtc, DateTime untilUtc, CancellationToken cancellationToken)
    {
        ActivityCursor? cursor = null;
        do
        {
            var page = await rewards.ReadAsync(fromUtc, untilUtc, cursor, PageSize, cancellationToken);
            foreach (var achievement in page.Achievements)
            {
                await RestoreRewardAsync(achievement.OrganizationId, Topics.AchievementUnlocked,
                    new AchievementUnlockedEvent(achievement.UserId, achievement.AchievementKey, achievement.Title,
                        achievement.UserAchievementId), cancellationToken);
            }

            foreach (var milestone in page.Milestones)
            {
                await RestoreRewardAsync(milestone.OrganizationId, Topics.StreakMilestone,
                    new StreakMilestoneEvent(milestone.UserId, milestone.DayCount, milestone.BonusXp,
                        milestone.AchievedOn), cancellationToken);
            }

            cursor = page.Next;
        }
        while (cursor is not null);
    }

    private async Task RestoreRewardAsync<T>(Guid organizationId, string type, T payload, CancellationToken cancellationToken)
    {
        var request = mapper.Map(EventEnvelope.Create(type, payload, organizationId: organizationId));
        if (request is not null)
        {
            await using var scope = scopes.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(organizationId);
            await scope.ServiceProvider.GetRequiredService<INotificationService>().CreateAsync(request, cancellationToken);
        }
    }
}
