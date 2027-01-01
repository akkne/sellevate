using Microsoft.Extensions.Options;
using Sellevate.Analytics.Features.Presence.Services.Abstract;
using Sellevate.Analytics.Infrastructure.Configuration;
using Sellevate.Analytics.Infrastructure.Metrics;

namespace Sellevate.Analytics.Features.Presence.Services.Implementation;

/// <summary>Refresh the aggregate gauge and prune inactive users without exposing any tenant labels.</summary>
internal sealed class PresenceGaugeUpdaterService : BackgroundService
{
    private readonly IPresenceTracker _presenceTracker;
    private readonly ILogger<PresenceGaugeUpdaterService> _logger;
    private readonly TimeSpan _updateInterval;
    private readonly TimeSpan _pruneInterval;
    private readonly TimeSpan _startupJitter;
    private DateTime _lastPruneUtc = DateTime.MinValue;

    public PresenceGaugeUpdaterService(
        IPresenceTracker presenceTracker,
        IOptions<PresenceConfiguration> presenceConfiguration,
        ILogger<PresenceGaugeUpdaterService> logger)
    {
        ArgumentNullException.ThrowIfNull(presenceTracker);
        ArgumentNullException.ThrowIfNull(presenceConfiguration);
        ArgumentNullException.ThrowIfNull(logger);
        _presenceTracker = presenceTracker;
        _logger = logger;
        _updateInterval = TimeSpan.FromSeconds(presenceConfiguration.Value.GaugeRefreshIntervalSeconds);
        _pruneInterval = TimeSpan.FromMinutes(presenceConfiguration.Value.PruneIntervalMinutes);
        _startupJitter = TimeSpan.FromMilliseconds(
            Random.Shared.Next(0, (int)_updateInterval.TotalMilliseconds));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_startupJitter > TimeSpan.Zero)
        {
            await Task.Delay(_startupJitter, stoppingToken);
        }

        try
        {
            using var updateTimer = new PeriodicTimer(_updateInterval);
            do
            {
                await RefreshOnlineGaugeAsync(stoppingToken);
            }
            while (await updateTimer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <summary>
    /// Reads the count, sets the gauge, and compacts the Redis sets on a slower cadence. Pruning can
    /// never change a reported value — <see cref="IPresenceTracker.CountOnlineAsync"/> already filters
    /// by the presence window — so it is spaced out to avoid redundant writes on every tick.
    /// </summary>
    private async Task RefreshOnlineGaugeAsync(CancellationToken cancellationToken)
    {
        try
        {
            var onlineUserCount = await _presenceTracker.CountOnlineAcrossAllOrganizationsAsync(cancellationToken);
            AppMetrics.UsersOnline.Set(onlineUserCount);

            var now = DateTime.UtcNow;
            if (now - _lastPruneUtc >= _pruneInterval)
            {
                await _presenceTracker.PruneAsync(cancellationToken);
                _lastPruneUtc = now;
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "Failed to refresh app_users_online gauge");
        }
    }
}
