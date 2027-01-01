using System.Text.Json;
using Sellevate.Notification.Common.Constants;
using Sellevate.Notification.Features.Notifications.Models;
using Sellevate.Notification.Features.Notifications.Services.Abstract;
using StackExchange.Redis;

namespace Sellevate.Notification.Features.Notifications.Services.Implementation;

/// <summary>
/// Stores each recipient's inbox as one Redis list of JSON records, newest first, capped to a
/// capacity and carrying a retention TTL that is refreshed on every write — the service has no
/// database, so this list is the whole of the notification store.
///
/// <para>
/// Every mutation runs as a Lua script rather than as a read-modify-write from C#. Two dispatchers
/// and an API request can touch one inbox at the same time, and only server-side atomicity keeps a
/// concurrent "mark all as read" from resurrecting a notification the cap had just trimmed away.
/// </para>
///
/// <para>
/// A record that fails to deserialize is skipped rather than raising: an inbox holding one entry
/// written by an older shape must still be readable, and a bell that returns 500 is worse than a
/// bell missing one row.
/// </para>
/// </summary>
internal sealed class RedisNotificationStore : INotificationStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// A receipt survives trimming and deletion. Legacy records without a delivery key
    /// can still identify a replay by their original related id.
    /// </summary>
    private const string PrependLua = """
        local state = redis.call('GET', KEYS[2])
        if state then
            return state == 'pending' and 1 or 0
        end

        local chat = ARGV[6] ~= ''
        if chat then
            local read = redis.call('GET', KEYS[3])
            if read and (#read > #ARGV[6] or (#read == #ARGV[6] and read >= ARGV[6])) then
                return 0
            end
            local latest = redis.call('GET', KEYS[4])
            if latest and latest > ARGV[6] then
                return 0
            end
        end

        if ARGV[4] ~= '' then
            for _, entry in ipairs(redis.call('LRANGE', KEYS[1], 0, -1)) do
                local ok, rec = pcall(cjson.decode, entry)
                if ok and type(rec) == 'table' and rec.notificationType == tonumber(ARGV[5]) then
                    if chat then
                        if rec.relatedEntityId == ARGV[4] then
                            if rec.deliveryKey == ARGV[7] then return 0 end
                            redis.call('LREM', KEYS[1], 1, entry)
                        end
                    elseif rec.deliveryKey == ARGV[7] or
                        (ARGV[7] == '' and rec.relatedEntityId == ARGV[4]) then
                        return 0
                    end
                end
            end
        end
        redis.call('LPUSH', KEYS[1], ARGV[1])
        redis.call('LTRIM', KEYS[1], 0, tonumber(ARGV[2]) - 1)
        redis.call('EXPIRE', KEYS[1], ARGV[3])
        if chat then
            redis.call('SET', KEYS[4], ARGV[6], 'EX', ARGV[9])
        end
        redis.call('SET', KEYS[2], ARGV[8], 'EX', ARGV[9])
        return 1
        """;

    /// <summary>
    /// Replaces the one element whose JSON <c>id</c> matches, then refreshes the TTL. Returns 1 when
    /// replaced and 0 when the id is no longer in the list — which is not an error: the cap may have
    /// trimmed it between the read and this write.
    /// KEYS[1] inbox key; ARGV[1] notification id; ARGV[2] replacement JSON; ARGV[3] TTL in seconds.
    /// </summary>
    private const string ReplaceOneLua = @"
local entries = redis.call('LRANGE', KEYS[1], 0, -1)
for i, entry in ipairs(entries) do
    local ok, rec = pcall(cjson.decode, entry)
    if ok and type(rec) == 'table' and tostring(rec['id']) == ARGV[1] then
        redis.call('LSET', KEYS[1], i - 1, ARGV[2])
        redis.call('EXPIRE', KEYS[1], ARGV[3])
        return 1
    end
end
return 0
";

    /// <summary>
    /// Replaces every element whose id appears among the replacements, then refreshes the TTL, and
    /// returns how many were replaced. Indexes by id rather than by position so a concurrent trim
    /// cannot make it overwrite the wrong row.
    /// KEYS[1] inbox key; ARGV[1] TTL in seconds; ARGV[2..N] replacement JSON items.
    /// </summary>
    private const string ReplaceAllLua = @"
local entries = redis.call('LRANGE', KEYS[1], 0, -1)
local replacements = {}
for i = 2, #ARGV do
    local ok, rec = pcall(cjson.decode, ARGV[i])
    if ok and type(rec) == 'table' then
        replacements[tostring(rec['id'])] = ARGV[i]
    end
end
local count = 0
for i, entry in ipairs(entries) do
    local ok, rec = pcall(cjson.decode, entry)
    if ok and type(rec) == 'table' then
        local replacement = replacements[tostring(rec['id'])]
        if replacement then
            redis.call('LSET', KEYS[1], i - 1, replacement)
            count = count + 1
        end
    end
end
redis.call('EXPIRE', KEYS[1], ARGV[1])
return count
";

    private const string DeleteOneLua = @"
