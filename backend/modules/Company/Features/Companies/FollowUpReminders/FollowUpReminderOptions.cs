namespace Sellevate.Company.Features.Companies.FollowUpReminders;

public sealed class FollowUpReminderOptions
{
    public const string SectionName = "FollowUpReminder";

    public int PollIntervalMinutes { get; set; } = 5;

    /// <summary>Maximum number of due dates inspected per organization and poll.</summary>
    public int BatchSize { get; set; } = 100;

    /// <summary>A failed delivery remains due for a later poll.</summary>
    public int PublishMaxAttempts { get; set; } = 3;

    public int PublishRetryBaseDelayMilliseconds { get; set; } = 100;
}
