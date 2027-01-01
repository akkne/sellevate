using Sellevate.Social.Eventing;

namespace Sellevate.Social.Tests.Helpers;

internal sealed class RecordingSocialEventPublisher : ISocialEventPublisher
{
    public List<FriendRequestReceivedEvent> FriendRequestReceivedEvents { get; } = [];
    public List<FriendRequestAcceptedEvent> FriendRequestAcceptedEvents { get; } = [];
    public List<ChatMessageSentEvent> ChatMessageSentEvents { get; } = [];
    public List<ChatMessageReadEvent> ChatMessageReadEvents { get; } = [];
    public List<DiscussReplyCreatedEvent> DiscussReplyCreatedEvents { get; } = [];

    public void RaiseFriendRequestReceived(FriendRequestReceivedEvent payload)
    {
        FriendRequestReceivedEvents.Add(payload);
    }

    public void RaiseFriendRequestAccepted(FriendRequestAcceptedEvent payload)
    {
        FriendRequestAcceptedEvents.Add(payload);
    }

    public Task PublishChatMessageSentAsync(ChatMessageSentEvent payload, CancellationToken cancellationToken = default)
    {
        ChatMessageSentEvents.Add(payload);
        return Task.CompletedTask;
    }

    public Task PublishChatMessageReadAsync(ChatMessageReadEvent payload, CancellationToken cancellationToken = default)
    {
        ChatMessageReadEvents.Add(payload);
        return Task.CompletedTask;
    }

    public void RaiseDiscussReplyCreated(DiscussReplyCreatedEvent payload)
    {
        DiscussReplyCreatedEvents.Add(payload);
    }
}
