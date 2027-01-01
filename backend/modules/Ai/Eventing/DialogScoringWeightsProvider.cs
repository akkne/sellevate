namespace Sellevate.Ai.Eventing;

/// <summary>
/// Gamification supplies weights at startup and after settings commits. The AI singleton
/// replaces the full snapshot atomically so concurrent dialog requests always read one
/// consistent set. Built-in defaults apply when the installation has no settings row.
/// </summary>
internal sealed class DialogScoringWeightsProvider : IDialogScoringWeightsProvider
{
    private volatile DialogScoringWeights _current = DialogScoringWeights.Default;

    public DialogScoringWeights Current => _current;

    public void Update(DialogScoringWeights weights)
    {
        ArgumentNullException.ThrowIfNull(weights);
        _current = weights;
    }
}
