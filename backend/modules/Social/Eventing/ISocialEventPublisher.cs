namespace Sellevate.Social.Eventing;

/// <summary>Raise SQL effects before saving. Notify on chat messages after MongoDB confirms the write.</summary>
public interface ISocialEventPublisher
{
    void RaiseFriendRequestReceived(FriendRequestReceivedEvent payload);
    void RaiseFriendRequestAccepted(FriendRequestAcceptedEvent payload);
    Task PublishChatMessageSentAsync(ChatMessageSentEvent payload, CancellationToken cancellationToken = default);
    Task PublishChatMessageReadAsync(ChatMessageReadEvent payload, CancellationToken cancellationToken = default);
    void RaiseDiscussReplyCreated(DiscussReplyCreatedEvent payload);
}
