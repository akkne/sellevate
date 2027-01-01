namespace Sellevate.Ai.Eventing;

/// <summary>Applies an already persisted evaluation. Consumers deduplicate by dialog session ID.</summary>
public interface IDialogEventPublisher
{
    Task PublishEvaluatedAsync(DialogEvaluatedEvent payload, CancellationToken cancellationToken = default);
}
