using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;

namespace Sellevate.Ai.Eventing;

internal sealed class GamificationDialogWeightsHandler(ILogger<GamificationDialogWeightsHandler> logger) : LocalEventHandler(logger)
{
    protected override IReadOnlyCollection<string> Topics => [BuildingBlocks.Eventing.Topics.GamificationDialogWeightsUpdated];

    /// <summary>
    /// The explicit, auditable opt-out the base class asks for: platform-wide configuration with
    /// no tenant to attribute it to, and no tenant-scoped read or write in the handler.
    /// </summary>
    protected override bool RequiresOrganization => false;

    protected override bool AfterCommit => true;

    protected override Task HandleAsync(EventEnvelope envelope, IServiceProvider scopedServices, CancellationToken cancellationToken)
    {
        var payload = envelope.DataAs<GamificationDialogWeightsUpdatedEvent>();
        if (payload is null)
        {
            return Task.CompletedTask;
        }

        var multiplier = payload.Multiplier <= 0 ? 1.0 : payload.Multiplier;
        scopedServices.GetRequiredService<IDialogScoringWeightsProvider>().Update(new DialogScoringWeights(
            payload.Confidence,
            payload.Structure,
            payload.Objection,
            payload.Goal,
            multiplier));

        Logger.LogInformation(
            "Updated dialog scoring weights from Gamification: {Confidence}/{Structure}/{Objection}/{Goal} x{Multiplier}",
            payload.Confidence, payload.Structure, payload.Objection, payload.Goal, multiplier);

        return Task.CompletedTask;
    }
}
