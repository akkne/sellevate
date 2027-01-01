using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Social.Eventing;
using Sellevate.Social.Features.Chat.Models;
using Sellevate.Social.Features.Chat.Services.Abstract;
using Sellevate.Social.Features.Chat.Services.Implementation;
using Sellevate.Social.Features.Friends.Models;
using Sellevate.Social.Features.Friends.Services.Abstract;
using Sellevate.Social.Infrastructure.Configuration;
using Sellevate.Social.Infrastructure.Data;
using Sellevate.Social.Infrastructure.Identity;
using Sellevate.Social.Tests.Helpers;

namespace Sellevate.Social.Tests.Integration;

public partial class SocialTenantIsolationIntegrationTests
{
    [Test]
    public async Task Personal_friends_use_separate_sql_and_mongo_scopes_without_changing_the_company_roster()
    {
        SkipIfPostgresIsNotReachable();
        SkipIfMongoIsNotReachable();
        var user = Guid.NewGuid();
        var friend = Guid.NewGuid();
        var company = Guid.NewGuid();
        var directory = Substitute.For<IIdentityDirectory>();
        directory.FindFriendsAsync(user, "@person", friend, default, false, false).Returns(Array.Empty<IdentityPerson>());
        directory.FindFriendsAsync(user, "@person", friend, default, true, false)
            .Returns(new[] { new IdentityPerson(friend, "Личный друг", "person") });
        directory.GetRosterAsync().Returns(new IdentityRoster([user, friend], [user]));
        var notifications = new SocialNotificationProbe();
        await using var provider = ModuleProvider(directory, notifications);
        await using var scope = provider.CreateAsyncScope();
        var request = scope.ServiceProvider;
        var accessor = request.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = FriendEndpoint(user, company);
        try
        {
            request.GetRequiredService<TenantContext>().SetOrganization(company);
            var workspace = request.GetRequiredService<PersonalWorkspace>();
            var friendship = await request.GetRequiredService<IFriendService>().SendFriendRequestAsync(user, friend, nickname: "@person");

            friendship.OrganizationId.Should().Be(PersonalFriendScopeAttribute.PartitionId);
            notifications.Received.Should().ContainSingle().Which.OrganizationId.Should().Be(friend);
            workspace.Get<ITenantContext>().OrganizationId.Should().Be(company);
            request.GetRequiredService<ITenantContext>().OrganizationId.Should().Be(company);
            (await ReadFriendshipCountAsync(company)).Should().Be(0);
            var personal = workspace.Get<SocialDbContext>();
            await using (var transaction = await personal.Database.BeginTransactionAsync())
            {
                (await personal.Friendships.AsNoTracking().SingleAsync(record => record.Id == friendship.Id))
                    .Status.Should().Be(FriendshipStatus.Pending);
                await transaction.CommitAsync();
            }

            var participants = new[] { user, friend }.Order().ToArray();
            var personalChat = await workspace.Get<IChatConversationRepository>().OpenAsync(participants);
            var teamChat = await request.GetRequiredService<IChatService>().GetOrCreateTeamConversationAsync(user, friend, default);
            personalChat.Id.Should().NotBe(teamChat.ConversationId);
            personalChat.OrganizationId.Should().Be(PersonalFriendScopeAttribute.PartitionId);
            var sent = await request.GetRequiredService<IChatService>().SendMessageAsync(user, personalChat.Id, "Личное сообщение");
            var envelope = notifications.Received.Single(item => item.Type == Topics.ChatMessageSent);
            envelope.OrganizationId.Should().Be(friend);
            envelope.DataAs<ChatMessageSentEvent>()!.MessageId.Should().Be(sent.Id);
            var teamMessages = await request.GetRequiredService<IChatService>().GetMessagesAsync(user, teamChat.ConversationId);
            teamMessages.Should().BeEmpty();

            var storage = request.GetRequiredService<IOptions<S3Configuration>>().Value;
            storage.Bucket.Should().Be("social-files");
            var client = request.GetRequiredService<IMongoClient>();
            request.GetServices<IMongoClient>().Should().ContainSingle().Which.Should().BeSameAs(client);
            await directory.Received(1).GetRosterAsync();
        }
        finally
        {
            accessor.HttpContext = null;
        }
    }

