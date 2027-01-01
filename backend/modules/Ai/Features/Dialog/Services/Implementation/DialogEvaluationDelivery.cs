using Sellevate.Ai.Eventing;
using Sellevate.Ai.Features.Dialog.Constants;
using Sellevate.Ai.Features.Dialog.Models;
using Sellevate.Ai.Features.Dialog.Services.Abstract;

namespace Sellevate.Ai.Features.Dialog.Services.Implementation;

/// <summary>
/// Manual retries and recovery share a claim. SQL consumers deduplicate by session ID in one
/// transaction, including when a commit succeeded but the Mongo acknowledgement was lost.
/// </summary>
internal sealed class DialogEvaluationDelivery(
    IDialogSessionRepository sessions,
    IDialogEventPublisher publisher,
    ILogger<DialogEvaluationDelivery> logger)
{
    internal async Task<bool> TryApplyAsync(string sessionId, Guid userId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var claimId = Guid.NewGuid().ToString("N");
        using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        attempt.CancelAfter(TimeSpan.FromSeconds(45));
        try
        {
            var grade = await sessions.TryClaimEvaluationAsync(sessionId, userId, claimId, attempt.Token);
            if (grade is null)
            {
                return false;
            }

            var quality = Math.Clamp(grade.Score, DialogScoreScale.Minimum, DialogScoreScale.Maximum)
                          * DialogScoreScale.LearningServiceScaleFactor;
            await publisher.PublishEvaluatedAsync(
                new DialogEvaluatedEvent(userId, sessionId, grade.BundleId, grade.ModeId,
                    grade.RawScore, grade.XpEarned, grade.ModeKey, quality, grade.EvaluatedAt),
                attempt.Token);

            return await sessions.MarkEvaluationAppliedAsync(sessionId, userId, claimId, attempt.Token);
        }
        catch (Exception exception)
        {
            try
            {
                using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                await sessions.ReleaseEvaluationClaimAsync(sessionId, userId, claimId, cleanup.Token);
            }
            catch (Exception releaseError)
            {
                logger.LogWarning(releaseError, "Dialog {SessionId} claim will expire before recovery", sessionId);
            }

            cancellationToken.ThrowIfCancellationRequested();
            logger.LogError(exception, "Progress update is pending for dialog {SessionId}", sessionId);
            throw new DialogEvaluationPendingException(exception);
        }
    }
}
