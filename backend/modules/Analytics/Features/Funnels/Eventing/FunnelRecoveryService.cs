using Sellevate.Analytics.Features.Funnels.Models;
using Sellevate.Analytics.Features.Funnels.Services.Abstract;
using Sellevate.BuildingBlocks.Contracts.Gamification;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Analytics.Features.Funnels.Eventing;

/// <summary>Recover committed grants and registrations directly from their owning modules.</summary>
internal sealed class FunnelRecoveryService(
    IServiceScopeFactory scopes, IMonolithActivation activation, ILogger<FunnelRecoveryService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);
    private const int PageSize = 500;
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
                logger.LogError(exception, "Funnel recovery failed. The next pass will retry this window.");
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

        if (activation.SinceUtc > fromUtc)
        {
            fromUtc = activation.SinceUtc;
        }

        if (fromUtc >= untilUtc)
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().EnterSystemMode();
        var recorder = services.GetRequiredService<IFunnelEventRecorder>();
        var rewards = services.GetRequiredService<IGamificationRecovery>();
        ActivityCursor? cursor = null;
        do
        {
            var page = await rewards.ReadAsync(fromUtc, untilUtc, cursor, PageSize, cancellationToken);
            foreach (var grant in page.Grants)
            {
                var payload = new ExperiencePointsGrantedEvent(grant.UserId, grant.Amount, grant.Source, grant.GrantId);
                await recorder.RecordAsync(EventEnvelope.Create(Topics.XpGranted, payload,
                    organizationId: grant.OrganizationId), cancellationToken);
            }

            cursor = page.Next;
        }
        while (cursor is not null);

        var identity = services.GetRequiredService<IIdentityNotifications>();
        Guid? after = null;
        while (true)
        {
            var users = await identity.RegisteredAsync(fromUtc, untilUtc, after, PageSize, cancellationToken);
            foreach (var user in users)
            {
                await recorder.RecordAsync(EventEnvelope.Create(Topics.UserRegistered, new { user.UserId }), cancellationToken);
            }

            if (users.Count < PageSize)
            {
                break;
            }

            after = users[^1].UserId;
        }

        _lastSuccessfulRun = untilUtc;
    }
}
