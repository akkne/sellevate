using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Notification.Features.Notifications.Emails;
using Sellevate.Notification.Features.Notifications.Models;
using Sellevate.Notification.Features.Notifications.Services.Implementation;
using Sellevate.Notification.Infrastructure.Configuration;

namespace Sellevate.Notification.Tests.Unit;

[TestFixture]
public class NotificationServiceTests
{
    private static readonly Guid RecipientUserId = Guid.NewGuid();

    /// <summary>Phase 40.13 — the organization every notification in this fixture belongs to.</summary>
    private static readonly Guid OrganizationId = Guid.Parse("44444444-4444-4444-4444-444444444444");

    /// <summary>Captures dispatch calls so tests can assert whether an email was triggered.</summary>
    private sealed class RecordingEmailDispatcher : INotificationEmailDispatcher
    {
        public List<(Guid Recipient, NotificationType Type, string Title, string Body, string? ActionUrl)> Dispatched { get; } = [];

        public Task DispatchAsync(
            Guid recipientUserId,
            NotificationType notificationType,
            string title,
            string body,
            string? actionUrl,
            CancellationToken cancellationToken = default)
        {
            Dispatched.Add((recipientUserId, notificationType, title, body, actionUrl));
            return Task.CompletedTask;
        }
    }

    private static NotificationService CreateService(
        InMemoryNotificationStore store,
        int inboxCapacity = 100,
        int retentionDays = 30,
        INotificationEmailDispatcher? emailDispatcher = null,
        Guid? organizationId = null,
        bool chatInboxEnabled = true)
    {
        var configuration = Options.Create(new NotificationStorageConfiguration
        {
            InboxCapacity = inboxCapacity,
            ChatInboxEnabled = chatInboxEnabled,
            RetentionDays = retentionDays
        });

        var tenantContext = new TenantContext();
        tenantContext.SetOrganization(organizationId ?? OrganizationId);

        return new NotificationService(
            store,
            emailDispatcher ?? new RecordingEmailDispatcher(),
            tenantContext,
            configuration,
            NullLogger<NotificationService>.Instance);
    }

    private static CreateNotificationRequest BuildRequest(
        NotificationType type = NotificationType.AssignmentIssued,
        string relatedEntityId = "related-1") =>
        new(RecipientUserId, type, "Title", "Body", "/profile", relatedEntityId);

    [Test]
    public async Task Team_inbox_includes_only_own_personal_chat_and_friend_notifications()
    {
        var store = new InMemoryNotificationStore();
        var team = CreateService(store);
        var personal = CreateService(store, organizationId: RecipientUserId);
        await personal.CreateAsync(BuildRequest(NotificationType.FriendRequestReceived));
        await personal.CreateAsync(BuildRequest(NotificationType.ChatMessageReceived));
        await personal.CreateAsync(BuildRequest(NotificationType.AssignmentIssued));

        var inbox = await team.GetRecentAsync(RecipientUserId, 20, false);
        inbox.Should().HaveCount(2);
        await team.MarkAsReadAsync(RecipientUserId, inbox[0].Id);
        (await team.GetUnreadCountAsync(RecipientUserId)).Should().Be(1);
        await team.MarkAllAsReadAsync(RecipientUserId);
        (await personal.GetRecentAsync(RecipientUserId, 20, false)).Should().ContainSingle()
            .Which.NotificationType.Should().Be(nameof(NotificationType.AssignmentIssued));
    }

    [Test]
    public async Task Local_inbox_excludes_existing_and_new_chat_notices_from_list_and_count()
    {
        var store = new InMemoryNotificationStore();
        var personal = CreateService(store, organizationId: RecipientUserId);
        await personal.CreateAsync(BuildRequest(NotificationType.ChatMessageReceived));
        var team = CreateService(store, chatInboxEnabled: false);
        await team.CreateAsync(BuildRequest(NotificationType.ChatMessageReceived));
        await team.CreateAsync(BuildRequest(NotificationType.AssignmentIssued));
        var assignment = (await store.GetAllAsync(OrganizationId, RecipientUserId)).Single();
        await store.PrependAsync(OrganizationId, RecipientUserId,
            assignment with { Id = Guid.NewGuid(), NotificationType = NotificationType.AchievementUnlocked },
            100, TimeSpan.FromDays(30));

        (await team.GetRecentAsync(RecipientUserId, 1, true)).Should().ContainSingle()
            .Which.Id.Should().Be(assignment.Id);
        (await team.GetUnreadCountAsync(RecipientUserId)).Should().Be(1);
    }

