using Microsoft.EntityFrameworkCore;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.Gamification.Eventing;
using Sellevate.Gamification.Infrastructure.Data;

namespace Sellevate.Gamification.DependencyInjection;

/// <summary>Hydrates AI's in-process scoring settings before requests, including on replicas without jobs.</summary>
internal sealed class DialogWeightsInitializer(
    IServiceScopeFactory scopes, IHostEnvironment environment, IConfiguration configuration) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (environment.IsEnvironment("Testing") && !configuration.GetValue<bool>("Database:Initialize"))
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<GamificationDbContext>();
        var settings = await database.GamificationSettings.AsNoTracking()
            .OrderBy(row => row.Id).FirstOrDefaultAsync(cancellationToken);
        if (settings is null)
        {
            return;
        }

        await scope.ServiceProvider.GetRequiredService<IEventPublisher>()
            .PublishAsync(Topics.GamificationDialogWeightsUpdated, GamificationDialogWeightsUpdatedEvent.From(settings),
                cancellationToken: cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
