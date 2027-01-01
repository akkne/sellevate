using Microsoft.EntityFrameworkCore;
using Npgsql;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.Learning.Common.Constants;
using Sellevate.Learning.Eventing;
using Sellevate.Learning.Features.Assignments.Models;
using Sellevate.Learning.Infrastructure.Data;

namespace Sellevate.Learning.Features.Assignments.Services.Implementation;

/// <summary>
/// A manual reminder cannot be inferred from the assignment itself. Record who requested it
/// and who was eligible. Delivery can then be resumed without adding recipients to a past request.
/// </summary>
internal sealed class AssignmentReminderService(
    LearningDbContext database,
    IIdentityDirectory members,
    IEventPublisher notifications,
    ILogger<AssignmentReminderService> logger)
{
    internal static readonly TimeSpan ReminderLifetime = TimeSpan.FromDays(1);

    private Guid OrganizationId => database.TenantContext.OrganizationId
        ?? throw new InvalidOperationException("An assignment reminder requires an organization.");

    /// <summary>
    /// Serialize simultaneous retries without holding a lock during Redis delivery.
    /// </summary>
    public async Task<AssignmentReminderResultDto?> RequestAsync(
        Guid assignmentId,
        Guid actorId,
        Guid requestId,
        string? scope,
        CancellationToken cancellationToken)
    {
        var requestedScope = string.IsNullOrWhiteSpace(scope) ? AssignmentReminderScopes.Unfinished : scope.Trim();
        if (!AssignmentReminderScopes.IsKnown(requestedScope) || actorId == Guid.Empty || requestId == Guid.Empty)
        {
            throw new AssignmentValidationException("Некорректные параметры напоминания.");
        }

        AssignmentReminderRequest request;
        await using (var write = await TenantTransactionScope.BeginWriteAsync(database, cancellationToken))
        {
            var assignments = database.Database.IsRelational()
                ? database.Assignments.FromSqlInterpolated(
                    $"""SELECT * FROM learning."Assignments" WHERE "Id" = {assignmentId} AND "OrganizationId" = {OrganizationId} FOR UPDATE""")
                : database.Assignments;
            var assignment = await assignments.AsNoTracking()
                .SingleOrDefaultAsync(row => row.Id == assignmentId && row.OrganizationId == OrganizationId, cancellationToken);
            if (assignment is null)
            {
                return null;
            }

            var existing = await database.AssignmentReminderRequests.SingleOrDefaultAsync(
                row => row.OrganizationId == OrganizationId && row.RequestId == requestId, cancellationToken);
            if (existing is not null)
            {
                if (existing.AssignmentId != assignmentId || existing.RequestedBy != actorId || existing.Scope != requestedScope)
                {
                    throw KeyConflict();
                }

                request = existing;
            }
            else
            {
                if (assignment.Status != AssignmentStatuses.Active)
                {
                    throw new AssignmentValidationException("Напомнить можно только об активном назначении.");
                }

                var recipients = await EligibleRecipientsAsync(assignmentId, requestedScope, cancellationToken);
                var now = DateTime.UtcNow;
                request = new AssignmentReminderRequest
                {
                    OrganizationId = OrganizationId,
                    RequestId = requestId,
                    AssignmentId = assignmentId,
                    RequestedBy = actorId,
                    Scope = requestedScope,
                    RecipientIds = recipients,
                    RequestedAt = now,
                    ProcessedAt = recipients.Length == 0 ? now : null,
                };
                database.AssignmentReminderRequests.Add(request);
                try
                {
                    await database.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException exception) when (exception.InnerException is PostgresException
                { SqlState: PostgresErrorCodes.UniqueViolation })
                {
                    throw KeyConflict();
                }
            }

            await write.CommitAsync(cancellationToken);
        }

        if (request.ProcessedAt is null)
        {
            await ProcessAsync(request, cancellationToken);
        }

        return new AssignmentReminderResultDto(request.RecipientIds.Length, request.Scope);
    }

    public async Task ResumeAsync(CancellationToken cancellationToken)
    {
        List<AssignmentReminderRequest> requests;
        await using (await TenantTransactionScope.BeginReadAsync(database, cancellationToken))
        {
            requests = await database.AssignmentReminderRequests
                .Where(row => row.OrganizationId == OrganizationId && row.ProcessedAt == null)
                .OrderBy(row => row.RequestedAt)
                .ToListAsync(cancellationToken);
        }

        foreach (var request in requests)
        {
            await ProcessAsync(request, cancellationToken);
        }
    }

    /// <summary>
    /// The assignment sweep reloads the durable request. Notifications deduplicate by organization,
    /// request and recipient, including a failure after partial delivery.
    /// </summary>
    private async Task ProcessAsync(AssignmentReminderRequest request, CancellationToken cancellationToken)
    {
        try
        {
            if (request.RequestedAt > DateTime.UtcNow - ReminderLifetime)
            {
                await NotifyActiveRecipientsAsync(request, cancellationToken);
            }
            else
            {
                logger.LogWarning("Assignment reminder {RequestId} expired before delivery", request.RequestId);
            }

            await using var write = await TenantTransactionScope.BeginWriteAsync(database, cancellationToken);
            request.ProcessedAt = DateTime.UtcNow;
            await database.SaveChangesAsync(cancellationToken);
            await write.CommitAsync(cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "Assignment reminder {RequestId} needs reconciliation", request.RequestId);
            database.Entry(request).State = EntityState.Detached;
        }
    }

    private async Task NotifyActiveRecipientsAsync(AssignmentReminderRequest request, CancellationToken cancellationToken)
    {
        Assignment? assignment;
        Guid[] eligible;
        await using (await TenantTransactionScope.BeginReadAsync(database, cancellationToken))
        {
            assignment = await database.Assignments.AsNoTracking().SingleOrDefaultAsync(
                row => row.OrganizationId == OrganizationId && row.Id == request.AssignmentId
                    && row.Status == AssignmentStatuses.Active, cancellationToken);
            if (assignment is null)
            {
                return;
            }

            eligible = await EligibleRecipientsAsync(request.AssignmentId, request.Scope, cancellationToken);
        }

        foreach (var userId in request.RecipientIds.Intersect(eligible))
        {
            var reminder = new AssignmentReminderEvent(assignment.Id, userId, assignment.Title, assignment.Deadline,
                request.RequestedAt, request.RequestId);
            await notifications.PublishAsync(Topics.AssignmentReminder, reminder,
                organizationId: OrganizationId, cancellationToken: cancellationToken);
        }
    }

    private async Task<Guid[]> EligibleRecipientsAsync(Guid assignmentId, string scope, CancellationToken cancellationToken)
    {
        var unfinished = await database.AssignmentProgressRecords.AsNoTracking()
            .Where(record => record.OrganizationId == OrganizationId && record.AssignmentId == assignmentId
                && record.Status != AssignmentProgressStatuses.Completed
                && (scope != AssignmentReminderScopes.NotStarted || record.Status == AssignmentProgressStatuses.NotStarted))
            .Select(record => record.UserId)
            .ToListAsync(cancellationToken);

        try
        {
            var roster = await members.GetRosterAsync(cancellationToken);
            return unfinished.Intersect(roster.MemberIds).ToArray();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new AssignmentAudienceUnavailableException(
                "Не удалось проверить состав организации. Повторите попытку позже.", exception);
        }
    }

    private static AssignmentValidationException KeyConflict()
        => new("С этим ключом уже зарегистрирован другой запрос напоминания.");
}
