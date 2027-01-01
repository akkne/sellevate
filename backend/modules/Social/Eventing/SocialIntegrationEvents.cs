using Sellevate.BuildingBlocks.Messaging;

namespace Sellevate.Social.Eventing;

public sealed record FriendRequestReceivedEvent(
    Guid RecipientId,
    string RequesterName,
    Guid? RequesterId,
    Guid? FriendshipId,
    DateTime? RequestedAt = null) : IPersonalNotification;

public sealed record FriendRequestAcceptedEvent(
    Guid RecipientId,
    string AccepterName,
    Guid? AccepterId,
    Guid? FriendshipId = null,
    DateTime? AcceptedAt = null) : IPersonalNotification;

public sealed record ChatMessageSentEvent(
    Guid RecipientId,
    string SenderName,
    string Preview,
    Guid? ConversationId,
    string? ChatId = null,
    string? MessageId = null,
    DateTime? SentAt = null) : IPersonalNotification;

public sealed record ChatMessageReadEvent(
    Guid ReaderUserId,
    Guid? ConversationId,
    DateTime ReadAt,
    string? ChatId = null) : IPersonalNotification
{
    Guid IPersonalNotification.RecipientId => ReaderUserId;
}

public sealed record DiscussReplyCreatedEvent(
    Guid RecipientId,
    Guid ReplyAuthorId,
    string ReplyAuthorName,
    Guid ThreadId,
    string ThreadTitle,
    Guid ReplyId,
    string Preview);

public sealed record UserRegisteredEvent(Guid UserId, string Email, string DisplayName, string? AvatarKey);

public sealed record UserUpdatedEvent(Guid UserId, string DisplayName, string? AvatarKey);

public sealed record UserDeletedEvent(Guid UserId);