    [Test]
    public async Task Delete_removes_only_the_callers_visible_record_and_can_be_retried()
    {
        var store = new InMemoryNotificationStore();
        var team = CreateService(store);
        var otherTeam = CreateService(store, organizationId: Guid.NewGuid());
        var personal = CreateService(store, organizationId: RecipientUserId);
        await team.CreateAsync(BuildRequest());
        await personal.CreateAsync(BuildRequest(NotificationType.FriendRequestAccepted));
        var records = await team.GetRecentAsync(RecipientUserId, 20, true);
        var assignment = records.Single(n => n.NotificationType == nameof(NotificationType.AssignmentIssued));
        var friend = records.Single(n => n.NotificationType == nameof(NotificationType.FriendRequestAccepted));

        await otherTeam.DeleteAsync(RecipientUserId, assignment.Id);
        await team.DeleteAsync(Guid.NewGuid(), assignment.Id);
        await team.DeleteAsync(RecipientUserId, friend.Id);
        await team.DeleteAsync(RecipientUserId, friend.Id);

        (await team.GetRecentAsync(RecipientUserId, 20, true)).Should().ContainSingle().Which.Id.Should().Be(assignment.Id);
        (await team.GetUnreadCountAsync(RecipientUserId)).Should().Be(1);
        (await personal.GetRecentAsync(RecipientUserId, 20, true)).Should().BeEmpty();
    }

    [Test]
    public async Task Inbox_counts_conversations_and_keeps_homework_visible_after_chat_updates()
    {
        var service = CreateService(new InMemoryNotificationStore());
        var legacy = BuildRequest(NotificationType.ChatMessageReceived) with { RelatedEntityId = null, Body = "Lena: preview" };
        await service.CreateAsync(legacy);
        await service.CreateAsync(legacy);
        (await service.GetUnreadCountAsync(RecipientUserId)).Should().Be(1);

        var chat = legacy with { RelatedEntityId = "chat-1", InboxSubject = "Lena" };
        await service.CreateAsync(chat);
        await service.CreateAsync(chat with { RelatedEntityId = "chat-2" });
        await service.CreateAsync(BuildRequest(NotificationType.AssignmentIssued) with { Body = "«Demo» — без срока." });
        var inbox = await service.GetRecentAsync(RecipientUserId, 20, true);
        inbox.Should().HaveCount(3);
        inbox.Where(n => n.NotificationType == nameof(NotificationType.ChatMessageReceived))
            .Should().OnlyContain(n => n.Body == "Lena");
        inbox.Should().ContainSingle(n => n.Body == "Demo" && n.ActionUrl == "/team/homework");

        await service.MarkAsReadAsync(RecipientUserId, inbox.Single(n => n.RelatedEntityId == "chat-1").Id);
        (await service.GetUnreadCountAsync(RecipientUserId)).Should().Be(2);
        await service.CreateAsync(chat);
        (await service.GetUnreadCountAsync(RecipientUserId)).Should().Be(3);
    }

    [Test]
    public async Task CreateAsync_WritesNotificationIntoRecipientInbox()
    {
        var store = new InMemoryNotificationStore();
        var service = CreateService(store);

        await service.CreateAsync(BuildRequest());

        var stored = await store.GetAllAsync(OrganizationId, RecipientUserId);
        stored.Should().ContainSingle();
        stored[0].Title.Should().Be("Title");
        stored[0].IsRead.Should().BeFalse();
    }

    [Test]
    public async Task CreateAsync_AppliesConfiguredRetentionAsTtl()
    {
        var store = new InMemoryNotificationStore();
        var service = CreateService(store, retentionDays: 30);

        await service.CreateAsync(BuildRequest());

        store.LastRetention.Should().Be(TimeSpan.FromDays(30));
    }

    [Test]
    public async Task CreateAsync_WithBlankTitle_Throws()
    {
        var store = new InMemoryNotificationStore();
        var service = CreateService(store);
        var request = new CreateNotificationRequest(
            RecipientUserId, NotificationType.AssignmentReminder, "   ", "Body", null, null);

        var act = async () => await service.CreateAsync(request);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Test]
    public async Task CreateAsync_CapsInboxAtConfiguredCapacity()
    {
        var store = new InMemoryNotificationStore();
        var service = CreateService(store, inboxCapacity: 3);

        for (var created = 0; created < 10; created++)
        {
            await service.CreateAsync(BuildRequest(relatedEntityId: $"related-{created}"));
        }

        store.CapacityFor(OrganizationId, RecipientUserId).Should().Be(3);
    }

    [Test]
    public async Task GetUnreadCount_CountsOnlyUnread()
    {
        var store = new InMemoryNotificationStore();
        var service = CreateService(store);
        await service.CreateAsync(BuildRequest(relatedEntityId: "related-1"));
        await service.CreateAsync(BuildRequest(relatedEntityId: "related-2"));

        var unreadCount = await service.GetUnreadCountAsync(RecipientUserId);

        unreadCount.Should().Be(2);
    }

