using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Email.Abstract;
using Sellevate.BuildingBlocks.Email.Models;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Notification.Common.Constants;
using Sellevate.Notification.Features.Notifications.Emails.Delayed;
using Sellevate.Notification.Features.Notifications.Models;
using Sellevate.Notification.Features.Notifications.Services.Abstract;
using StackExchange.Redis;

namespace Sellevate.Notification.Features.Notifications.Emails;

/// <summary>
/// A failed lookup is safe to retry. Once sending has begun the provider may already have
/// accepted the message. Keep an unconfirmed receipt instead of blindly sending it again.
/// A disabled sender records a final skipped receipt. Re-enabling mail affects new actions only.
/// </summary>
internal sealed class NotificationEmailDispatcher(
    IServiceScopeFactory scopes,
    INotificationEmailRenderer renderer,
    IEmailSender sender,
    ITenantContext tenant,
    INotificationPreferencesStore preferences,
    IDelayedChatEmailScheduler scheduler,
    IConnectionMultiplexer connection,
    ILogger<NotificationEmailDispatcher> logger) : INotificationEmailDispatcher
{
    private const string BeginScript = """
        if redis.call('GET', KEYS[1]) ~= 'pending' then return 0 end
        redis.call('SET', KEYS[1], ARGV[1], 'KEEPTTL')
        return 1
        """;

    public async Task DispatchAsync(NotificationEmailRequest request, CancellationToken cancellationToken = default)
    {
        var organizationId = tenant.OrganizationId
            ?? throw new InvalidOperationException(ErrorMessages.OrganizationContextNotSet);
        if (request.Chat is { } chat && (chat.OrganizationId != organizationId
            || chat.RecipientUserId != request.Recipient || chat.DeliveryKey != request.DeliveryKey))
        {
            throw new InvalidOperationException("The unread-chat reminder does not belong to this recipient.");
        }

        var configured = sender.IsConfigured;
        var recipient = configured ? await ResolveRecipientAsync(request, organizationId, cancellationToken) : null;
        var eligible = !string.IsNullOrWhiteSpace(recipient?.Email);
        var content = eligible
            ? renderer.Render(new NotificationEmailContext(
                recipient!.DisplayName, request.Type, request.Title, request.Body, request.ActionUrl))
            : null;

        var database = connection.GetDatabase();
        var receipt = request.Chat is null
            ? RedisKeys.Delivery(organizationId, request.Recipient, (int)request.Type, request.DeliveryKey)
            : RedisKeys.ChatEmailReceipt(organizationId, request.Recipient, request.DeliveryKey);

        cancellationToken.ThrowIfCancellationRequested();
        var reserved = request.Chat is null
            ? (long)await database.ScriptEvaluateAsync(BeginScript,
                [(RedisKey)receipt], [eligible ? "unconfirmed" : "skipped"]) == 1
            : await scheduler.TryBeginAsync(request.Chat, eligible, cancellationToken);
        if (!configured && reserved)
        {
            logger.LogWarning("Email sender is not configured. Skipped {NotificationType} email", request.Type);
        }

        if (!reserved || recipient is null || content is null)
        {
            return;
        }

        try
        {
            await sender.SendEmailAsync(
                new EmailMessage(
                    recipient.Email,
                    string.IsNullOrWhiteSpace(recipient.DisplayName) ? recipient.Email : recipient.DisplayName,
                    content.Subject, content.HtmlBody, content.TextBody),
                cancellationToken);
            await database.StringSetAsync(receipt, "sent", keepTtl: true, when: When.Exists);
        }
        catch (Exception exception)
        {
            logger.LogError(
                "Unconfirmed {NotificationType} email ({FailureType}). Verify provider status before manual retry. Receipt {Receipt}",
                request.Type, exception.GetType().Name, receipt);
        }
    }

    /// <summary>A cached Redis profile may outlive deletion or revocation of a membership.</summary>
    private async Task<NotificationContact?> ResolveRecipientAsync(
        NotificationEmailRequest request, Guid organizationId, CancellationToken cancellationToken)
    {
        if (request.Type is NotificationType.AssignmentReminder or NotificationType.AssignmentDeadlineApproaching
            && (await preferences.GetAsync(request.Recipient, cancellationToken))?.ArePracticeRemindersEnabled == false)
        {
            return null;
        }

        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().EnterSystemMode();
        return await scope.ServiceProvider.GetRequiredService<IIdentityNotifications>()
            .FindAsync(request.Recipient, organizationId, cancellationToken);
    }
}
