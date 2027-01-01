using System.Text.Json;
using Microsoft.Extensions.Options;
using Sellevate.Notification.Common.Constants;
using Sellevate.Notification.Infrastructure.Configuration;
using StackExchange.Redis;

namespace Sellevate.Notification.Features.Notifications.Emails.Delayed;

/// <summary>
/// Keep the old sorted set and PascalCase fields. New entries also carry the Mongo conversation
/// and message identities. Ticks are decimal strings in Lua to avoid precision loss near "now".
/// </summary>
public sealed class RedisDelayedChatEmailScheduler(
    IConnectionMultiplexer connection,
    IOptions<NotificationEmailConfiguration> configuration,
    ILogger<RedisDelayedChatEmailScheduler> logger) : IDelayedChatEmailScheduler
{
    private const string SetWatermarkScript = """
        local current = redis.call('GET', KEYS[1])
        local incoming = ARGV[1]
        if not current or #incoming > #current or (#incoming == #current and incoming > current) then
            redis.call('SET', KEYS[1], incoming, 'EX', ARGV[2])
        end
        return 1
        """;

    private const string ScheduleScript = """
        if redis.call('EXISTS', KEYS[2]) == 1 then return 0 end
        local read = redis.call('GET', KEYS[3])
        if read and (#read > #ARGV[3] or (#read == #ARGV[3] and read >= ARGV[3])) then
            return 0
        end
        redis.call('ZADD', KEYS[1], ARGV[1], ARGV[2])
        redis.call('SET', KEYS[2], 'scheduled', 'EX', ARGV[4])
        return 1
        """;

    private const string BeginScript = """
        local function wasRead(key)
            local read = redis.call('GET', key)
            return read and (#read > #ARGV[2] or (#read == #ARGV[2] and read >= ARGV[2]))
        end
        local status = redis.call('GET', KEYS[2])
        local skip = ARGV[3] == '0' or wasRead(KEYS[3]) or (#KEYS == 4 and wasRead(KEYS[4]))
        if redis.call('ZREM', KEYS[1], ARGV[1]) ~= 1 then return 0 end
        if status and status ~= 'scheduled' then return 0 end
        redis.call('SET', KEYS[2], skip and 'skipped' or 'unconfirmed', 'EX', ARGV[4])
        return skip and 0 or 1
        """;

    private long BookkeepingSeconds => (long)TimeSpan.FromHours(Math.Max(1,
        configuration.Value.BookkeepingRetentionHours)).TotalSeconds;

    private long ReceiptSeconds => Math.Max(
        Math.Max(BookkeepingSeconds, (long)TimeSpan.FromDays(2).TotalSeconds),
        (long)TimeSpan.FromMinutes(Math.Max(0, configuration.Value.ChatUnreadDelayMinutes)).TotalSeconds + 86400);

    public Task ScheduleAsync(PendingChatEmail pending, bool emailConfigured, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pending);
        cancellationToken.ThrowIfCancellationRequested();

        var id = Guid.NewGuid();
        var key = pending.DeliveryKey ?? id.ToString("N");
        var receipt = RedisKeys.ChatEmailReceipt(pending.OrganizationId, pending.RecipientUserId, key);
        if (!emailConfigured)
        {
            return connection.GetDatabase().StringSetAsync(
                receipt, "skipped", TimeSpan.FromSeconds(ReceiptSeconds), when: When.NotExists);
        }

        var member = new StoredPendingChatEmail(
            id, pending.OrganizationId, pending.RecipientUserId, pending.Body, pending.ActionUrl,
            pending.ConversationId, pending.MessageSentAt.Ticks, pending.ChatId, key);

        return connection.GetDatabase().ScriptEvaluateAsync(ScheduleScript,
            [
                RedisKeys.ChatEmailPendingQueue,
                receipt,
                Watermark(pending),
            ],
            [new DateTimeOffset(pending.DueAt).ToUnixTimeMilliseconds(), JsonSerializer.Serialize(member),
                pending.MessageSentAt.Ticks, ReceiptSeconds]);
    }

    public Task MarkConversationReadAsync(
        Guid organizationId,
        Guid readerUserId,
        Guid? conversationId,
        DateTime readAt,
        string? chatId = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return connection.GetDatabase().ScriptEvaluateAsync(SetWatermarkScript,
            [RedisKeys.ChatEmailReadWatermark(organizationId, readerUserId, conversationId, chatId)],
            [readAt.Ticks, BookkeepingSeconds]);
    }

    /// <summary>Preserve malformed legacy members outside the due range for manual inspection.</summary>
    public async Task<IReadOnlyList<PendingChatEmail>> GetDueAsync(
        DateTime asOf, int maximumItems, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var database = connection.GetDatabase();
        var due = await database.SortedSetRangeByScoreWithScoresAsync(RedisKeys.ChatEmailPendingQueue,
            stop: new DateTimeOffset(asOf).ToUnixTimeMilliseconds(), take: Math.Max(1, maximumItems));
        var pending = new List<PendingChatEmail>(due.Length);
        foreach (var item in due)
        {
            var stored = Deserialize(item.Element);
            if (stored is null || stored.Id == Guid.Empty || stored.OrganizationId == Guid.Empty
                || stored.RecipientUserId == Guid.Empty || string.IsNullOrWhiteSpace(stored.Body)
                || stored.MessageSentAtTicks < 0 || stored.MessageSentAtTicks > DateTime.MaxValue.Ticks
                || item.Score < DateTimeOffset.MinValue.ToUnixTimeMilliseconds())
            {
                logger.LogWarning("Invalid unread-chat reminder retained for inspection outside the due range");
                await database.SortedSetUpdateAsync(RedisKeys.ChatEmailPendingQueue, item.Element, double.PositiveInfinity);
                continue;
            }

            pending.Add(new PendingChatEmail(
                stored.OrganizationId,
                stored.RecipientUserId,
                stored.Body,
                stored.ActionUrl,
                stored.ConversationId,
                new DateTime(stored.MessageSentAtTicks, DateTimeKind.Utc),
                DateTimeOffset.FromUnixTimeMilliseconds((long)item.Score).UtcDateTime,
                stored.ChatId,
                stored.DeliveryKey ?? stored.Id.ToString("N"))
            {
                StoredMember = item.Element.ToString(),
                UsesLegacyWatermark = stored.ChatId is null && stored.ConversationId is null,
            });
        }

        return pending;
    }

    public async Task<bool> TryBeginAsync(PendingChatEmail pending, bool eligible, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentException.ThrowIfNullOrEmpty(pending.StoredMember);
        ArgumentException.ThrowIfNullOrEmpty(pending.DeliveryKey);

        var keys = new List<RedisKey>
        {
            RedisKeys.ChatEmailPendingQueue,
            RedisKeys.ChatEmailReceipt(pending.OrganizationId, pending.RecipientUserId, pending.DeliveryKey),
            Watermark(pending),
        };
        if (pending.UsesLegacyWatermark)
        {
            keys.Add(RedisKeys.ChatEmailReadWatermark(pending.OrganizationId, pending.RecipientUserId, null));
        }

        var result = await connection.GetDatabase().ScriptEvaluateAsync(BeginScript, keys.ToArray(),
            [pending.StoredMember, pending.MessageSentAt.Ticks, eligible ? 1 : 0, ReceiptSeconds]);
        return (long)result == 1;
    }

    private static StoredPendingChatEmail? Deserialize(RedisValue member)
    {
        try
        {
            return JsonSerializer.Deserialize<StoredPendingChatEmail>(member!);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? LegacyChatId(string? url)
    {
        const string prefix = "/friends/chat/";
        return url?.StartsWith(prefix, StringComparison.Ordinal) == true
            ? Uri.UnescapeDataString(url[prefix.Length..])
            : null;
    }

    /// <summary>
    /// Older reminders store the event time, which can differ from the message time in MongoDB.
    /// Use their link only for the Redis watermark, never as proof of the original chat and time.
    /// </summary>
    private static RedisKey Watermark(PendingChatEmail pending)
        => RedisKeys.ChatEmailReadWatermark(pending.OrganizationId, pending.RecipientUserId,
            pending.ConversationId, pending.ChatId ?? LegacyChatId(pending.ActionUrl));

    private sealed record StoredPendingChatEmail(
        Guid Id,
        Guid OrganizationId,
        Guid RecipientUserId,
        string Body,
        string? ActionUrl,
        Guid? ConversationId,
        long MessageSentAtTicks,
        string? ChatId = null,
        string? DeliveryKey = null);
}
