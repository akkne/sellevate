using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Contracts.Gamification;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Contracts.Social;
using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.Email.Abstract;
using Sellevate.BuildingBlocks.Email.Models;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Notification.Common.Constants;
using Sellevate.Notification.Eventing;
using Sellevate.Notification.Features.Notifications.Emails.Delayed;
using Sellevate.Notification.Features.Notifications.Models;
using Sellevate.Notification.Features.Notifications.Services.Abstract;
using Sellevate.Notification.Features.Users;
using Sellevate.Notification.Infrastructure.Configuration;
using StackExchange.Redis;
using StackExchange.Redis.KeyspaceIsolation;

namespace Sellevate.Notification.Tests.Integration;

/// <summary>Exercise the actual local subscriptions and Redis scripts without touching another run's keys.</summary>
[TestFixture]
public sealed class NotificationRedisTests
{
    private readonly Guid _organization = Guid.NewGuid();
    private readonly Guid _recipient = Guid.NewGuid();
    private ConnectionMultiplexer _connection = null!;
    private IDatabase _database = null!;
    private string _prefix = null!;
    private IServiceCollection _registrations = null!;
    private ServiceProvider _services = null!;
    private IIdentityNotifications _identity = null!;
    private IChatReadState _readState = null!;
    private readonly ConcurrentQueue<Guid?> _chatScopes = new();
    private IGamificationRecovery _rewards = null!;
    private RecordingSender _sender = null!;
    private NotificationContact Contact => new(_recipient, "notification@example.invalid", "Получатель");

    [OneTimeSetUp]
    public async Task ConnectAsync()
    {
        var port = Environment.GetEnvironmentVariable("LOCAL_REDIS_PORT") ?? "6379";
        try
        {
            _connection = await ConnectionMultiplexer.ConnectAsync(
                $"127.0.0.1:{port},abortConnect=true,connectTimeout=2500,connectRetry=0");
        }
        catch (RedisConnectionException) when (Environment.GetEnvironmentVariable("LOCAL_REDIS_PORT") is null
            && Environment.GetEnvironmentVariable("CI") is null)
        {
            Assert.Ignore("Для интеграционных тестов уведомлений нужен локальный Redis.");
        }
    }

    [OneTimeTearDown]
    public void Disconnect() => _connection?.Dispose();

