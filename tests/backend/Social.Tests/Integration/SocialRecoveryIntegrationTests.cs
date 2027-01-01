using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MongoDB.Bson;
using MongoDB.Driver;
using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Contracts.Social;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Social.Eventing;
using Sellevate.Social.Features.Chat.Models;
using Sellevate.Social.Features.Chat.Services.Implementation;
using Sellevate.Social.Features.Discuss.Models;
using Sellevate.Social.Features.Friends.Models;
using Sellevate.Social.Features.Friends.Services.Abstract;
using Sellevate.Social.Infrastructure.Identity;
using Sellevate.Social.Tests.Helpers;

namespace Sellevate.Social.Tests.Integration;

public partial class SocialTenantIsolationIntegrationTests
{
    /// <summary>
    /// Raw BSON from the previous Social serializer (MongoDB.Driver 3.4.0). The embedded message
    /// uses a string _id. Reconcile inside its original time window so age cannot hide a replay.
    /// </summary>
    [Test]
    public async Task A_previous_release_personal_chat_preserves_the_original_message_without_replaying_notifications()
    {
        SkipIfMongoIsNotReachable();
        var original = BsonDocument.Parse("""
            {
              "_id": ObjectId("617115cb020405a8abcdef02"),
              "organizationId": "00000000-0000-8000-8000-000000000001",
              "participantIds": [UUID("9a49d97c-f2c6-4e7e-9f74-832e9aaf76ee"), UUID("531a64df-e049-49fd-b61e-48f4673f4778")],
              "messages": [{
                "_id": "617115cb020405a8abcdef03",
                "senderId": "531a64df-e049-49fd-b61e-48f4673f4778",
                "content": "Старое сообщение",
                "sentAt": ISODate("2026-12-20T14:12:49Z")
              }],
              "lastMessageAt": ISODate("2026-12-20T14:12:49Z"),
              "lastReadAt": {},
              "createdAt": ISODate("2026-12-20T14:12:49Z")
            }
            """);
        var collection = CreateMongoContext().Database.GetCollection<BsonDocument>("chat_conversations");
        await collection.InsertOneAsync(original);
        const string chatId = "617115cb020405a8abcdef02";
        var reader = Guid.Parse("9a49d97c-f2c6-4e7e-9f74-832e9aaf76ee");
        var sender = Guid.Parse("531a64df-e049-49fd-b61e-48f4673f4778");
        var sentAt = new DateTime(2026, 12, 20, 14, 12, 49, DateTimeKind.Utc);
        var probe = new SocialNotificationProbe();
        await using var provider = ModuleProvider(Substitute.For<IIdentityDirectory>(), probe,
            Contacts((reader, reader), (sender, sender)), sentAt.AddHours(-1));
        await using var request = provider.CreateAsyncScope();
        request.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(PersonalFriendScopeAttribute.PartitionId);
        var service = request.ServiceProvider.GetRequiredService<ChatService>();
        var message = (await service.GetMessagesAsync(reader, chatId)).Should().ContainSingle().Which;
        message.Should().Be(new ChatMessageDto("617115cb020405a8abcdef03", sender, "Старое сообщение", sentAt, false));
        var unauthorized = async () => await service.GetMessagesAsync(Guid.NewGuid(), chatId);
        await unauthorized.Should().ThrowAsync<KeyNotFoundException>();
        (await CreateConversationRepository(OrganizationAId).FindForParticipantAsync(chatId, reader)).Should().BeNull();

        await using var system = provider.CreateAsyncScope();
        system.ServiceProvider.GetRequiredService<TenantContext>().EnterSystemMode();
        await system.ServiceProvider.GetRequiredService<SocialNotificationRecovery>()
            .RecoverChatsAsync(sentAt.AddHours(-1), sentAt.AddHours(1), default);
        probe.Received.Should().BeEmpty();
        var persisted = await collection.Find(Builders<BsonDocument>.Filter.Eq("_id", original["_id"])).SingleAsync();
        persisted.ToBson().Should().Equal(original.ToBson());
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_delayed_email_verifies_the_receiving_scope_and_the_exact_unread_message(bool personal)
    {
        SkipIfMongoIsNotReachable();
        var sender = Guid.NewGuid();
        var recipient = Guid.NewGuid();
        var partition = personal ? PersonalFriendScopeAttribute.PartitionId : Guid.NewGuid();
        var repository = CreateConversationRepository(partition);
        var chat = await repository.OpenAsync(new[] { sender, recipient }.Order().ToArray());
        var message = new ChatMessage { SenderId = sender, SentAt = DateTime.UtcNow.AddSeconds(-20), Content = "Проверка" };
        await repository.AppendMessageAsync(chat.Id, sender, message);
        var inbox = personal ? recipient : partition;
        var state = (IChatReadState)CreateConversationRepository(inbox);
        (await state.IsUnreadAsync(recipient, chat.Id, message.SentAt, default)).Should().BeTrue();
        (await state.IsUnreadAsync(sender, chat.Id, message.SentAt, default)).Should().BeFalse();
        (await state.IsUnreadAsync(Guid.NewGuid(), chat.Id, message.SentAt, default)).Should().BeFalse();
        (await state.IsUnreadAsync(recipient, chat.Id, message.SentAt.AddMilliseconds(1), default)).Should().BeFalse();
        (await state.IsUnreadAsync(recipient, "invalid", message.SentAt, default)).Should().BeFalse();
        (await state.IsUnreadAsync(recipient, chat.Id, DateTime.SpecifyKind(message.SentAt, DateTimeKind.Unspecified), default))
            .Should().BeFalse();
        if (personal)
        {
            (await ((IChatReadState)repository).IsUnreadAsync(recipient, chat.Id, message.SentAt, default)).Should().BeFalse();
        }

        var other = (IChatReadState)CreateConversationRepository(Guid.NewGuid());
        (await other.IsUnreadAsync(recipient, chat.Id, message.SentAt, default)).Should().BeFalse();

        await repository.SetReadWatermarkAsync(chat.Id, recipient, message.SentAt);
        (await state.IsUnreadAsync(recipient, chat.Id, message.SentAt, default)).Should().BeFalse();
        await repository.ConfirmReadNotificationAsync(chat.Id, recipient, message.SentAt, default);
    }

    [Test]
    public async Task A_request_cannot_enumerate_recovery_keys_or_invoke_the_system_sweep()
    {
        var probe = new SocialNotificationProbe();
        await using var provider = ModuleProvider(Substitute.For<IIdentityDirectory>(), probe);
        provider.GetServices<IHostedService>().OfType<SocialNotificationRecoveryService>().Should().BeEmpty();

        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(Guid.NewGuid());
        var repository = scope.ServiceProvider.GetRequiredService<ChatConversationRepository>();
        var scan = async () => await repository.FindPendingAsync(DateTime.UtcNow.AddDays(-1), DateTime.UtcNow, null, 10, default);
        await scan.Should().ThrowAsync<UnauthorizedAccessException>();
        scope.ServiceProvider.GetService<SocialNotificationRecovery>().Should().BeNull();
    }

    [Test]
    public async Task Worker_recovers_chat_receipts_and_unread_messages_without_an_open_browser()
    {
        SkipIfMongoIsNotReachable();
        SkipIfPostgresIsNotReachable();
        var now = DateTime.UtcNow;
        var sender = Guid.NewGuid();
        var recipient = Guid.NewGuid();
        var repository = CreateConversationRepository(PersonalFriendScopeAttribute.PartitionId);
        var chat = await repository.OpenAsync(new[] { sender, recipient }.Order().ToArray());
        var unread = new ChatMessage
        {
            SenderId = sender,
            Content = "Не прочитано",
            SentAt = now.AddMinutes(-2),
            NotificationPending = true,
        };
        var read = new ChatMessage
        {
            SenderId = sender,
            Content = "Уже прочитано",
            SentAt = now.AddMinutes(-10),
            NotificationPending = true,
        };
        await repository.AppendMessageAsync(chat.Id, sender, read);
        await repository.AppendMessageAsync(chat.Id, sender, unread);
        await repository.SetReadWatermarkAsync(chat.Id, recipient, now.AddMinutes(-5));

        var probe = new SocialNotificationProbe();
        var contacts = Contacts((sender, sender), (recipient, recipient));
        await using var provider = ModuleProvider(Substitute.For<IIdentityDirectory>(), probe, contacts, now.AddHours(-1));
        var worker = provider.GetServices<IHostedService>().OfType<SocialNotificationRecoveryService>().Single();
        await worker.RecoverAsync(now, default);
        await worker.RecoverAsync(now.AddMinutes(2), default);

        var messages = probe.Received.Where(envelope => envelope.OrganizationId == recipient).ToArray();
        messages.Select(item => item.Type).Should().Equal(Topics.ChatMessageRead, Topics.ChatMessageSent);
        messages[0].DataAs<ChatMessageReadEvent>()!.ChatId.Should().Be(chat.Id);
        messages[1].DataAs<ChatMessageSentEvent>()!.MessageId.Should().Be(unread.Id);
        var saved = await repository.FindForParticipantAsync(chat.Id, recipient);
        saved!.PendingReadAt.Should().BeNullOrEmpty();
        saved.Messages.Should().OnlyContain(message => !message.NotificationPending);
    }

    [Test]
    public async Task Worker_reuses_sql_transition_keys_and_rechecks_status_organization_and_activation()
    {
        SkipIfPostgresIsNotReachable();
        SkipIfMongoIsNotReachable();
        var now = DateTime.UtcNow;
        var team = Guid.NewGuid();
        var sender = Guid.NewGuid();
        var recipient = Guid.NewGuid();
        var personalSender = Guid.NewGuid();
        var personalRecipient = Guid.NewGuid();
        var activated = now.AddHours(-1);
        var contacts = Contacts((sender, team), (recipient, team), (personalSender, personalSender), (personalRecipient, personalRecipient));
        var directory = Substitute.For<IIdentityDirectory>();
        directory.FindFriendsAsync(sender, null, recipient, default, false, false)
            .Returns(new[] { new IdentityPerson(recipient, "Участник", null) });
        var probe = new SocialNotificationProbe();
        await using var provider = ModuleProvider(directory, probe, contacts, activated);
        await using (var request = provider.CreateAsyncScope())
        {
            request.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(team);
            await request.ServiceProvider.GetRequiredService<IFriendService>().SendFriendRequestAsync(sender, recipient);
        }

        var original = probe.Received.Should().ContainSingle().Which.DataAs<FriendRequestReceivedEvent>()!;
        probe.Received.Clear();
        var accepted = new Friendship
        {
            Id = Guid.NewGuid(),
            OrganizationId = PersonalFriendScopeAttribute.PartitionId,
            RequesterId = personalRecipient,
            AddresseeId = personalSender,
            Status = FriendshipStatus.Accepted,
            CreatedAt = now.AddDays(-4),
            AcceptedAt = now.AddMinutes(-2),
        };
        var thread = new DiscussThread
        {
            Id = Guid.NewGuid(),
            OrganizationId = team,
            AuthorId = recipient,
            Title = "Вопрос",
            Body = "Описание",
        };
        var reply = new DiscussReply
        {
            Id = Guid.NewGuid(),
            OrganizationId = team,
            AuthorId = sender,
            ThreadId = thread.Id,
            Body = "Содержательный ответ",
            CreatedAt = now.AddMinutes(-1),
        };
        await using (var owner = CreateAdminContext())
        {
            owner.Friendships.AddRange(accepted, new Friendship
            {
                Id = Guid.NewGuid(),
                OrganizationId = team,
                RequesterId = personalSender,
                AddresseeId = recipient,
                Status = FriendshipStatus.Pending,
                CreatedAt = now.AddMinutes(-1),
            });
            owner.DiscussThreads.Add(thread);
            owner.DiscussReplies.AddRange(reply,
                new DiscussReply
                {
                    Id = Guid.NewGuid(),
                    OrganizationId = team,
                    AuthorId = sender,
                    ThreadId = thread.Id,
                    Body = "Старая запись",
                    CreatedAt = activated.AddMinutes(-2),
                },
                new DiscussReply
                {
                    Id = Guid.NewGuid(),
                    OrganizationId = team,
                    AuthorId = recipient,
                    ThreadId = thread.Id,
                    Body = "Собственный ответ",
                    CreatedAt = now.AddMinutes(-5),
                });
            await owner.SaveChangesAsync();
        }

        var worker = provider.GetServices<IHostedService>().OfType<SocialNotificationRecoveryService>().Single();
        await worker.RecoverAsync(DateTime.UtcNow.AddSeconds(1), default);
        probe.Received.Should().HaveCount(3);
        var received = probe.Received.Single(envelope => envelope.Type == Topics.FriendRequestReceived);
        received.OrganizationId.Should().Be(team);
        var restored = received.DataAs<FriendRequestReceivedEvent>()!;
        restored.FriendshipId.Should().Be(original.FriendshipId);
        restored.RequestedAt!.Value.Ticks.Should().Be(original.RequestedAt!.Value.Ticks);
        var confirmation = probe.Received.Single(envelope => envelope.Type == Topics.FriendRequestAccepted);
        confirmation.OrganizationId.Should().Be(personalRecipient);
        confirmation.DataAs<FriendRequestAcceptedEvent>()!.FriendshipId.Should().Be(accepted.Id);
        var discussion = probe.Received.Single(envelope => envelope.Type == Topics.DiscussReplyCreated);
        discussion.OrganizationId.Should().Be(team);
        discussion.DataAs<DiscussReplyCreatedEvent>()!.ReplyId.Should().Be(reply.Id);

        await using (var owner = CreateAdminContext())
        {
            var pending = await owner.Friendships.IgnoreQueryFilters().SingleAsync(row => row.Id == original.FriendshipId!.Value);
            pending.Status = FriendshipStatus.Declined;
            owner.DiscussReplies.Remove(reply);
            owner.Friendships.Remove(accepted);
            await owner.SaveChangesAsync();
        }

        probe.Received.Clear();
        await worker.RecoverAsync(DateTime.UtcNow.AddSeconds(2), default);
        probe.Received.Should().BeEmpty();
    }

    [Test]
    public async Task Reopening_a_chat_and_running_workers_respect_activation_expiry_and_removed_members()
    {
        SkipIfPostgresIsNotReachable();
        SkipIfMongoIsNotReachable();
        var now = DateTime.UtcNow;
        var team = Guid.NewGuid();
        var sender = Guid.NewGuid();
        var recipient = Guid.NewGuid();
        var repository = CreateConversationRepository(team);
        var chat = await repository.OpenAsync(new[] { sender, recipient }.Order().ToArray());
        var recent = new ChatMessage { SenderId = sender, SentAt = now.AddMinutes(-2), NotificationPending = true };
        await repository.AppendMessageAsync(chat.Id, sender, new ChatMessage
        {
            SenderId = sender,
            SentAt = now.AddHours(-25),
            NotificationPending = true,
        });
        await repository.AppendMessageAsync(chat.Id, sender, new ChatMessage
        {
            SenderId = sender,
            SentAt = now.AddHours(-2),
            NotificationPending = true,
        });
        await repository.AppendMessageAsync(chat.Id, sender, recent);

        var directory = Substitute.For<IIdentityDirectory>();
        directory.GetRosterAsync().Returns(new IdentityRoster([sender], []));
        var probe = new SocialNotificationProbe();
        await using var provider = ModuleProvider(directory, probe, Contacts((sender, team)), now.AddHours(-1));
        await using var request = provider.CreateAsyncScope();
        request.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(team);
        var service = request.ServiceProvider.GetRequiredService<ChatService>();
        var worker = provider.GetServices<IHostedService>().OfType<SocialNotificationRecoveryService>().Single();
        await worker.RecoverAsync(now, default);
        await service.GetMessagesAsync(sender, chat.Id);
        probe.Received.Should().BeEmpty();

        directory.GetRosterAsync().Returns(new IdentityRoster([sender, recipient], []));
        await service.GetMessagesAsync(sender, chat.Id);
        var delivery = probe.Received.Should().ContainSingle().Which.DataAs<ChatMessageSentEvent>()!;
        delivery.MessageId.Should().Be(recent.Id);

        var otherProbe = new SocialNotificationProbe();
        await using var later = ModuleProvider(directory, otherProbe, Contacts((sender, team), (recipient, team)), now.AddDays(-3));
        var laterWorker = later.GetServices<IHostedService>().OfType<SocialNotificationRecoveryService>().Single();
        await laterWorker.RecoverAsync(now.AddHours(23), default);
        otherProbe.Received.Should().BeEmpty();
        (await repository.FindForParticipantAsync(chat.Id, sender))!.Messages.Should().HaveCount(3);
    }

    [Test]
    public async Task A_failed_sql_notification_retries_its_window_without_blocking_other_recipients()
    {
        SkipIfPostgresIsNotReachable();
        SkipIfMongoIsNotReachable();
        var now = DateTime.UtcNow;
        var team = Guid.NewGuid();
        var sender = Guid.NewGuid();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        await using (var owner = CreateAdminContext())
        {
            foreach (var recipient in new[] { first, second })
            {
                owner.Friendships.Add(new Friendship
                {
                    Id = Guid.NewGuid(),
                    OrganizationId = team,
                    RequesterId = sender,
                    AddresseeId = recipient,
                    Status = FriendshipStatus.Pending,
                    CreatedAt = now.AddMinutes(-20),
                });
            }

            await owner.SaveChangesAsync();
        }

        var probe = new SocialNotificationProbe { FailuresRemaining = 1 };
        var contacts = Contacts((first, team), (second, team), (sender, team));
        await using var provider = ModuleProvider(Substitute.For<IIdentityDirectory>(), probe, contacts, now.AddHours(-1));
        var worker = provider.GetServices<IHostedService>().OfType<SocialNotificationRecoveryService>().Single();
        await worker.RecoverAsync(now, default);
        var original = probe.Received.Should().ContainSingle().Which.DataAs<FriendRequestReceivedEvent>()!;
        probe.Received.Clear();

        await worker.RecoverAsync(now.AddMinutes(2), default);
        var retried = probe.Received.Select(envelope => envelope.DataAs<FriendRequestReceivedEvent>()!).ToList();
        retried.Select(item => item.RecipientId).Should().BeEquivalentTo([first, second]);
        retried.Single(item => item.RecipientId == original.RecipientId).Should().BeEquivalentTo(original);
        probe.Received.Clear();

        await worker.RecoverAsync(now.AddMinutes(4), default);
        probe.Received.Should().BeEmpty();
    }

    [Test]
    public async Task An_acceptance_after_a_failed_post_commit_effect_recovers_only_the_latest_transition()
    {
        SkipIfPostgresIsNotReachable();
        SkipIfMongoIsNotReachable();
        var now = DateTime.UtcNow;
        var team = Guid.NewGuid();
        var sender = Guid.NewGuid();
        var recipient = Guid.NewGuid();
        var directory = Substitute.For<IIdentityDirectory>();
        directory.FindFriendsAsync(sender, null, recipient, default, false, false)
            .Returns(new[] { new IdentityPerson(recipient, "Участник", null) });
        directory.FindFriendsAsync(recipient, null, sender, default, false, true)
            .Returns(new[] { new IdentityPerson(sender, "Автор", null) });
        var probe = new SocialNotificationProbe { FailuresRemaining = 1 };
        var contacts = Contacts((sender, team), (recipient, team));
        await using var provider = ModuleProvider(directory, probe, contacts, now.AddHours(-1));
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(team);
        var friends = scope.ServiceProvider.GetRequiredService<IFriendService>();
        var friendship = await friends.SendFriendRequestAsync(sender, recipient);
        probe.Received.Should().BeEmpty();

        await friends.AcceptFriendRequestAsync(recipient, friendship.Id);
        var original = probe.Received.Should().ContainSingle().Which.DataAs<FriendRequestAcceptedEvent>()!;
        probe.Received.Clear();

        var worker = provider.GetServices<IHostedService>().OfType<SocialNotificationRecoveryService>().Single();
        await worker.RecoverAsync(DateTime.UtcNow.AddSeconds(1), default);
        var recovery = probe.Received.Should().ContainSingle().Which;
        recovery.Type.Should().Be(Topics.FriendRequestAccepted);
        var accepted = recovery.DataAs<FriendRequestAcceptedEvent>()!;
        accepted.FriendshipId.Should().Be(original.FriendshipId);
        accepted.AcceptedAt.Should().Be(original.AcceptedAt);
        accepted.RecipientId.Should().Be(sender);
    }

    [Test]
    public async Task More_than_one_page_of_requests_and_replies_covers_each_persisted_id_once()
    {
        SkipIfPostgresIsNotReachable();
        SkipIfMongoIsNotReachable();
        var now = DateTime.UtcNow;
        var team = Guid.NewGuid();
        var sender = Guid.NewGuid();
        var recipients = Enumerable.Range(0, 101).Select(_ => Guid.NewGuid()).ToArray();
        var thread = new DiscussThread
        {
            Id = Guid.NewGuid(),
            OrganizationId = team,
            AuthorId = recipients[0],
            Title = "Проверка страниц",
            Body = "Описание",
        };
        var requests = recipients.Select(recipient => new Friendship
        {
            Id = Guid.NewGuid(),
            OrganizationId = team,
            RequesterId = sender,
            AddresseeId = recipient,
            Status = FriendshipStatus.Pending,
            CreatedAt = now.AddMinutes(-5),
        }).ToArray();
        var replies = recipients.Select(_ => new DiscussReply
        {
            Id = Guid.NewGuid(),
            OrganizationId = team,
            ThreadId = thread.Id,
            AuthorId = sender,
            Body = "Ответ",
            CreatedAt = now.AddMinutes(-6),
        }).ToArray();

        await using (var owner = CreateAdminContext())
        {
            owner.Friendships.AddRange(requests);
            owner.DiscussThreads.Add(thread);
            owner.DiscussReplies.AddRange(replies);
            await owner.SaveChangesAsync();
        }

        var probe = new SocialNotificationProbe();
        var contacts = Contacts(recipients.Append(sender).Select(id => (id, team)).ToArray());
        await using var provider = ModuleProvider(Substitute.For<IIdentityDirectory>(), probe, contacts, now.AddHours(-1));
        var worker = provider.GetServices<IHostedService>().OfType<SocialNotificationRecoveryService>().Single();
        await worker.RecoverAsync(now, default);
        probe.Received.Where(envelope => envelope.Type == Topics.FriendRequestReceived)
            .Select(envelope => envelope.DataAs<FriendRequestReceivedEvent>()!.FriendshipId!.Value)
            .Should().BeEquivalentTo(requests.Select(row => row.Id));
        probe.Received.Where(envelope => envelope.Type == Topics.DiscussReplyCreated)
            .Select(envelope => envelope.DataAs<DiscussReplyCreatedEvent>()!.ReplyId)
            .Should().BeEquivalentTo(replies.Select(row => row.Id));
    }

    [Test]
    public async Task Pending_chat_pages_use_object_ids_and_exclude_messages_outside_the_window()
    {
        SkipIfMongoIsNotReachable();
        var fromUtc = DateTime.UtcNow.AddHours(1);
        var untilUtc = fromUtc.AddMinutes(1);
        var team = Guid.NewGuid();
        var actor = Guid.NewGuid();
        var repository = CreateConversationRepository(team);
        var ids = new List<string>();
        foreach (var seconds in new[] { -5, 1, 2, 65 })
        {
            var chat = await repository.OpenAsync(new[] { actor, Guid.NewGuid() }.Order().ToArray());
            await repository.AppendMessageAsync(chat.Id, actor, new ChatMessage
            {
                SenderId = actor,
                SentAt = fromUtc.AddSeconds(seconds),
                NotificationPending = true,
            });
            if (seconds is 1 or 2)
            {
                ids.Add(chat.Id);
            }
        }

        var system = new TenantContext();
        system.EnterSystemMode();
        var scan = new ChatConversationRepository(CreateMongoContext(), system);
        var first = (await scan.FindPendingAsync(fromUtc, untilUtc, null, 1, default)).Single();
        var second = (await scan.FindPendingAsync(fromUtc, untilUtc, first.Id, 1, default)).Single();
        (await scan.FindPendingAsync(fromUtc, untilUtc, second.Id, 1, default)).Should().BeEmpty();
        new[] { first.Id, second.Id }.Should().Equal(ids.Order(StringComparer.Ordinal));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_stale_conversation_cannot_replay_an_already_read_or_acknowledged_message(bool readBeforeDelivery)
    {
        SkipIfMongoIsNotReachable();
        var team = Guid.NewGuid();
        var sender = Guid.NewGuid();
        var recipient = Guid.NewGuid();
        var repository = CreateConversationRepository(team);
        var chat = await repository.OpenAsync(new[] { sender, recipient }.Order().ToArray());
        var message = new ChatMessage { SenderId = sender, Content = "Проверка", NotificationPending = true };
        await repository.AppendMessageAsync(chat.Id, sender, message);
        var snapshot = (await repository.FindForParticipantAsync(chat.Id, sender))!;
        if (readBeforeDelivery)
        {
            await repository.SetReadWatermarkAsync(chat.Id, recipient, message.SentAt);
            await repository.ConfirmReadNotificationAsync(chat.Id, recipient, message.SentAt, default);
        }

        await using var database = TestSocialDatabaseFactory.CreateInMemory(team);
        var recorder = new RecordingSocialEventPublisher();
        var delivery = TestSocialDatabaseFactory.ChatNotifications(repository, database, recorder, team, sender, recipient);
        await delivery.NotifyMessageAsync(snapshot, sender, snapshot.Messages.Single(), default);
        await delivery.NotifyMessageAsync(snapshot, sender, snapshot.Messages.Single(), default);

        recorder.ChatMessageSentEvents.Should().HaveCount(readBeforeDelivery ? 0 : 1);
        var persisted = (await repository.FindForParticipantAsync(chat.Id, recipient))!;
        persisted.Messages.Single().NotificationPending.Should().BeFalse();
    }

    private static IIdentityNotifications Contacts(params (Guid UserId, Guid Organization)[] allowed)
    {
        var directory = Substitute.For<IIdentityNotifications>();
        directory.FindAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var user = call.ArgAt<Guid>(0);
            var organization = call.ArgAt<Guid>(1);
            return allowed.Contains((user, organization)) ? new NotificationContact(user, "test@example.test", "Мария") : null;
        });
        return directory;
    }
}