    [Test]
    public async Task Rolled_back_friendships_never_reach_the_notifier()
    {
        SkipIfPostgresIsNotReachable();
        var notifications = new SocialNotificationProbe();
        await using var provider = ModuleProvider(Substitute.For<IIdentityDirectory>(), notifications);
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().SetOrganization(Guid.NewGuid());
        var database = services.GetRequiredService<SocialDbContext>();
        await using var transaction = await database.Database.BeginTransactionAsync();
        var friendship = new Friendship { Id = Guid.NewGuid(), RequesterId = Guid.NewGuid(), AddresseeId = Guid.NewGuid() };
        database.Friendships.Add(friendship);
        services.GetRequiredService<ISocialEventPublisher>().RaiseFriendRequestReceived(
            new FriendRequestReceivedEvent(friendship.AddresseeId, "Участник", friendship.RequesterId, friendship.Id));
        await database.SaveChangesAsync();
        notifications.Received.Should().BeEmpty();
        await transaction.RollbackAsync();
        notifications.Received.Should().BeEmpty();
    }

    [Test]
    public async Task User_registration_updates_the_replica_in_the_shared_database()
    {
        SkipIfPostgresIsNotReachable();
        await using var provider = ModuleProvider(Substitute.For<IIdentityDirectory>(), new SocialNotificationProbe());
        await using var scope = provider.CreateAsyncScope();
        var userId = Guid.NewGuid();
        var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();
        await publisher.PublishAsync(Topics.UserRegistered,
            new UserRegisteredEvent(userId, "module@example.test", "Мария", "legacy-key"));
        await using var database = CreateApplicationContext(OrganizationAId);
        var replica = await database.UserReplicas.AsNoTracking().SingleAsync(row => row.UserId == userId);
        replica.DisplayName.Should().Be("Мария");
        replica.AvatarKey.Should().Be("legacy-key");
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_saved_message_survives_notification_failure_and_reconciles_once_without_replaying_history(bool senderFirst)
    {
        SkipIfMongoIsNotReachable();
        var tenant = Guid.NewGuid();
        var sender = senderFirst ? FirstUserId : SecondUserId;
        var recipient = senderFirst ? SecondUserId : FirstUserId;
        var repository = CreateConversationRepository(tenant);
        var chat = await repository.OpenAsync(new[] { sender, recipient }.Order().ToArray());
        await repository.AppendMessageAsync(chat.Id, sender, new ChatMessage { SenderId = sender, Content = "Прежнее сообщение" });
        await repository.AppendMessageAsync(chat.Id, sender, new ChatMessage { SenderId = sender, Content = "Другое сообщение" });

        await using var database = TestSocialDatabaseFactory.CreateInMemory(tenant);
        var failing = Substitute.For<ISocialEventPublisher>();
        failing.PublishChatMessageSentAsync(Arg.Any<ChatMessageSentEvent>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new IOException("Temporary notification failure")));
        var originalService = ChatServiceFor(repository, database, failing, tenant);
        var saved = await originalService.SendMessageAsync(sender, chat.Id, "Новое сообщение");
        var beforeRetry = await repository.FindForParticipantAsync(chat.Id, sender);
        beforeRetry!.Messages.Single(message => message.Id == saved.Id).NotificationPending.Should().BeTrue();
        beforeRetry.Messages.Should().HaveCount(3);

        var restored = new RecordingSocialEventPublisher();
        var service = ChatServiceFor(repository, database, restored, tenant);
        (await service.GetMessagesAsync(recipient, chat.Id)).Should().HaveCount(3);
        (await service.GetConversationListAsync(sender)).Should().ContainSingle();
        var notification = restored.ChatMessageSentEvents.Should().ContainSingle().Which;
        notification.MessageId.Should().Be(saved.Id);
        notification.SentAt.Should().BeCloseTo(saved.SentAt, TimeSpan.FromMilliseconds(1));
        notification.ChatId.Should().Be(chat.Id);
        notification.RecipientId.Should().Be(recipient);
        var persisted = await repository.FindForParticipantAsync(chat.Id, recipient);
        persisted!.Messages.Should().OnlyContain(message => !message.NotificationPending);
    }

