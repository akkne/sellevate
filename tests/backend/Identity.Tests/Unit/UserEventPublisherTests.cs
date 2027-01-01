using FluentAssertions;
using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.Identity.Eventing;

namespace Sellevate.Identity.Tests.Unit;

[TestFixture]
public sealed class UserEventPublisherTests
{
    [Test]
    public async Task User_events_preserve_their_payloads_and_order_in_the_current_scope()
    {
        var events = Substitute.For<IModuleEvents>();
        var publisher = new UserEventPublisher(events);
        var userId = Guid.NewGuid();
        var registered = new UserRegisteredEvent(userId, "alice@example.test", "Alice", null);
        var updated = new UserUpdatedEvent(userId, "Alice Smith", null);
        var avatar = new UserAvatarChangedEvent(userId, "avatar/key");
        var deleted = new UserDeletedEvent(userId);

        await publisher.PublishRegisteredAsync(registered);
        await publisher.PublishUpdatedAsync(updated);
        await publisher.PublishAvatarChangedAsync(avatar);
        await publisher.PublishDeletedAsync(deleted);

        Received.InOrder(() =>
        {
            events.Raise(Topics.UserRegistered, registered);
            events.Raise(Topics.UserUpdated, updated);
            events.Raise(Topics.UserAvatarChanged, avatar);
            events.Raise(Topics.UserDeleted, deleted);
        });
        events.ReceivedCalls().Should().HaveCount(4);
    }

    [Test]
    public async Task Cancellation_does_not_leave_events_for_a_later_save()
    {
        var events = Substitute.For<IModuleEvents>();
        var publisher = new UserEventPublisher(events);
        var cancelled = new CancellationToken(canceled: true);
        var id = Guid.NewGuid();
        Func<Task>[] actions =
        [
            () => publisher.PublishRegisteredAsync(new UserRegisteredEvent(id, "a@b.com", "A", null), cancelled),
            () => publisher.PublishUpdatedAsync(new UserUpdatedEvent(id, "B", null), cancelled),
            () => publisher.PublishAvatarChangedAsync(new UserAvatarChangedEvent(id, null), cancelled),
            () => publisher.PublishDeletedAsync(new UserDeletedEvent(id), cancelled)
        ];

        foreach (var action in actions)
        {
            await action.Should().ThrowAsync<OperationCanceledException>();
        }

        events.ReceivedCalls().Should().BeEmpty();
    }
}
