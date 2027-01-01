using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Social.Infrastructure.Identity;

namespace Sellevate.Social.Eventing;

/// <summary>Routes personal notifications to the recipient’s own inbox and team notifications to their organization.</summary>
internal sealed class SocialEventPublisher(
    IEventPublisher eventPublisher,
    IModuleEvents events,
    [FromKeyedServices(PersonalFriendScopeAttribute.StorageKey)] ITenantContext tenantContext) : ISocialEventPublisher
{
    public void RaiseFriendRequestReceived(FriendRequestReceivedEvent payload) =>
        events.Raise(Topics.FriendRequestReceived, payload, NotificationScope(payload.RecipientId));

    public void RaiseFriendRequestAccepted(FriendRequestAcceptedEvent payload) =>
        events.Raise(Topics.FriendRequestAccepted, payload, NotificationScope(payload.RecipientId));

    public Task PublishChatMessageSentAsync(ChatMessageSentEvent payload, CancellationToken cancellationToken = default) =>
        eventPublisher.PublishAsync(
            Topics.ChatMessageSent, payload,
            organizationId: NotificationScope(payload.RecipientId), cancellationToken: cancellationToken);

    public Task PublishChatMessageReadAsync(ChatMessageReadEvent payload, CancellationToken cancellationToken = default) =>
        eventPublisher.PublishAsync(
            Topics.ChatMessageRead, payload,
            organizationId: NotificationScope(payload.ReaderUserId), cancellationToken: cancellationToken);

    public void RaiseDiscussReplyCreated(DiscussReplyCreatedEvent payload) =>
        events.Raise(Topics.DiscussReplyCreated, payload, RequireOrganizationId());

    internal static Guid Inbox(Guid partition, Guid recipientId)
        => partition == PersonalFriendScopeAttribute.PartitionId ? recipientId : partition;

    private Guid NotificationScope(Guid recipientId) => Inbox(RequireOrganizationId(), recipientId);

    private Guid RequireOrganizationId()
        => tenantContext.OrganizationId
            ?? throw new InvalidOperationException("Organization context is not set.");
}