    [Test]
    public async Task GetRecentAsync_NewestFirst_AndHonorsLimit()
    {
        var store = new InMemoryNotificationStore();
        var service = CreateService(store);
        await service.CreateAsync(BuildRequest(NotificationType.FriendRequestReceived));
        await Task.Delay(2);
        await service.CreateAsync(BuildRequest(NotificationType.AssignmentReminder));

        var recent = await service.GetRecentAsync(RecipientUserId, limit: 1, includeRead: true);

        recent.Should().ContainSingle();
        recent[0].NotificationType.Should().Be(nameof(NotificationType.AssignmentReminder));
    }

    [Test]
    public async Task GetRecentAsync_WithIncludeReadFalse_ExcludesReadNotifications()
    {
        var store = new InMemoryNotificationStore();
        var service = CreateService(store);
        await service.CreateAsync(BuildRequest());
        var stored = await store.GetAllAsync(OrganizationId, RecipientUserId);
        await service.MarkAsReadAsync(RecipientUserId, stored[0].Id);

        var unreadOnly = await service.GetRecentAsync(RecipientUserId, limit: 20, includeRead: false);

        unreadOnly.Should().BeEmpty();
    }

    [Test]
    public async Task MarkAsReadAsync_MarksTheTargetAndDropsUnreadCount()
    {
        var store = new InMemoryNotificationStore();
        var service = CreateService(store);
        await service.CreateAsync(BuildRequest());
        var stored = await store.GetAllAsync(OrganizationId, RecipientUserId);

        await service.MarkAsReadAsync(RecipientUserId, stored[0].Id);

        var refreshed = await store.GetAllAsync(OrganizationId, RecipientUserId);
        refreshed[0].IsRead.Should().BeTrue();
        refreshed[0].ReadAt.Should().NotBeNull();
        (await service.GetUnreadCountAsync(RecipientUserId)).Should().Be(0);
    }

    [Test]
    public async Task MarkAsReadAsync_IsIdempotentForAlreadyReadNotification()
    {
        var store = new InMemoryNotificationStore();
        var service = CreateService(store);
        await service.CreateAsync(BuildRequest());
        var stored = await store.GetAllAsync(OrganizationId, RecipientUserId);
        await service.MarkAsReadAsync(RecipientUserId, stored[0].Id);
        var firstReadAt = (await store.GetAllAsync(OrganizationId, RecipientUserId))[0].ReadAt;

        await service.MarkAsReadAsync(RecipientUserId, stored[0].Id);

        (await store.GetAllAsync(OrganizationId, RecipientUserId))[0].ReadAt.Should().Be(firstReadAt);
    }

    [Test]
    public async Task MarkAsReadAsync_UnknownNotification_Throws()
    {
        var store = new InMemoryNotificationStore();
        var service = CreateService(store);
        await service.CreateAsync(BuildRequest());

        var act = async () => await service.MarkAsReadAsync(RecipientUserId, Guid.NewGuid());

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Test]
    public async Task MarkAllAsReadAsync_MarksEverythingRead()
    {
        var store = new InMemoryNotificationStore();
        var service = CreateService(store);
        await service.CreateAsync(BuildRequest());
        await service.CreateAsync(BuildRequest());

        await service.MarkAllAsReadAsync(RecipientUserId);

        (await service.GetUnreadCountAsync(RecipientUserId)).Should().Be(0);
        (await store.GetAllAsync(OrganizationId, RecipientUserId)).Should().OnlyContain(notification => notification.IsRead);
    }

    /// <summary>
    /// Two calls with identical RecipientUserId + NotificationType + RelatedEntityId are the same
    /// domain event being replayed — a Kafka redelivery — and the second must be ignored.
    /// </summary>
    [Test]
    public async Task CreateAsync_SameDomainEvent_DoesNotCreateDuplicateNotification()
    {
        var store = new InMemoryNotificationStore();
        var service = CreateService(store);
        var request = BuildRequest();

        await service.CreateAsync(request);
        await service.CreateAsync(request);

        var stored = await store.GetAllAsync(OrganizationId, RecipientUserId);
        stored.Should().ContainSingle("second create with the same business key must be skipped");
    }

    [Test]
    public async Task CreateAsync_DifferentRelatedEntityId_CreatesBothNotifications()
    {
        var store = new InMemoryNotificationStore();
        var service = CreateService(store);

        var first = new CreateNotificationRequest(RecipientUserId, NotificationType.AssignmentIssued, "T", "B", "/profile", "entity-1");
        var second = new CreateNotificationRequest(RecipientUserId, NotificationType.AssignmentIssued, "T", "B", "/profile", "entity-2");

        await service.CreateAsync(first);
        await service.CreateAsync(second);

        (await store.GetAllAsync(OrganizationId, RecipientUserId)).Should().HaveCount(2);
    }