for _, entry in ipairs(redis.call('LRANGE', KEYS[1], 0, -1)) do
    local ok, rec = pcall(cjson.decode, entry)
    if ok and type(rec) == 'table' and rec.id == ARGV[1] then
        return redis.call('LREM', KEYS[1], 1, entry)
    end
end
return 0
";

    private readonly IConnectionMultiplexer _connectionMultiplexer;

    public RedisNotificationStore(IConnectionMultiplexer connectionMultiplexer)
    {
        ArgumentNullException.ThrowIfNull(connectionMultiplexer);
        _connectionMultiplexer = connectionMultiplexer;
    }

    public async Task<bool> PrependAsync(
        Guid organizationId,
        Guid recipientUserId,
        NotificationRecord notification,
        int inboxCapacity,
        TimeSpan retention,
        bool sendEmail = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notification);
        cancellationToken.ThrowIfCancellationRequested();
        if (recipientUserId != notification.RecipientUserId)
        {
            throw new InvalidOperationException("The inbox does not match the recipient.");
        }

        var inbox = RedisKeys.Inbox(organizationId, recipientUserId);
        var related = notification.RelatedEntityId ?? string.Empty;
        var chat = notification.NotificationType == NotificationType.ChatMessageReceived;
        var receipt = RedisKeys.Delivery(organizationId, recipientUserId,
            (int)notification.NotificationType, notification.DeliveryIdentity);
        var keys = new List<RedisKey> { inbox, receipt };
        if (chat)
        {
            keys.Add(RedisKeys.ChatEmailReadWatermark(organizationId, recipientUserId,
                Guid.TryParse(related, out var guid) ? guid : null, related));
            keys.Add(RedisKeys.LatestChatMessage(organizationId, recipientUserId,
                related.Length != 0 ? related : notification.DeliveryIdentity));
        }

        var result = await _connectionMultiplexer.GetDatabase().ScriptEvaluateAsync(
            PrependLua, keys.ToArray(),
            [
                Serialize(notification),
                Math.Max(1, inboxCapacity),
                (long)retention.TotalSeconds,
                related,
                (int)notification.NotificationType,
                chat ? notification.CreatedAt.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty,
                notification.DeliveryKey ?? string.Empty,
                sendEmail ? "pending" : "stored",
                (long)Math.Max(retention.TotalSeconds, TimeSpan.FromDays(2).TotalSeconds),
            ]);
        return (long)result == 1;
    }

    public async Task<IReadOnlyList<NotificationRecord>> GetAllAsync(
        Guid organizationId,
        Guid recipientUserId,
        CancellationToken cancellationToken = default)
    {
        var database = _connectionMultiplexer.GetDatabase();
        var entries = await database.ListRangeAsync(RedisKeys.Inbox(organizationId, recipientUserId));

        return entries
            .Select(entry => Deserialize(entry))
            .Where(record => record?.RecipientUserId == recipientUserId)
            .Select(record => record!)
            .ToList();
    }

    public async Task<bool> ReplaceAsync(
        Guid organizationId,
        Guid recipientUserId,
        NotificationRecord updatedNotification,
        TimeSpan retention,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(updatedNotification);

        var database = _connectionMultiplexer.GetDatabase();
        var inboxKey = RedisKeys.Inbox(organizationId, recipientUserId);

        var result = await database.ScriptEvaluateAsync(
            ReplaceOneLua,
            keys: [(RedisKey)inboxKey],
            values:
            [
                updatedNotification.Id.ToString(),
                Serialize(updatedNotification),
                (long)retention.TotalSeconds,
            ]);

        return (long)result == 1;
    }

    public async Task DeleteAsync(Guid organizationId, Guid recipientUserId, Guid notificationId, CancellationToken cancellationToken = default)
    {
        await _connectionMultiplexer.GetDatabase().ScriptEvaluateAsync(
            DeleteOneLua,
            keys: [(RedisKey)RedisKeys.Inbox(organizationId, recipientUserId)],
            values: [notificationId.ToString()]);
    }

    public async Task ReplaceAllAsync(
        Guid organizationId,
        Guid recipientUserId,
        IReadOnlyList<NotificationRecord> notifications,
        TimeSpan retention,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notifications);

        if (notifications.Count == 0)
        {
            return;
        }

        var database = _connectionMultiplexer.GetDatabase();
        var inboxKey = RedisKeys.Inbox(organizationId, recipientUserId);

        var scriptArguments = new RedisValue[1 + notifications.Count];
        scriptArguments[0] = (long)retention.TotalSeconds;
        for (var index = 0; index < notifications.Count; index++)
        {
            scriptArguments[index + 1] = Serialize(notifications[index]);
        }

        await database.ScriptEvaluateAsync(
            ReplaceAllLua,
            keys: [(RedisKey)inboxKey],
            values: scriptArguments);
    }

    private static RedisValue Serialize(NotificationRecord notification) =>
        JsonSerializer.Serialize(notification, SerializerOptions);

    private static NotificationRecord? Deserialize(RedisValue entry)
    {
        try
        {
            return entry.IsNullOrEmpty ? null : JsonSerializer.Deserialize<NotificationRecord>(entry!, SerializerOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
