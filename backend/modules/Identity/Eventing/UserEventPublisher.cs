using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;

namespace Sellevate.Identity.Eventing;

internal sealed class UserEventPublisher(IModuleEvents events) : IUserEventPublisher
{
    public Task PublishRegisteredAsync(UserRegisteredEvent payload, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        events.Raise(Topics.UserRegistered, payload);
        return Task.CompletedTask;
    }

    public Task PublishUpdatedAsync(UserUpdatedEvent payload, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        events.Raise(Topics.UserUpdated, payload);
        return Task.CompletedTask;
    }

    public Task PublishDeletedAsync(UserDeletedEvent payload, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        events.Raise(Topics.UserDeleted, payload);
        return Task.CompletedTask;
    }

    public Task PublishAvatarChangedAsync(UserAvatarChangedEvent payload, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        events.Raise(Topics.UserAvatarChanged, payload);
        return Task.CompletedTask;
    }
}
