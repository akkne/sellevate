using Microsoft.Extensions.Options;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Notification.Common;
using Sellevate.Notification.Common.Constants;
using Sellevate.Notification.Features.Notifications.Emails;
using Sellevate.Notification.Features.Notifications.Models;
using Sellevate.Notification.Features.Notifications.Services.Abstract;
using Sellevate.Notification.Infrastructure.Configuration;

namespace Sellevate.Notification.Features.Notifications.Services.Implementation;

/// <summary>
/// This service turns an ambient tenant into an explicit one.
/// Every store call below passes <see cref="CurrentOrganizationId"/>, so the organization reaches
/// the Redis key through the type system rather than through a convention somebody has to remember.
/// </summary>
internal sealed class NotificationService : INotificationService
{
    private readonly INotificationStore _notificationStore;
    private readonly INotificationEmailDispatcher _emailDispatcher;
    private readonly ITenantContext _tenantContext;
    private readonly NotificationStorageConfiguration _storageConfiguration;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        INotificationStore notificationStore,
        INotificationEmailDispatcher emailDispatcher,
        ITenantContext tenantContext,
        IOptions<NotificationStorageConfiguration> storageConfiguration,
        ILogger<NotificationService> logger)
    {
        ArgumentNullException.ThrowIfNull(notificationStore);
        ArgumentNullException.ThrowIfNull(emailDispatcher);
        ArgumentNullException.ThrowIfNull(tenantContext);
        ArgumentNullException.ThrowIfNull(storageConfiguration);
        ArgumentNullException.ThrowIfNull(logger);

        _notificationStore = notificationStore;
        _emailDispatcher = emailDispatcher;
        _tenantContext = tenantContext;
        _storageConfiguration = storageConfiguration.Value;
        _logger = logger;
    }

    /// <summary>
    /// Raises when the tenant is unset. An inbox has no platform-global reading: system mode here
    /// would mean "every organization's notifications", which is the failure 40.14 is written to
    /// catch, so this service has no system-mode path at all.
    /// </summary>
    private Guid CurrentOrganizationId =>
        _tenantContext.OrganizationId ?? throw new InvalidOperationException(ErrorMessages.OrganizationContextNotSet);

    public async Task CreateAsync(CreateNotificationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Title);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Body);

        var organizationId = CurrentOrganizationId;

        if (!IsInboxTypeEnabled(request.NotificationType))
        {
            return;
        }

        if (request.RecipientUserId == Guid.Empty)
        {
            throw new ArgumentException("A notification requires a recipient.", nameof(request));
        }

        var sanitizedTitle = InputSanitizer.StripControlCharacters(request.Title);
        var sanitizedBody = InputSanitizer.StripControlCharacters(request.Body);
        var sanitizedActionUrl = InputSanitizer.SanitizeActionUrl(request.ActionUrl);

        var notification = new NotificationRecord
        {
            Id = Guid.NewGuid(),
            RecipientUserId = request.RecipientUserId,
            NotificationType = request.NotificationType,
            Title = sanitizedTitle,
            Body = sanitizedBody,
            InboxSubject = request.InboxSubject is { } subject ? InputSanitizer.StripControlCharacters(subject) : null,
            ActionUrl = sanitizedActionUrl,
            RelatedEntityId = request.RelatedEntityId,
            IsRead = false,
            DeliveryKey = request.DeliveryKey,
            CreatedAt = request.SentAt ?? DateTime.UtcNow,
            ReadAt = null
        };

        var applied = await _notificationStore.PrependAsync(
            organizationId,
            request.RecipientUserId,
            notification,
            _storageConfiguration.InboxCapacity,
            Retention,
            request.SendEmail,
            cancellationToken);
        if (!applied)
        {
            return;
        }

        _logger.LogInformation(
            "Stored {NotificationType} notification for recipient {RecipientUserId}",
            request.NotificationType, request.RecipientUserId);

        if (request.SendEmail)
        {
            await _emailDispatcher.DispatchAsync(
                new NotificationEmailRequest(notification.RecipientUserId, notification.NotificationType,
                    sanitizedTitle, sanitizedBody, sanitizedActionUrl, notification.DeliveryIdentity),
                cancellationToken);
        }
    }

    private bool IsInboxTypeEnabled(NotificationType type) => type switch
    {
        NotificationType.AchievementUnlocked or NotificationType.StreakMilestone =>
            _storageConfiguration.RewardsInboxEnabled,
        NotificationType.ChatMessageReceived => _storageConfiguration.ChatInboxEnabled,
        _ => true,
    };

    /// <summary>Only these personal notices follow the user into an active organization.</summary>
    private static bool IsPersonalNotice(NotificationRecord record) =>
        record.NotificationType is NotificationType.FriendRequestReceived or NotificationType.FriendRequestAccepted
            or NotificationType.ChatMessageReceived or NotificationType.UserWelcome;

    private async Task<List<(Guid Scope, NotificationRecord Record)>> ReadInboxAsync(Guid recipientUserId, CancellationToken cancellationToken)
    {
        var scope = CurrentOrganizationId;
        var current = await _notificationStore.GetAllAsync(scope, recipientUserId, cancellationToken);
        var inbox = current.Select(record => (Scope: scope, Record: record)).ToList();
        if (scope != recipientUserId)
        {
            var personal = await _notificationStore.GetAllAsync(recipientUserId, recipientUserId, cancellationToken);
            inbox.AddRange(personal.Where(IsPersonalNotice).Select(record => (recipientUserId, record)));
        }

        var conversations = new HashSet<string>();
        var senders = new HashSet<string>();
        var recent = new List<(Guid Scope, NotificationRecord Record)>();
        foreach (var item in inbox.Where(item => IsInboxTypeEnabled(item.Record.NotificationType)).OrderByDescending(item => item.Record.CreatedAt))
        {
            if (item.Record.NotificationType == NotificationType.ChatMessageReceived)
            {
                var firstFromSender = senders.Add(InboxBody(item.Record));
                var firstInChat = item.Record.RelatedEntityId is { } id ? conversations.Add(id) : firstFromSender;
                if (!firstInChat)
                {
                    continue;
                }
            }

            recent.Add(item);
        }

        return recent;
    }

    public async Task<IReadOnlyList<NotificationDto>> GetRecentAsync(
        Guid recipientUserId,
        int limit,
        bool includeRead,
        CancellationToken cancellationToken = default)
    {
        var notifications = await ReadInboxAsync(recipientUserId, cancellationToken);

        return notifications.Select(item => item.Record)
            .Where(notification => includeRead || !notification.IsRead)
            .Take(limit)
            .Select(MapToDto)
            .ToList();
    }

    public async Task<int> GetUnreadCountAsync(Guid recipientUserId, CancellationToken cancellationToken = default)
    {
        var notifications = await ReadInboxAsync(recipientUserId, cancellationToken);
        return notifications.Count(item => !item.Record.IsRead);
    }

    public async Task MarkAsReadAsync(
        Guid recipientUserId,
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        var inbox = await ReadInboxAsync(recipientUserId, cancellationToken);
        var (scope, target) = inbox.FirstOrDefault(item => item.Record.Id == notificationId);
        if (target is null)
        {
            throw new KeyNotFoundException(ErrorMessages.NotificationNotFound);
        }

        if (!target.IsRead)
        {
            var updated = target with { IsRead = true, ReadAt = DateTime.UtcNow };
            await _notificationStore.ReplaceAsync(scope, recipientUserId, updated, Retention, cancellationToken);
        }
    }

    public async Task DeleteAsync(Guid recipientUserId, Guid notificationId, CancellationToken cancellationToken = default)
    {
        var inbox = await ReadInboxAsync(recipientUserId, cancellationToken);
        var (scope, record) = inbox.FirstOrDefault(item => item.Record.Id == notificationId);
        if (record is not null)
        {
            await _notificationStore.DeleteAsync(scope, recipientUserId, notificationId, cancellationToken);
        }
    }

    public async Task MarkAllAsReadAsync(Guid recipientUserId, CancellationToken cancellationToken = default)
    {
        var scope = CurrentOrganizationId;
        await MarkScopeReadAsync(scope, recipientUserId, false, cancellationToken);
        if (scope != recipientUserId)
        {
            await MarkScopeReadAsync(recipientUserId, recipientUserId, true, cancellationToken);
        }
    }

    private async Task MarkScopeReadAsync(Guid scope, Guid recipientUserId, bool personalOnly, CancellationToken cancellationToken)
    {
        var records = await _notificationStore.GetAllAsync(scope, recipientUserId, cancellationToken);
        var now = DateTime.UtcNow;
        var updated = records
            .Where(record => !record.IsRead && IsInboxTypeEnabled(record.NotificationType) && (!personalOnly || IsPersonalNotice(record)))
            .Select(record => record with { IsRead = true, ReadAt = now })
            .ToList();
        await _notificationStore.ReplaceAllAsync(scope, recipientUserId, updated, Retention, cancellationToken);
    }

    private TimeSpan Retention => TimeSpan.FromDays(Math.Max(1, _storageConfiguration.RetentionDays));

    private static NotificationDto MapToDto(NotificationRecord notification) =>
        new(
            notification.Id,
            notification.NotificationType.ToString(),
            notification.Title,
            InboxBody(notification),
            notification.NotificationType == NotificationType.AssignmentIssued ? NotificationActionRoutes.Homework : notification.ActionUrl,
            notification.RelatedEntityId,
            notification.IsRead,
            notification.CreatedAt,
            notification.ReadAt);

    private static string InboxBody(NotificationRecord notification)
    {
        if (notification.InboxSubject is { } subject)
        {
            return subject;
        }

        var body = notification.Body;
        if (notification.NotificationType == NotificationType.ChatMessageReceived)
        {
            var separator = body.IndexOf(": ", StringComparison.Ordinal);
            return separator >= 0 ? body[..separator] : string.Empty;
        }

        if (notification.NotificationType == NotificationType.AssignmentIssued && body.StartsWith('«'))
        {
            var separator = body.IndexOf("» — ", StringComparison.Ordinal);
            if (separator > 0)
            {
                return body[1..separator];
            }
        }

        return body;
    }
}