    [Test]
    public async Task CreateAsync_DifferentNotificationType_CreatesBothNotifications()
    {
        var store = new InMemoryNotificationStore();
        var service = CreateService(store);

        var first = new CreateNotificationRequest(RecipientUserId, NotificationType.AssignmentIssued, "T", "B", "/profile", "same-entity");
        var second = new CreateNotificationRequest(RecipientUserId, NotificationType.AssignmentReminder, "T", "B", "/profile", "same-entity");

        await service.CreateAsync(first);
        await service.CreateAsync(second);

        (await store.GetAllAsync(OrganizationId, RecipientUserId)).Should().HaveCount(2);
    }

    [Test]
    public async Task CreateAsync_WithSendEmailTrue_DispatchesEmail()
    {
        var store = new InMemoryNotificationStore();
        var dispatcher = new RecordingEmailDispatcher();
        var service = CreateService(store, emailDispatcher: dispatcher);
        var request = new CreateNotificationRequest(
            RecipientUserId, NotificationType.CompanyFollowUpDue, "Follow-up", "A follow-up is due",
            "/companies", "company-1", SendEmail: true);

        await service.CreateAsync(request);

        dispatcher.Dispatched.Should().ContainSingle();
        dispatcher.Dispatched[0].Type.Should().Be(NotificationType.CompanyFollowUpDue);
        dispatcher.Dispatched[0].Recipient.Should().Be(RecipientUserId);
    }

    [Test]
    public async Task CreateAsync_WithSendEmailFalse_DoesNotDispatchEmail()
    {
        var store = new InMemoryNotificationStore();
        var dispatcher = new RecordingEmailDispatcher();
        var service = CreateService(store, emailDispatcher: dispatcher);

        await service.CreateAsync(BuildRequest());

        dispatcher.Dispatched.Should().BeEmpty();
    }

    /// <summary>A deduplicated replay must not produce a second email either.</summary>
    [Test]
    public async Task CreateAsync_DeduplicatedReplay_DoesNotDispatchEmailTwice()
    {
        var store = new InMemoryNotificationStore();
        var dispatcher = new RecordingEmailDispatcher();
        var service = CreateService(store, emailDispatcher: dispatcher);
        var request = new CreateNotificationRequest(
            RecipientUserId, NotificationType.DiscussReplyReceived, "Reply", "Sam replied",
            "/discuss/1", "reply-1", SendEmail: true);

        await service.CreateAsync(request);
        await service.CreateAsync(request);

        dispatcher.Dispatched.Should().ContainSingle();
    }

    [Test]
    public async Task CreateAsync_ControlCharactersInTitleAndBody_AreStripped()
    {
        var store = new InMemoryNotificationStore();
        var service = CreateService(store);
        var request = new CreateNotificationRequest(
            RecipientUserId,
            NotificationType.AssignmentReminder,
            "Title withcontrols",
            "Body\twith\rnewlines\n",
            "/profile",
            "entity-ctrl");

        await service.CreateAsync(request);

        var stored = await store.GetAllAsync(OrganizationId, RecipientUserId);
        stored.Should().ContainSingle();
        stored[0].Title.Should().NotContainAny(" ", "");
        stored[0].Body.Should().NotContainAny("\t", "\r", "\n");
    }

    [Test]
    public async Task CreateAsync_RelativeActionUrl_IsPreserved()
    {
        var store = new InMemoryNotificationStore();
        var service = CreateService(store);
        var request = new CreateNotificationRequest(
            RecipientUserId, NotificationType.AssignmentIssued, "T", "B", "/profile", "e1");

        await service.CreateAsync(request);

        (await store.GetAllAsync(OrganizationId, RecipientUserId))[0].ActionUrl.Should().Be("/profile");
    }

    [Test]
    public async Task CreateAsync_AbsoluteActionUrl_IsRejectedAndStoredAsNull()
    {
        var store = new InMemoryNotificationStore();
        var service = CreateService(store);
        var request = new CreateNotificationRequest(
            RecipientUserId, NotificationType.AssignmentIssued, "T", "B",
            "https://evil.example.com/steal", "e-abs");

        await service.CreateAsync(request);

        (await store.GetAllAsync(OrganizationId, RecipientUserId))[0].ActionUrl.Should().BeNull();
    }

    [Test]
    public async Task CreateAsync_JavascriptSchemeActionUrl_IsRejectedAndStoredAsNull()
    {
        var store = new InMemoryNotificationStore();
        var service = CreateService(store);
        var request = new CreateNotificationRequest(
            RecipientUserId, NotificationType.AssignmentIssued, "T", "B",
            "javascript:alert(1)", "e-js");

        await service.CreateAsync(request);

        (await store.GetAllAsync(OrganizationId, RecipientUserId))[0].ActionUrl.Should().BeNull();
    }
}
