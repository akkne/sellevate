using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Ai.Features.Dialog.Services.Implementation;

/// <summary>
/// Reconciles saved grades only. System mode is limited to discovery. Each attempt starts with
/// a fresh, organization-bound scope and rechecks the owner and session before reading the grade.
/// </summary>
internal sealed class DialogEvaluationRecovery(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<DialogEvaluationRecovery> logger) : BackgroundService
{
    internal const int BatchSize = 32;
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
    private string? _after;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        try
        {
            await PrepareIndexAsync(stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ReconcileAsync(stoppingToken);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(exception, "Could not scan pending dialog evaluations. Will retry next cycle");
                }

                await Task.Delay(Interval, clock, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task PrepareIndexAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            await Discovery(scope.ServiceProvider).EnsurePendingIndexAsync(timeout.Token);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Cannot ensure dialog_pending_evaluations index. Recovery will use existing indexes");
        }
    }

    /// <summary>Advance the cursor even on a failed delivery to keep later tenants reachable.</summary>
    internal async Task ReconcileAsync(CancellationToken cancellationToken)
    {
        PendingEvaluationPage page;
        await using (var scope = scopes.CreateAsyncScope())
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            page = await Discovery(scope.ServiceProvider).FindPendingAsync(_after, BatchSize, timeout.Token);
        }

        _after = page.NextId;
        if (page.InvalidCount > 0)
        {
            logger.LogWarning("Skipped {Count} pending dialog evaluations with invalid owner identifiers", page.InvalidCount);
        }

        var recovered = 0;
        foreach (var item in page.Items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(item.OrganizationId);
                var delivery = scope.ServiceProvider.GetRequiredService<DialogEvaluationDelivery>();
                if (await delivery.TryApplyAsync(item.SessionId, item.UserId, cancellationToken))
                {
                    recovered++;
                }
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Could not recover dialog {SessionId} for organization {OrganizationId}",
                    item.SessionId, item.OrganizationId);
            }
        }

        if (page.Items.Count > 0)
        {
            logger.LogInformation("Applied {Recovered} of {Discovered} pending dialog evaluations", recovered, page.Items.Count);
        }
    }

    private static DialogSessionRepository Discovery(IServiceProvider services)
    {
        services.GetRequiredService<TenantContext>().EnterSystemMode();
        return services.GetRequiredService<DialogSessionRepository>();
    }
}