    [Test]
    public async Task A_read_watermark_suppresses_old_message_notifications_and_recovers_after_a_failure()
    {
        SkipIfMongoIsNotReachable();
        var tenant = Guid.NewGuid();
        var sender = FirstUserId;
        var recipient = SecondUserId;
        var repository = CreateConversationRepository(tenant);
        var chat = await repository.OpenAsync(new[] { sender, recipient }.Order().ToArray());
        await repository.AppendMessageAsync(chat.Id, sender, new ChatMessage
        {
            SenderId = sender,
            Content = "Прочитано",
            SentAt = DateTime.UtcNow.AddMinutes(-1),
            NotificationPending = true,
        });

        await using var database = TestSocialDatabaseFactory.CreateInMemory(tenant);
        var failing = Substitute.For<ISocialEventPublisher>();
        failing.PublishChatMessageReadAsync(Arg.Any<ChatMessageReadEvent>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new IOException("Temporary notification failure")));
        await ChatServiceFor(repository, database, failing, tenant).MarkConversationReadAsync(recipient, chat.Id);
        var pending = await repository.FindForParticipantAsync(chat.Id, sender);
        var readAt = pending!.LastReadAt[recipient.ToString()];
        pending.PendingReadAt![recipient.ToString()].Should().Be(readAt);
        await repository.ConfirmReadNotificationAsync(chat.Id, recipient, readAt.AddSeconds(-1), default);

        var restored = new RecordingSocialEventPublisher();
        var service = ChatServiceFor(repository, database, restored, tenant);
        await service.GetMessagesAsync(recipient, chat.Id);
        await service.GetMessagesAsync(recipient, chat.Id);
        restored.ChatMessageSentEvents.Should().BeEmpty();
        var receipt = restored.ChatMessageReadEvents.Should().ContainSingle().Which;
        receipt.ChatId.Should().Be(chat.Id);
        receipt.ReaderUserId.Should().Be(recipient);
        receipt.ReadAt.Should().Be(readAt);
        var persisted = await repository.FindForParticipantAsync(chat.Id, recipient);
        persisted!.Messages.Should().OnlyContain(message => !message.NotificationPending);
        persisted.PendingReadAt.Should().BeNullOrEmpty();
    }

    private static ChatService ChatServiceFor(
        IChatConversationRepository repository, SocialDbContext database, ISocialEventPublisher publisher, Guid tenant)
        => new(repository, database, TestSocialDatabaseFactory.ChatNotifications(repository, database, publisher, tenant, FirstUserId, SecondUserId),
            Substitute.For<ITeamChatAccess>());

    private static ServiceProvider ModuleProvider(IIdentityDirectory directory, SocialNotificationProbe notifications,
        IIdentityNotifications? contacts = null, DateTime? activated = null)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = LocalSocialStoreTestSettings.ApplicationRoleConnectionString(),
            ["ConnectionStrings:PostgresSystem"] = LocalSocialStoreTestSettings.AdminConnectionString(LocalSocialStoreTestSettings.TestDatabaseName),
            ["Mongo:DatabaseName"] = LocalSocialStoreTestSettings.MongoDatabaseName,
            ["Storage:Social:Bucket"] = "social-files",
            ["Storage:Avatars:Bucket"] = "avatars",
        }).Build();

        var services = new ServiceCollection();
        var activation = Substitute.For<IMonolithActivation>();
        activation.SinceUtc.Returns(activated ?? DateTime.UnixEpoch);
        services.AddSingleton(activation);
        if (contacts is not null)
        {
            services.AddSingleton(contacts);
        }

        return services.AddHttpContextAccessor().AddSellevateTenancy().AddSellevateEventing(config)
            .AddSingleton<IMongoClient>(_ => new MongoClient(LocalSocialStoreTestSettings.MongoConnectionString()))
            .AddSingleton(directory).AddSingleton<LocalEventHandler>(notifications)
            .AddSocialModule(config, runWorkers: activated.HasValue)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    private static DefaultHttpContext FriendEndpoint(Guid user, Guid company)
    {
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, user.ToString()), new Claim("org_id", company.ToString()),
            ], "Bearer")),
        };
        context.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new PersonalFriendScopeAttribute()), "friends"));
        return context;
    }

    private sealed class SocialNotificationProbe : LocalEventHandler
    {
        protected override bool AfterCommit => true;
        protected override IReadOnlyCollection<string> Topics =>
        [
            BuildingBlocks.Eventing.Topics.FriendRequestReceived,
            BuildingBlocks.Eventing.Topics.FriendRequestAccepted,
            BuildingBlocks.Eventing.Topics.DiscussReplyCreated,
            BuildingBlocks.Eventing.Topics.ChatMessageSent,
            BuildingBlocks.Eventing.Topics.ChatMessageRead,
        ];

        public List<EventEnvelope> Received { get; } = [];
        public int FailuresRemaining { get; set; }

        protected override Task HandleAsync(EventEnvelope envelope, IServiceProvider scopedServices, CancellationToken cancellationToken)
        {
            if (FailuresRemaining > 0)
            {
                FailuresRemaining--;
                throw new IOException("Temporary notification failure");
            }

            Received.Add(envelope);
            return Task.CompletedTask;
        }
    }
}
