using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.Social.Identity;
using Sellevate.Social.Infrastructure.Data;

namespace Sellevate.Social.Eventing;

/// <summary>Maintains display names and avatars within Identity's originating transaction.</summary>
internal sealed class UserReplicaHandler : LocalEventHandler
{
    protected override IReadOnlyCollection<string> Topics =>
    [
        BuildingBlocks.Eventing.Topics.UserRegistered,
        BuildingBlocks.Eventing.Topics.UserUpdated,
        BuildingBlocks.Eventing.Topics.UserDeleted,
    ];

    /// <summary>
    /// Identity users are cross-org identities with no organization column
    /// (docs/operations/tenancy.md §4.2), so this replica projection is platform-global by design.
    /// </summary>
    protected override bool RequiresOrganization => false;

    protected override async Task HandleAsync(EventEnvelope envelope, IServiceProvider scopedServices, CancellationToken cancellationToken)
    {
        var databaseContext = scopedServices.GetRequiredService<SocialDbContext>();

        switch (envelope.Type)
        {
            case BuildingBlocks.Eventing.Topics.UserRegistered:
                {
                    var payload = envelope.DataAs<UserRegisteredEvent>();
                    if (payload is null)
                    {
                        return;
                    }

                    var existing = await databaseContext.UserReplicas.FindAsync([payload.UserId], cancellationToken);
                    if (existing is null)
                    {
                        databaseContext.UserReplicas.Add(new UserReplica
                        {
                            UserId = payload.UserId,
                            Email = payload.Email,
                            DisplayName = payload.DisplayName,
                            AvatarKey = payload.AvatarKey,
                            UpdatedAt = DateTime.UtcNow,
                        });
                    }
                    else
                    {
                        existing.Email = payload.Email;
                        existing.DisplayName = payload.DisplayName;
                        existing.AvatarKey = payload.AvatarKey;
                        existing.UpdatedAt = DateTime.UtcNow;
                    }
                    break;
                }

            case BuildingBlocks.Eventing.Topics.UserUpdated:
                {
                    var payload = envelope.DataAs<UserUpdatedEvent>();
                    if (payload is null)
                    {
                        return;
                    }

                    var existing = await databaseContext.UserReplicas.FindAsync([payload.UserId], cancellationToken);
                    if (existing is not null)
                    {
                        existing.DisplayName = payload.DisplayName;
                        existing.AvatarKey = payload.AvatarKey;
                        existing.UpdatedAt = DateTime.UtcNow;
                    }
                    break;
                }

            case BuildingBlocks.Eventing.Topics.UserDeleted:
                {
                    var payload = envelope.DataAs<UserDeletedEvent>();
                    if (payload is null)
                    {
                        return;
                    }

                    var existing = await databaseContext.UserReplicas.FindAsync([payload.UserId], cancellationToken);
                    if (existing is not null)
                    {
                        databaseContext.UserReplicas.Remove(existing);
                    }
                    break;
                }
        }

        await databaseContext.SaveChangesAsync(cancellationToken);
    }
}
