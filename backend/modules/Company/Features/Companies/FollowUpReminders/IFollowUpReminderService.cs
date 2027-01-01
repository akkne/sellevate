namespace Sellevate.Company.Features.Companies.FollowUpReminders;

/// <summary>Processes only the current organization. The background service selects organizations.</summary>
public interface IFollowUpReminderService
{
    /// <summary>
    /// Returns the number of dates confirmed by Notification and still current when acknowledged.
    /// Failed or interrupted deliveries remain eligible for a later poll.
    /// </summary>
    Task<int> ProcessDueFollowUpsAsync(CancellationToken cancellationToken = default);
}
