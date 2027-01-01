using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.Learning.Common.Constants;
using Sellevate.Learning.Eventing;
using Sellevate.Learning.Features.Assignments.Models;
using Sellevate.Learning.Features.Assignments.Services.Abstract;
using Sellevate.Learning.Infrastructure.Data;

namespace Sellevate.Learning.Features.Assignments.Services.Implementation;

/// <summary>
/// Phase 40.23. One organization's share of the deadline sweep
/// (docs/operations/jobs.md §4e).
///
/// <para>
/// <b>The roster is consulted before anybody is warned.</b> A progress row outlives the person's
/// employment on purpose — it is the record that they were asked, and 40.23 never deletes one — so
/// the set of people who still have work outstanding is not the same as the set of people who should
/// hear about it. Skipping that check would mail somebody's former employer's homework deadline to
/// them for as long as the assignment stayed open. When the roster cannot be read, the sweep skips
/// this organization for this tick rather than warning everybody: a notice deferred by half an hour
/// costs nothing, and the tick that follows will pick it up because nothing has been marked as sent.
/// </para>
///
/// <para>
/// <b>Sent-ness is recorded on the assignment, not per person.</b> The notice is about a date, and
/// every unfinished recipient gets it at the same moment, so one timestamp answers "have I announced
/// this deadline". Moving the deadline clears it (that is <c>AssignmentService</c>'s job on update),
/// which is what makes an extended deadline announce itself again.
/// </para>
///
/// <para>
/// <b>Phase 40.26 added the second half of the same tick: the digest for the РОП.</b> The roadmap's
/// claim is that adoption fails on whether the РОП pushes their team, not on content — so the day
/// before the deadline the people who administer the organization are told, by name, who has not
/// opened it, and the notice carries the one-click reminder rather than a link to a report. It rides
/// the same pass, the same roster read and the same timestamp deliberately: they answer the same
/// question about the same date, and two sweeps would have meant two clocks that could disagree
/// about when "a day before" is.
/// </para>
/// </summary>
internal sealed class AssignmentDeadlineNoticeService(
    LearningDbContext databaseContext,
    IIdentityDirectory memberDirectory,
    ILearningEventPublisher eventPublisher,
    IOptions<AssignmentOptions> options,
    ILogger<AssignmentDeadlineNoticeService> logger) : IAssignmentDeadlineNoticeService
{
    /// <summary>
    /// How many names the digest spells out before it starts counting. Five: enough that a small
    /// team is listed in full and a large one is still a sentence somebody reads on a phone, and the
    /// true total travels beside it, so the number is never the thing that got truncated.
    /// </summary>
    private const int MaximumNamesInDigest = 5;

    /// <summary>
    /// Raise notices for active members with unfinished work and administrator digests
    /// for the same upcoming deadline. Read both recipient groups from Identity in the
    /// current transaction. If the roster query fails, defer the organization to the
    /// next pass. An empty administrator list still allows member notices.
    ///
    /// <para>Keep the original timestamp even when replaying recent notices for recovery.
    /// A deadline with no unfinished work is also stamped. Return the number of notices
    /// raised in this pass.</para>
    /// </summary>
    /// <remarks>
    /// Keep the original timestamp. Extending it on retries would make a notice eligible forever.
    /// </remarks>
    public async Task<int> PublishDueNoticesAsync(DateTime since, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var horizon = now.AddHours(options.Value.EffectiveDeadlineNoticeLeadHours);

        await using var tenantScope = await TenantTransactionScope.BeginWriteAsync(databaseContext, cancellationToken);

        var dueAssignments = await databaseContext.Assignments
            .Where(assignment => assignment.Status == AssignmentStatuses.Active
                                 && assignment.Deadline != null
                                 && assignment.Deadline <= horizon
                                 && assignment.Deadline > now
                                 && (assignment.DeadlineNoticeSentAt == null || assignment.DeadlineNoticeSentAt >= since))
            .ToListAsync(cancellationToken);

        if (dueAssignments.Count == 0)
        {
            return 0;
        }

        IdentityRoster roster;
        try
        {
            roster = await memberDirectory.GetRosterAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(
                exception,
                "Deadline notices were skipped this tick: the organization roster could not be read.");

            return 0;
        }

        var liveMemberIds = roster.MemberIds.ToHashSet();
        var assignmentIds = dueAssignments.Select(assignment => assignment.Id).ToList();

        var openProgressRows = await (
            from record in databaseContext.AssignmentProgressRecords.AsNoTracking()
            join assignment in databaseContext.Assignments.AsNoTracking() on record.AssignmentId equals assignment.Id
            where assignmentIds.Contains(record.AssignmentId)
                && record.Status != AssignmentProgressStatuses.Completed
                && (assignment.DeadlineNoticeSentAt == null || record.IssuedAt == null
                    || record.IssuedAt <= assignment.DeadlineNoticeSentAt)
            select new { record.AssignmentId, record.UserId, record.Status })
            .ToListAsync(cancellationToken);

        var unfinishedByAssignment = openProgressRows
            .GroupBy(record => record.AssignmentId)
            .ToDictionary(group => group.Key, group => group.Select(record => record.UserId).ToList());

        var notStartedByAssignment = openProgressRows
            .Where(record => record.Status == AssignmentProgressStatuses.NotStarted
                             && liveMemberIds.Contains(record.UserId))
            .GroupBy(record => record.AssignmentId)
            .ToDictionary(group => group.Key, group => group.Select(record => record.UserId).ToList());

        var displayNamesByUserId = await ReadDisplayNamesAsync(
            notStartedByAssignment.Values.SelectMany(userIds => userIds).ToList(), cancellationToken);

        var noticeCount = 0;

        foreach (var assignment in dueAssignments)
        {
            var recipients = unfinishedByAssignment.GetValueOrDefault(assignment.Id) ?? [];

            foreach (var userId in recipients.Where(liveMemberIds.Contains))
            {
                await eventPublisher.PublishAssignmentDeadlineApproachingAsync(
                    new AssignmentDeadlineApproachingEvent(
                        assignment.Id, userId, assignment.Title, assignment.Deadline!.Value),
                    cancellationToken);

                noticeCount++;
            }

            noticeCount += await PublishDigestAsync(
                assignment,
                notStartedByAssignment.GetValueOrDefault(assignment.Id) ?? [],
                roster.AdministratorIds,
                displayNamesByUserId,
                cancellationToken);

            assignment.DeadlineNoticeSentAt ??= now;
        }

        await databaseContext.SaveChangesAsync(cancellationToken);
        await tenantScope.CommitAsync(cancellationToken);

        if (noticeCount > 0)
        {
            logger.LogInformation(
                "Published {NoticeCount} assignment deadline notice(s) across {AssignmentCount} assignment(s).",
                noticeCount, dueAssignments.Count);
        }

        return noticeCount;
    }

    /// <summary>
    /// Phase 40.26. The РОП's half of the notice: who has not started, and the button.
    ///
    /// <para>
    /// <b>Nobody has failed to start means no digest at all.</b> «Все молодцы» is the message that
    /// teaches a РОП the channel is filler, and a channel they have learned to ignore is the exact
    /// failure this block is written against — the assignment nobody does, the product that looks
    /// dead. The assignment is still stamped by the caller, so silence here costs one tick's work
    /// and no repetition.
    /// </para>
    ///
    /// <para>
    /// <b>Only <c>not_started</c>, although the sweep already knows who is under the threshold.</b>
    /// Somebody who tried four times and did not reach the bar needs coaching, and a push saying
    /// "you have not finished" is the product being obtuse at them; they are the most valuable row on
    /// 40.25's dashboard and they are deliberately not on this list. The roadmap asks for «список
    /// тех, кто не начал» and means it.
    /// </para>
    ///
    /// <para>
    /// Names are ordered ordinally rather than culture-aware, like the dashboard next door: the
    /// container's culture data is not something this service controls, and which five names a digest
    /// spells out must not depend on it.
    /// </para>
    /// </summary>
    private async Task<int> PublishDigestAsync(
        Assignment assignment,
        IReadOnlyList<Guid> notStartedUserIds,
        IReadOnlyList<Guid> administratorIds,
        IReadOnlyDictionary<Guid, string> displayNamesByUserId,
        CancellationToken cancellationToken)
    {
        if (notStartedUserIds.Count == 0 || administratorIds.Count == 0)
        {
            return 0;
        }

        var names = notStartedUserIds
            .Select(userId => displayNamesByUserId.GetValueOrDefault(userId))
            .Where(displayName => !string.IsNullOrWhiteSpace(displayName))
            .Select(displayName => displayName!)
            .OrderBy(displayName => displayName, StringComparer.OrdinalIgnoreCase)
            .Take(MaximumNamesInDigest)
            .ToList();

        var digestCount = 0;

        foreach (var administratorId in administratorIds)
        {
            await eventPublisher.PublishAssignmentDeadlineDigestAsync(
                new AssignmentDeadlineDigestEvent(
                    assignment.Id,
                    administratorId,
                    assignment.Title,
                    assignment.Deadline!.Value,
                    notStartedUserIds.Count,
                    names),
                cancellationToken);

            digestCount++;
        }

        return digestCount;
    }

    /// <summary>
    /// Names from <c>UserReplicas</c>, the platform-global projection of <c>user.updated</c>. An id
    /// with no replica row contributes to the count and not to the list — a digest that named
    /// somebody "unknown" would be worse than one that says "и ещё 3".
    /// </summary>
    private async Task<Dictionary<Guid, string>> ReadDisplayNamesAsync(
        IReadOnlyList<Guid> userIds,
        CancellationToken cancellationToken)
    {
        if (userIds.Count == 0)
        {
            return [];
        }

        var distinctUserIds = userIds.Distinct().ToList();

        return await databaseContext.UserReplicas
            .AsNoTracking()
            .Where(replica => distinctUserIds.Contains(replica.UserId))
            .ToDictionaryAsync(replica => replica.UserId, replica => replica.DisplayName, cancellationToken);
    }
}
