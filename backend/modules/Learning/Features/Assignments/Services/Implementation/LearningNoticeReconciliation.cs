using Microsoft.EntityFrameworkCore;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.Learning.Common.Constants;
using Sellevate.Learning.Eventing;
using Sellevate.Learning.Features.DialogReviews.Models;
using Sellevate.Learning.Infrastructure.Data;

namespace Sellevate.Learning.Features.Assignments.Services.Implementation;

/// <summary>
/// Rebuilds recent, still relevant inbox notices from their owners. No payloads are persisted.
/// Redis suppresses an existing notice by recipient, kind and assignment or note identifier.
/// </summary>
internal sealed class LearningNoticeReconciliation(
    LearningDbContext database,
    IIdentityDirectory members,
    IEventPublisher notifications)
{
    /// <summary>
    /// All reads are complete and the SQL connection is free before touching the inbox.
    /// </summary>
    public async Task ReconcileAsync(DateTime since, CancellationToken cancellationToken)
    {
        var organizationId = database.TenantContext.OrganizationId
            ?? throw new InvalidOperationException("Notice reconciliation requires an organization.");
        List<AssignmentIssuedEvent> issues;
        List<DialogReviewNote> notes;
        Dictionary<Guid, string> names;
        var now = DateTime.UtcNow;
        await using (await TenantTransactionScope.BeginReadAsync(database, cancellationToken))
        {
            issues = await (
                from row in database.AssignmentProgressRecords.AsNoTracking()
                join assignment in database.Assignments.AsNoTracking() on row.AssignmentId equals assignment.Id
                where row.OrganizationId == organizationId && assignment.OrganizationId == organizationId
                    && row.IssuedAt >= since && row.Status == AssignmentProgressStatuses.NotStarted
                    && assignment.Status == AssignmentStatuses.Active
                    && (assignment.Deadline == null || assignment.Deadline > now)
                select new AssignmentIssuedEvent(assignment.Id, row.UserId, assignment.Title, assignment.Goal,
                    assignment.Deadline, true)).ToListAsync(cancellationToken);

            notes = await database.DialogReviewNotes.AsNoTracking()
                .Where(note => note.OrganizationId == organizationId
                    && ((note.CreatedAt >= since && note.Status == DialogReviewStatuses.Open)
                        || (note.ResolvedAt >= since && note.Kind == DialogReviewKinds.ScoreDispute)))
                .ToListAsync(cancellationToken);
            if (issues.Count == 0 && notes.Count == 0)
            {
                return;
            }

            var subjects = notes.Where(note => note.Kind == DialogReviewKinds.ScoreDispute)
                .Select(note => note.SubjectUserId).Distinct().ToList();
            names = subjects.Count == 0 ? [] : await database.UserReplicas.AsNoTracking()
                .Where(user => subjects.Contains(user.UserId))
                .ToDictionaryAsync(user => user.UserId, user => user.DisplayName, cancellationToken);
        }

        var roster = await members.GetRosterAsync(cancellationToken);
        var active = roster.MemberIds.ToHashSet();
        foreach (var issue in issues.Where(issue => active.Contains(issue.UserId)))
        {
            await DeliverAsync(Topics.AssignmentIssued, issue);
        }

        foreach (var note in notes.Where(note => active.Contains(note.SubjectUserId)))
        {
            if (note.Kind == DialogReviewKinds.CoachingNote)
            {
                var first = note.Comment.Length == 0 ? note.MessageComments.FirstOrDefault() : null;
                await DeliverAsync(Topics.DialogReviewCommented,
                    new DialogReviewCommentedEvent(note.Id, note.SubjectUserId, note.SessionId,
                        first?.QuotedText ?? note.QuotedText, first?.Comment ?? note.Comment));
            }
            else if (note.Kind == DialogReviewKinds.ScoreDispute && note.Status == DialogReviewStatuses.Open)
            {
                foreach (var admin in roster.AdministratorIds.Where(id => id != note.AuthorUserId && active.Contains(id)))
                {
                    await DeliverAsync(Topics.DialogReviewDisputed,
                        new DialogReviewDisputedEvent(note.Id, admin, note.SubjectUserId,
                            names.GetValueOrDefault(note.SubjectUserId), note.SessionId, note.DisputedScore, note.Comment));
                }
            }
            else if (note.Kind == DialogReviewKinds.ScoreDispute && note.ResolvedAt >= since && active.Contains(note.AuthorUserId))
            {
                await DeliverAsync(Topics.DialogReviewResolved,
                    new DialogReviewResolvedEvent(note.Id, note.AuthorUserId, note.SessionId, note.Status,
                        note.DisputedScore, note.AdjustedScore, note.Resolution));
            }
        }

        Task DeliverAsync<T>(string type, T payload)
            => notifications.PublishAsync(type, payload,
                organizationId: organizationId, cancellationToken: cancellationToken);
    }
}