    [SetUp]
    public void Setup()
    {
        _prefix = $"test:notifications:{Guid.NewGuid():N}:";
        _database = _connection.GetDatabase().WithKeyPrefix(_prefix);
        var redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase().Returns(_database);
        redis.IsConnected.Returns(true);
        _sender = new RecordingSender();
        _chatScopes.Clear();
        _readState = Substitute.For<IChatReadState>();
        _readState.IsUnreadAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _identity = Substitute.For<IIdentityNotifications>();
        _identity.FindAsync(_recipient, Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(Contact);
        _identity.RegisteredAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<Guid?>(),
            Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new[] { Contact });
        _rewards = Substitute.For<IGamificationRecovery>();
        var activation = Substitute.For<IMonolithActivation>();
        activation.SinceUtc.Returns(DateTime.UtcNow.AddHours(-1));
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["NotificationEmail:ChatUnreadDelayMinutes"] = "0",
            ["NotificationStorage:RewardsInboxEnabled"] = "true",
            ["NotificationStorage:InboxCapacity"] = "3",
            ["NotificationStorage:RetentionDays"] = "1",
        }).Build();

        _registrations = new ServiceCollection()
            .AddSellevateTenancy()
            .AddSellevateEventing(configuration)
            .AddSingleton(activation)
            .AddSingleton(redis)
            .AddSingleton(_identity)
            .AddSingleton(_rewards)
            .AddScoped<IChatReadState>(services =>
            {
                _chatScopes.Enqueue(services.GetRequiredService<ITenantContext>().OrganizationId);
                return _readState;
            })
            .AddSingleton<IEmailSender>(_sender)
            .AddNotificationModule(configuration, runWorkers: false)
            .AddSingleton<NotificationRecoveryService>()
            .AddSingleton<DelayedChatEmailDispatcherService>();
        _services = _registrations.BuildServiceProvider(validateScopes: true);
    }

    [TearDown]
    public async Task TearDownAsync()
    {
        await _services.DisposeAsync();
        var server = _connection.GetServer(_connection.GetEndPoints()[0]);
        var keys = server.Keys(pattern: _prefix + "*").ToArray();
        if (keys.Length > 0)
        {
            await _connection.GetDatabase().KeyDeleteAsync(keys);
        }
    }

    private async Task PublishAsync<T>(string type, T payload, Guid? organizationId, Guid? caller = null)
    {
        await using var scope = _services.CreateAsyncScope();
        if ((caller ?? organizationId) is { } org)
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(org);
        }

        await scope.ServiceProvider.GetRequiredService<IEventPublisher>()
            .PublishAsync(type, payload, organizationId: organizationId);
    }

    private Task<IReadOnlyList<NotificationRecord>> InboxAsync(Guid? org = null) =>
        _services.GetRequiredService<INotificationStore>().GetAllAsync(org ?? _organization, _recipient);

    private Task FlushAsync() =>
        _services.GetRequiredService<DelayedChatEmailDispatcherService>().FlushDueAsync(default);

    private Task<IReadOnlyList<PendingChatEmail>> DueAsync() =>
        _services.GetRequiredService<IDelayedChatEmailScheduler>().GetDueAsync(DateTime.UtcNow, 50, default);

    private sealed class RecordingSender : IEmailSender
    {
        internal ConcurrentQueue<EmailMessage> Attempts { get; } = new();
        internal bool LoseAcknowledgement { get; set; }
        public Task SendEmailAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            Attempts.Enqueue(message);
            return LoseAcknowledgement ? Task.FromException(new TimeoutException()) : Task.CompletedTask;
        }
    }

    [Test]
    public async Task ParallelIssue_ReplayAfterReadDeletionAndCapacityTrim_DoesNotResendOrReopen()
    {
        var issue = new AssignmentIssuedEvent(Guid.NewGuid(), _recipient, "Задание", null, null);
        Task SendAsync() => PublishAsync(Topics.AssignmentIssued, issue, _organization);
        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => SendAsync()));

        var original = (await InboxAsync()).Single();
        Assert.That(_sender.Attempts.Count, Is.EqualTo(1));
        await using var scope = _services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(_organization);
        var inbox = scope.ServiceProvider.GetRequiredService<INotificationService>();
        await inbox.MarkAsReadAsync(_recipient, original.Id);
        await SendAsync();
        Assert.That((await InboxAsync()).Single().IsRead, Is.True);

        var key = RedisKeys.Inbox(_organization, _recipient);
        var expiry = await _database.KeyTimeToLiveAsync(key);
        Assert.That(expiry, Is.InRange(TimeSpan.FromHours(23), TimeSpan.FromDays(1)));
        var receipt = RedisKeys.Delivery(_organization, _recipient, (int)NotificationType.AssignmentIssued,
            issue.AssignmentId.ToString());
        Assert.That(await _database.KeyTimeToLiveAsync(receipt), Is.GreaterThan(TimeSpan.FromHours(47)));

        await inbox.DeleteAsync(_recipient, original.Id);
        await SendAsync();
        Assert.That(await InboxAsync(), Is.Empty);
        var due = new CompanyFollowUpDueEvent(Guid.NewGuid(), _recipient, "Компания", DateTime.UtcNow, null);
        for (var day = 0; day < 4; day++)
        {
            await PublishAsync(Topics.CompanyFollowUpDue, due with { NextActionAt = due.NextActionAt.AddDays(day) }, _organization);
        }

        await PublishAsync(Topics.CompanyFollowUpDue, due, _organization);
        var retained = await InboxAsync();
        Assert.That(retained.Count, Is.EqualTo(3));
        Assert.That(retained.Select(x => x.RelatedEntityId), Does.Not.Contain($"{due.CompanyId}:{due.NextActionAt:O}"));
        Assert.That(_sender.Attempts.Count, Is.EqualTo(1));
    }

    [Test]
    public async Task LegacyInbox_SkipsMalformedMemberAndPreservesReadStateAndTtlOnReplay()
    {
        var issue = new AssignmentIssuedEvent(Guid.NewGuid(), _recipient, "Задание", null, null);
        var key = $"org:{_organization:N}:notifications:inbox:{_recipient:N}";
        var oldId = Guid.NewGuid();
        var legacy = JsonSerializer.Serialize(new
        {
            id = oldId,
            recipientUserId = _recipient,
            notificationType = 10,
            title = "Раньше",
            body = "Описание",
            relatedEntityId = issue.AssignmentId.ToString(),
            isRead = true,
            createdAt = DateTime.UtcNow.AddDays(-1),
        });
        await _database.ListRightPushAsync(key, [legacy, "broken"]);
        await _database.KeyExpireAsync(key, TimeSpan.FromHours(2));
        await PublishAsync(Topics.AssignmentIssued, issue, _organization);
        var old = (await InboxAsync()).Single();
        Assert.That(old.Id, Is.EqualTo(oldId));
        Assert.That(old.IsRead, Is.True);
        Assert.That(await _database.ListLengthAsync(key), Is.EqualTo(2));
        Assert.That(await _database.KeyTimeToLiveAsync(key), Is.LessThanOrEqualTo(TimeSpan.FromHours(2)));
        Assert.That(_sender.Attempts, Is.Empty);
    }

    [Test]
    public async Task ManualReminders_DifferentActionsInSameHourRemainDistinct_PreferencesSuppressOnlyMail()
    {
        var reminder = new AssignmentReminderEvent(Guid.NewGuid(), _recipient, "Задание", null, DateTime.UtcNow, Guid.NewGuid());
        await PublishAsync(Topics.AssignmentReminder, reminder, _organization);
        await PublishAsync(Topics.AssignmentReminder, reminder, _organization);
        await PublishAsync(Topics.AssignmentReminder, reminder with { RequestId = Guid.NewGuid() }, _organization);
        Assert.That(_sender.Attempts.Count, Is.EqualTo(2));
        await _services.GetRequiredService<INotificationPreferencesStore>().SaveAsync(_recipient, false, false);
        await PublishAsync(Topics.AssignmentReminder, reminder with { RequestId = Guid.NewGuid() }, _organization);
        Assert.That((await InboxAsync()).Count, Is.EqualTo(3));
        Assert.That(_sender.Attempts.Count, Is.EqualTo(2));
    }

    [Test]
    public async Task CompanyFollowUp_UsesCompanyAndExactDueInstantForAnInboxOnlyNotice()
    {
        var due = new CompanyFollowUpDueEvent(Guid.NewGuid(), _recipient, "Компания", DateTime.UtcNow, null);
        var later = due with { NextActionAt = due.NextActionAt.AddMilliseconds(1) };
        await PublishAsync(Topics.CompanyFollowUpDue, due, _organization);
        await PublishAsync(Topics.CompanyFollowUpDue, due with { Note = "Уточнение" }, _organization);
        await PublishAsync(Topics.CompanyFollowUpDue, later, _organization);
        await PublishAsync(Topics.CompanyFollowUpDue, later, _organization);

        var oldKey = $"{due.CompanyId}:{due.NextActionAt:O}";
        var nextKey = $"{due.CompanyId}:{later.NextActionAt:O}";
        Assert.That((await InboxAsync()).Select(item => item.RelatedEntityId), Is.EqualTo(new[] { nextKey, oldKey }));
        var receipt = RedisKeys.Delivery(_organization, _recipient, (int)NotificationType.CompanyFollowUpDue, oldKey);
        Assert.That((string?)await _database.StringGetAsync(receipt), Is.EqualTo("stored"));
        Assert.That(_sender.Attempts, Is.Empty);
    }

    [Test]
    public async Task TeamReminder_RejectsSubstitutedOrganization()
    {
        var forged = Guid.NewGuid();
        var reminder = new CompanyFollowUpDueEvent(Guid.NewGuid(), _recipient, "Компания", DateTime.UtcNow, null);
        Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await PublishAsync(Topics.CompanyFollowUpDue, reminder, forged, _organization));
        Assert.That(await InboxAsync(forged), Is.Empty);
        Assert.That(await InboxAsync(), Is.Empty);
    }

    [Test]
    public async Task DisabledMailer_RecordsSkippedForImmediateAndDelayedMail_ReenablingSendsOnlyNewActions()
    {
        const string chat = "66a6b22edb019b61077344e3";
        var old = new ChatMessageSentEvent(_recipient, "Коллега", "Проверка", null, chat, "m1",
            DateTime.UtcNow.AddMinutes(-5));
        await PublishAsync(Topics.ChatMessageSent, old, _organization);
        Assert.That((await DueAsync()).Count, Is.EqualTo(1));

        await _services.DisposeAsync();
        var http = Substitute.For<IHttpClientFactory>();
        _services = _registrations.AddSellevateEmail(new ConfigurationBuilder().Build())
            .AddSingleton(http).BuildServiceProvider(validateScopes: true);
        await using (var scope = _services.CreateAsyncScope())
        {
            Assert.That(scope.ServiceProvider.GetRequiredService<IEmailSender>().IsConfigured, Is.False);
        }

        var registration = new UserRegisteredEvent(_recipient, Contact.Email, Contact.DisplayName, null);
        var issue = new AssignmentIssuedEvent(Guid.NewGuid(), _recipient, "Задание", null, null);
        var next = old with { MessageId = "m2", SentAt = old.SentAt!.Value.AddSeconds(1) };
        await PublishAsync(Topics.UserRegistered, registration, _organization);
        await PublishAsync(Topics.AssignmentIssued, issue, _organization);
        await PublishAsync(Topics.ChatMessageSent, next, _organization);
        Assert.That((await DueAsync()).Count, Is.EqualTo(1));
        await FlushAsync();
        await FlushAsync();
        Assert.That(await DueAsync(), Is.Empty);
        Assert.That(_readState.ReceivedCalls(), Is.Empty);
        Assert.That(http.ReceivedCalls(), Is.Empty);
        var receipts = new[]
        {
            RedisKeys.Delivery(_recipient, _recipient, (int)NotificationType.UserWelcome, _recipient.ToString()),
            RedisKeys.Delivery(_organization, _recipient, (int)NotificationType.AssignmentIssued, issue.AssignmentId.ToString()),
            RedisKeys.ChatEmailReceipt(_organization, _recipient, $"{chat}:m1"),
            RedisKeys.ChatEmailReceipt(_organization, _recipient, $"{chat}:m2"),
        };
        foreach (var receipt in receipts)
        {
            Assert.That((string?)await _database.StringGetAsync(receipt), Is.EqualTo("skipped"));
            Assert.That(await _database.KeyTimeToLiveAsync(receipt), Is.GreaterThan(TimeSpan.FromDays(1)));
        }

        await _services.DisposeAsync();
        _services = _registrations.AddSingleton<IEmailSender>(_sender).BuildServiceProvider(validateScopes: true);
        using var recovery = ActivatorUtilities.CreateInstance<NotificationRecoveryService>(
            _services, Options.Create(new NotificationStorageConfiguration()));
        await recovery.RecoverAsync(DateTime.UtcNow, default);
        await PublishAsync(Topics.UserRegistered, registration, _organization);
        await PublishAsync(Topics.AssignmentIssued, issue, _organization);
        await PublishAsync(Topics.ChatMessageSent, old, _organization);
        await PublishAsync(Topics.ChatMessageSent, next, _organization);
        Assert.That(await DueAsync(), Is.Empty);
        Assert.That(_sender.Attempts, Is.Empty);

        var fresh = issue with { AssignmentId = Guid.NewGuid() };
        await PublishAsync(Topics.AssignmentIssued, fresh, _organization);
        var sent = RedisKeys.Delivery(_organization, _recipient, (int)NotificationType.AssignmentIssued, fresh.AssignmentId.ToString());
        Assert.That((string?)await _database.StringGetAsync(sent), Is.EqualTo("sent"));
        Assert.That(_sender.Attempts.Count, Is.EqualTo(1));
    }

    [Test]
    public async Task MailTransportTimeout_DoesNotRepeatAnUnconfirmedAttempt()
    {
        _sender.LoseAcknowledgement = true;
        var issue = new AssignmentIssuedEvent(Guid.NewGuid(), _recipient, "Задание", null, null);
        await PublishAsync(Topics.AssignmentIssued, issue, _organization);
        await PublishAsync(Topics.AssignmentIssued, issue, _organization);
        var key = RedisKeys.Delivery(_organization, _recipient, (int)NotificationType.AssignmentIssued,
            issue.AssignmentId.ToString());
        Assert.That((string?)await _database.StringGetAsync(key), Is.EqualTo("unconfirmed"));
        Assert.That(_sender.Attempts.Count, Is.EqualTo(1));
    }

    [Test]
    public async Task ChatReceipts_AreMonotonic_AndSeparateMongoConversationsAndOrganizations()
    {
        const string chat = "66a6b22edb019b61077344e3";
        var otherOrg = Guid.NewGuid();
        var now = DateTime.UtcNow.AddMinutes(-2);
        var read = new ChatMessageReadEvent(_recipient, null, now, chat);
        var sent = new ChatMessageSentEvent(_recipient, "Коллега", "Привет", null, chat, "first", now);
        await PublishAsync(Topics.ChatMessageRead, read, _organization);
        await PublishAsync(Topics.ChatMessageRead, read with { ReadAt = now.AddTicks(-1) }, _organization);
        await PublishAsync(Topics.ChatMessageSent, sent, _organization);
        Assert.That(await InboxAsync(), Is.Empty);
        Assert.That(await DueAsync(), Is.Empty);
        var watermark = RedisKeys.ChatEmailReadWatermark(_organization, _recipient, null, chat);
        Assert.That((long)await _database.StringGetAsync(watermark), Is.EqualTo(now.Ticks));
        Assert.That(await _database.KeyTimeToLiveAsync(watermark), Is.InRange(TimeSpan.FromHours(23), TimeSpan.FromDays(1)));

        var next = sent with { MessageId = "second", SentAt = now.AddTicks(1), Preview = "Новое" };
        await PublishAsync(Topics.ChatMessageSent, next, _organization);
        await PublishAsync(Topics.ChatMessageSent, next, _organization);
        await PublishAsync(Topics.ChatMessageSent, sent with { ChatId = "another" }, _organization);
        await PublishAsync(Topics.ChatMessageSent, sent, otherOrg);
        Assert.That((await InboxAsync()).Count, Is.EqualTo(2));
        Assert.That((await DueAsync()).Count, Is.EqualTo(3));

        // A late read between fetching and sending cancels exactly one conversation.
        await PublishAsync(Topics.ChatMessageRead, read with { ReadAt = next.SentAt!.Value }, _organization);
        await Task.WhenAll(FlushAsync(), FlushAsync());
        Assert.That(_sender.Attempts.Count, Is.EqualTo(2));
        Assert.That(await DueAsync(), Is.Empty);
        await PublishAsync(Topics.ChatMessageSent, sent, otherOrg);
        Assert.That(await DueAsync(), Is.Empty);
    }

    [Test]
    public async Task Restart_ReadInMongoWithoutRedisWatermark_SkipsOnlyThatReminderAndItsReplays()
    {
        const string chat = "66a6b22edb019b61077344e3";
        var sentAt = DateTime.UtcNow.Date.AddSeconds(-5).AddTicks(1234);
        var message = new ChatMessageSentEvent(_recipient, "Коллега", "Уже прочитано", null, chat, "m1", sentAt);
        var next = message with { MessageId = "m2", Preview = "Новое", SentAt = sentAt.AddMilliseconds(1) };
        await PublishAsync(Topics.ChatMessageSent, message, _recipient);
        await PublishAsync(Topics.ChatMessageSent, next, _recipient);
        await PublishAsync(Topics.ChatMessageRead, new ChatMessageReadEvent(_recipient, null, sentAt, chat), _recipient);
        var watermark = RedisKeys.ChatEmailReadWatermark(_recipient, _recipient, null, chat);
        Assert.That(await _database.KeyDeleteAsync(watermark), Is.True);
        _readState.IsUnreadAsync(_recipient, chat, sentAt, Arg.Any<CancellationToken>()).Returns(false);

        using var restarted = ActivatorUtilities.CreateInstance<DelayedChatEmailDispatcherService>(_services);
        await restarted.FlushDueAsync(default);
        await _readState.Received(1).IsUnreadAsync(_recipient, chat,
            Arg.Is<DateTime>(time => time.Kind == DateTimeKind.Utc && time.Ticks == sentAt.Ticks),
            Arg.Any<CancellationToken>());
        Assert.That(_chatScopes.ToArray(), Is.EqualTo(new[] { _recipient, _recipient }));
        Assert.That(_sender.Attempts.Count, Is.EqualTo(1));
        var receipt = RedisKeys.ChatEmailReceipt(_recipient, _recipient, $"{chat}:m1");
        Assert.That((string?)await _database.StringGetAsync(receipt), Is.EqualTo("skipped"));
        Assert.That((string?)await _database.StringGetAsync(RedisKeys.ChatEmailReceipt(_recipient, _recipient, $"{chat}:m2")),
            Is.EqualTo("sent"));

        await PublishAsync(Topics.ChatMessageSent, message, _recipient);
        await PublishAsync(Topics.ChatMessageSent, next, _recipient);
        Assert.That(await DueAsync(), Is.Empty);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ChatLookupFailure_PreservesMemberForRetryAndRechecksBeforeDelivery(bool stillUnread)
    {
        const string chat = "66a6b22edb019b61077344e3";
        var sentAt = DateTime.UtcNow.AddMinutes(-5);
        var message = new ChatMessageSentEvent(_recipient, "Коллега", "Проверка", null, chat, "m1", sentAt);
        await PublishAsync(Topics.ChatMessageSent, message, _organization);
        var original = (await DueAsync()).Single();
        var receipt = RedisKeys.ChatEmailReceipt(_organization, _recipient, $"{chat}:m1");
        _readState.IsUnreadAsync(_recipient, chat, sentAt, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<bool>(new TimeoutException()));
        await FlushAsync();
        Assert.That(_sender.Attempts, Is.Empty);
        Assert.That(_chatScopes.Single(), Is.EqualTo(_organization));
        Assert.That((await DueAsync()).Single(), Is.EqualTo(original));
        Assert.That((string?)await _database.StringGetAsync(receipt), Is.EqualTo("scheduled"));

        _readState.IsUnreadAsync(_recipient, chat, sentAt, Arg.Any<CancellationToken>()).Returns(stillUnread);
        await Task.WhenAll(FlushAsync(), FlushAsync());
        Assert.That(await DueAsync(), Is.Empty);
        Assert.That(_sender.Attempts.Count, Is.EqualTo(stillUnread ? 1 : 0));
        Assert.That((string?)await _database.StringGetAsync(receipt), Is.EqualTo(stillUnread ? "sent" : "skipped"));
    }

    [Test]
    public async Task OlderChatEventOrDuplicateAfterRead_CannotReplaceTheMostRecentInboxEntry()
    {
        var now = DateTime.UtcNow.AddMinutes(-1);
        var latest = new ChatMessageSentEvent(_recipient, "Коллега", "Новое", null, "thread", "m2", now);
        await PublishAsync(Topics.ChatMessageSent, latest, _organization);
        var entry = (await InboxAsync()).Single();
        await using var scope = _services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(_organization);
        await scope.ServiceProvider.GetRequiredService<INotificationService>().MarkAsReadAsync(_recipient, entry.Id);
        await PublishAsync(Topics.ChatMessageSent, latest, _organization);
        await PublishAsync(Topics.ChatMessageSent, latest with
        {
            MessageId = "m1",
            SentAt = now.AddTicks(-1),
            Preview = "Старое",
        }, _organization);

        var current = (await InboxAsync()).Single();
        Assert.That(current.Id, Is.EqualTo(entry.Id));
        Assert.That(current.IsRead, Is.True);
        Assert.That(current.Body, Does.Contain("Новое"));
    }

    [Test]
    public async Task ExistingDelayedMail_UsesOldWatermarksAndSurvivesFailedLookup()
    {
        var sentAt = DateTime.UtcNow.AddHours(-1);
        var old = new
        {
            Id = Guid.NewGuid(),
            OrganizationId = _organization,
            RecipientUserId = _recipient,
            Body = "Старое сообщение",
            ActionUrl = "/friends/chat/66a6b22edb019b61077344e3",
            ConversationId = (Guid?)null,
            MessageSentAtTicks = sentAt.Ticks,
        };
        var unread = old with { Id = Guid.NewGuid(), ConversationId = Guid.NewGuid() };
        const string queue = "notifications:chat-email:pending";
        await _database.SortedSetAddAsync(queue, JsonSerializer.Serialize(old), 1);
        await _database.SortedSetAddAsync(queue, JsonSerializer.Serialize(unread), 2);
        await _database.SortedSetAddAsync(queue, "malformed", 3);
        await _database.StringSetAsync(
            $"org:{_organization:N}:notifications:chat-email:read:{_recipient:N}:none", sentAt.Ticks);
        Assert.That((await DueAsync()).Count, Is.EqualTo(2));
        _identity.FindAsync(_recipient, _organization, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<NotificationContact?>(new InvalidOperationException()));
        await FlushAsync();
        Assert.That((await DueAsync()).Count, Is.EqualTo(2));
        _identity.FindAsync(_recipient, _organization, Arg.Any<CancellationToken>()).Returns(Contact);
        await FlushAsync();
        Assert.That(_sender.Attempts.Count, Is.EqualTo(1));
        Assert.That(await DueAsync(), Is.Empty);
        Assert.That(_readState.ReceivedCalls(), Is.Empty);
        Assert.That(await _database.SortedSetScoreAsync(queue, "malformed"), Is.EqualTo(double.PositiveInfinity));
    }

    [Test]
    public async Task RemovedMember_DoesNotReceiveMailEvenWithAnOldRedisProfile()
    {
        var before = new ChatMessageSentEvent(_recipient, "Коллега", "Личное", null, "thread", "m1",
            DateTime.UtcNow.AddMinutes(-5));
        await PublishAsync(Topics.ChatMessageSent, before, _organization);
        await _services.GetRequiredService<IUserDirectory>()
            .UpsertAsync(new UserProfile(_recipient, "old@example.invalid", "Бывший сотрудник"));
        _identity.FindAsync(_recipient, _organization, Arg.Any<CancellationToken>()).Returns((NotificationContact?)null);
        await FlushAsync();
        await PublishAsync(Topics.AssignmentIssued,
            new AssignmentIssuedEvent(Guid.NewGuid(), _recipient, "Личное", null, null), _organization);

        Assert.That(_sender.Attempts, Is.Empty);
        Assert.That(await DueAsync(), Is.Empty);
    }

    [Test]
    public async Task InvitedUser_SeesOneWelcomeInTeamAfterRecovery_OtherScopesStayPrivate()
    {
        var previousOrganization = Guid.NewGuid();
        await SeedLegacyNoticeAsync(previousOrganization, NotificationType.UserWelcome);
        await SeedLegacyNoticeAsync(_recipient, NotificationType.AssignmentIssued);
        var registration = new UserRegisteredEvent(_recipient, Contact.Email, Contact.DisplayName, null);
        await PublishAsync(Topics.UserRegistered, registration, _organization);
        using var recovery = ActivatorUtilities.CreateInstance<NotificationRecoveryService>(
            _services, Options.Create(new NotificationStorageConfiguration()));
        var now = DateTime.UtcNow;
        await recovery.RecoverAsync(now, default);
        await recovery.RecoverAsync(now.AddMinutes(1), default);

        await using var scope = _services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(_organization);
        var inbox = scope.ServiceProvider.GetRequiredService<INotificationService>();
        var welcome = (await inbox.GetRecentAsync(_recipient, 20, true)).Single();
        Assert.That(welcome.NotificationType, Is.EqualTo(nameof(NotificationType.UserWelcome)));
        Assert.That((await InboxAsync(_recipient)).Single(item => item.NotificationType == NotificationType.UserWelcome).Id,
            Is.EqualTo(welcome.Id));
        Assert.That(await InboxAsync(), Is.Empty);
        Assert.That(_sender.Attempts.Count, Is.EqualTo(1));
        Assert.That(await inbox.GetUnreadCountAsync(_recipient), Is.EqualTo(1));
        await inbox.MarkAllAsReadAsync(_recipient);
        Assert.That(await inbox.GetUnreadCountAsync(_recipient), Is.Zero);
        Assert.That((await inbox.GetRecentAsync(_recipient, 20, true)).Single().IsRead, Is.True);
        Assert.That((await InboxAsync(_recipient)).Single(item => item.NotificationType == NotificationType.AssignmentIssued).IsRead, Is.False);
        Assert.That((await InboxAsync(previousOrganization)).Single().IsRead, Is.False);
    }

    [Test]
    public async Task ExistingTeamWelcome_RemainsReadableInItsOriginalInbox()
    {
        await SeedLegacyNoticeAsync(_organization, NotificationType.UserWelcome);
        await using var scope = _services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(_organization);
        var inbox = scope.ServiceProvider.GetRequiredService<INotificationService>();
        var old = (await inbox.GetRecentAsync(_recipient, 20, false)).Single();
        await inbox.MarkAsReadAsync(_recipient, old.Id);
        Assert.That((await InboxAsync()).Single().IsRead, Is.True);
        Assert.That(await InboxAsync(_recipient), Is.Empty);
    }

    private Task SeedLegacyNoticeAsync(Guid organization, NotificationType type) =>
        _database.ListRightPushAsync(RedisKeys.Inbox(organization, _recipient), JsonSerializer.Serialize(new
        {
            id = Guid.NewGuid(),
            recipientUserId = _recipient,
            notificationType = (int)type,
            title = "Прежняя запись",
            body = "Описание",
            relatedEntityId = _recipient.ToString(),
            isRead = false,
            createdAt = DateTime.UtcNow.AddDays(-1),
        }));

    [Test]
    public async Task RedisOutage_RecoveryRestoresWelcomeOnceWithRewardsDisabled_AndSkipsLateDeletedRegistration()
    {
        var redis = _services.GetRequiredService<IConnectionMultiplexer>();
        redis.IsConnected.Returns(false);
        var payload = new UserRegisteredEvent(_recipient, "stale@example.invalid", "Устаревшее имя", null);
        await PublishAsync(Topics.UserRegistered, payload, null);
        Assert.That(await InboxAsync(_recipient), Is.Empty);
        Assert.That(_sender.Attempts, Is.Empty);

        redis.IsConnected.Returns(true);
        var recovery = ActivatorUtilities.CreateInstance<NotificationRecoveryService>(
            _services, Options.Create(new NotificationStorageConfiguration()));
        var now = DateTime.UtcNow;
        await recovery.RecoverAsync(now, default);
        await recovery.RecoverAsync(now.AddMinutes(1), default);
        await PublishAsync(Topics.UserRegistered, payload, null);

        Assert.That((await InboxAsync(_recipient)).Single().NotificationType, Is.EqualTo(NotificationType.UserWelcome));
        Assert.That(_sender.Attempts.Single().RecipientEmail, Is.EqualTo(Contact.Email));
        Assert.That(_rewards.ReceivedCalls(), Is.Empty);
        _identity.FindAsync(_recipient, _recipient, Arg.Any<CancellationToken>()).Returns((NotificationContact?)null);
        await PublishAsync(Topics.UserDeleted, new UserDeletedEvent(_recipient), null);
        await PublishAsync(Topics.UserRegistered, payload, null);
        Assert.That(await _database.KeyExistsAsync(RedisKeys.UserProfile(_recipient)), Is.False);
        Assert.That(_sender.Attempts.Count, Is.EqualTo(1));
    }

    [Test]
    public async Task RegistrationAndRewards_RecoveryOverlapsLiveEventsWithoutDuplicateMail()
    {
        var now = DateTime.UtcNow;
        var achievement = new RecoveredAchievement(_organization, _recipient, Guid.NewGuid(), "first", "Старт", now);
        var milestone = new RecoveredMilestone(_organization, _recipient, 5, 25, DateOnly.FromDateTime(now), now);
        _rewards.ReadAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<ActivityCursor?>(),
            Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new GamificationRecoveryPage([], [achievement], [milestone], null));
        await PublishAsync(Topics.UserRegistered,
            new UserRegisteredEvent(_recipient, Contact.Email, Contact.DisplayName, null), null);
        Assert.That(_sender.Attempts.Count, Is.EqualTo(1));
        await PublishAsync(Topics.AchievementUnlocked,
            new AchievementUnlockedEvent(_recipient, achievement.AchievementKey, achievement.Title, achievement.UserAchievementId),
            _organization);
        var recovery = _services.GetRequiredService<NotificationRecoveryService>();
        await recovery.RecoverAsync(now.AddMinutes(1), default);
        await recovery.RecoverAsync(now.AddMinutes(2), default);

        Assert.That((await InboxAsync(_recipient)).Single().NotificationType, Is.EqualTo(NotificationType.UserWelcome));
        Assert.That(_sender.Attempts.Count, Is.EqualTo(1));
        Assert.That(_sender.Attempts.Single().RecipientEmail, Is.EqualTo(Contact.Email));
        Assert.That((await InboxAsync()).Select(item => item.NotificationType),
            Is.EquivalentTo(new[] { NotificationType.AchievementUnlocked, NotificationType.StreakMilestone }));

        var directory = _services.GetRequiredService<IUserDirectory>();
        var preferences = _services.GetRequiredService<INotificationPreferencesStore>();
        await preferences.SaveAsync(_recipient, true, false);
        await PublishAsync(Topics.UserUpdated, new UserUpdatedEvent(_recipient, "Новое имя", null), null);
        Assert.That((await directory.GetAsync(_recipient))?.DisplayName, Is.EqualTo("Новое имя"));
        await PublishAsync(Topics.UserDeleted, new UserDeletedEvent(_recipient), null);
        await PublishAsync(Topics.UserUpdated, new UserUpdatedEvent(_recipient, "Поздно", null), null);
        Assert.That(await _database.KeyExistsAsync(RedisKeys.UserProfile(_recipient)), Is.False);
        Assert.That(await preferences.GetAsync(_recipient), Is.Null);
    }
}
