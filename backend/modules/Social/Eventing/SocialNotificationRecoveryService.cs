using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Social.Eventing;

/// <summary>
/// Reconcile committed Social facts with Notification after a restart. Read receipts run first
/// so Redis can suppress pending chat email even if the user never reopens the conversation.
/// </summary>
internal sealed class SocialNotificationRecoveryService(
    IServiceScopeFactory scopes,
    IMonolithActivation activation,
    ILogger<SocialNotificationRecoveryService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(2);
    private DateTime? _lastSuccessfulSqlPass;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            await RecoverAsync(DateTime.UtcNow, stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>
    /// Overlap reads so a concurrent commit is seen again. Advance the cursor only after success.
    /// Notification recognizes the original domain delivery keys on retry.
    /// </summary>
    internal async Task RecoverAsync(DateTime untilUtc, CancellationToken token)
    {
        var fromUtc = SocialNotificationRecovery.ReplayFromUtc(activation.SinceUtc, untilUtc);

        if (fromUtc >= untilUtc)
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().EnterSystemMode();
        var recovery = services.GetRequiredService<SocialNotificationRecovery>();
        try
        {
            await recovery.RecoverChatsAsync(fromUtc, untilUtc, token);
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            logger.LogError(exception, "Chat notification recovery failed. Pending messages remain in MongoDB.");
        }

        if (_lastSuccessfulSqlPass is { } previous && previous - Interval > fromUtc)
        {
            fromUtc = previous - Interval;
        }

        try
        {
            if (await recovery.RecoverSqlAsync(fromUtc, untilUtc, token))
            {
                _lastSuccessfulSqlPass = untilUtc;
            }
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            logger.LogError(exception, "Friendship and discussion recovery failed. The next pass will retry this window.");
        }
    }
}
