using System.Security.Cryptography;
using System.Text;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using MongoDB.Driver.Linq;
using Sellevate.BuildingBlocks.Contracts.Social;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Social.Features.Chat.Models;
using Sellevate.Social.Features.Chat.Services.Abstract;
using Sellevate.Social.Infrastructure.Identity;
using Sellevate.Social.Infrastructure.Mongo;

namespace Sellevate.Social.Features.Chat.Services.Implementation;

/// <summary>
/// Only the system recovery scan can list pending identifiers across organizations.
/// Reading message bodies and writing receipts always require an organization and a participant.
/// </summary>
internal sealed class ChatConversationRepository : IChatConversationRepository, IChatReadState
{
    /// <summary>
    /// The collection name lives here and only here; see the class remarks. Keep it a literal on
    /// this line — the tripwire test greps for it.
    /// </summary>
    private const string CollectionName = "chat_conversations";

    private readonly IMongoCollection<ChatConversation> _conversations;
    private readonly ITenantContext _tenantContext;

    public ChatConversationRepository(MongoDbContext mongoContext,
        [FromKeyedServices(PersonalFriendScopeAttribute.StorageKey)] ITenantContext tenantContext)
    {
        _conversations = mongoContext.Database.GetCollection<ChatConversation>(CollectionName);
        _tenantContext = tenantContext;
    }

    /// <summary>
    /// Pending mail belongs to a recipient's inbox. A personal inbox uses the recipient as
    /// its owner, while both correspondents share Social's personal storage partition.
    /// Do not widen this lookup for platform users or swallow an unavailable MongoDB.
    /// </summary>
    public async Task<bool> IsUnreadAsync(
        Guid recipientUserId, string chatId, DateTime sentAt, CancellationToken cancellationToken)
    {
        var organizationId = RequireOrganizationId();
        if (organizationId == PersonalFriendScopeAttribute.PartitionId || recipientUserId == Guid.Empty
            || !ObjectId.TryParse(chatId, out _) || sentAt.Kind != DateTimeKind.Utc)
        {
            return false;
        }

        var partition = organizationId == recipientUserId ? PersonalFriendScopeAttribute.PartitionId : organizationId;
        var filter = Builders<ChatConversation>.Filter;
        var timestamp = sentAt.AddTicks(-(sentAt.Ticks % TimeSpan.TicksPerMillisecond));
        var condition = ConversationOfParticipant(filter.Eq(row => row.OrganizationId, partition), chatId, recipientUserId)
            & filter.Size(row => row.ParticipantIds, 2)
            & filter.ElemMatch(row => row.Messages,
                message => message.SenderId != Guid.Empty && message.SenderId != recipientUserId && message.SentAt == timestamp)
            & UnreadWatermark(recipientUserId, timestamp);
        return await _conversations.Find(condition).AnyAsync(cancellationToken);
    }

    public async Task<bool> IsUnreadNotificationPendingAsync(
        string conversationId, Guid recipientUserId, ChatMessage message, CancellationToken cancellationToken)
    {
        var scope = ConversationOfParticipantForWriteFilter(conversationId, recipientUserId);
        if (recipientUserId == Guid.Empty || message.SenderId == Guid.Empty || recipientUserId == message.SenderId)
        {
            return false;
        }

        var filter = Builders<ChatConversation>.Filter;
        var condition = scope & filter.Size(row => row.ParticipantIds, 2)
            & filter.AnyEq(row => row.ParticipantIds, message.SenderId)
            & filter.ElemMatch(row => row.Messages, item => item.Id == message.Id && item.NotificationPending
                && item.SenderId == message.SenderId && item.SentAt == message.SentAt)
            & UnreadWatermark(recipientUserId, message.SentAt);
        return await _conversations.Find(condition).AnyAsync(cancellationToken);
    }

    private static FilterDefinition<ChatConversation> UnreadWatermark(Guid recipientUserId, DateTime timestamp)
    {
        var filter = Builders<ChatConversation>.Filter;
        var watermark = $"lastReadAt.{recipientUserId}";
        return filter.Exists(watermark, false) | filter.Lt(watermark, timestamp);
    }

    /// <summary>Only the recovery worker in a dedicated system scope can enumerate these IDs.</summary>
    internal async Task<List<ChatRecoveryKey>> FindPendingAsync(
        DateTime fromUtc, DateTime untilUtc, string? afterId, int take, CancellationToken cancellationToken)
    {
        if (!_tenantContext.IsSystem)
        {
            throw new UnauthorizedAccessException("Chat recovery requires a system scope.");
        }

        var filter = Builders<ChatConversation>.Filter;
        var pending = filter.ElemMatch(row => row.Messages, message =>
                message.NotificationPending && message.SentAt >= fromUtc && message.SentAt < untilUtc)
            | (filter.Exists("pendingReadAt") & filter.Ne("pendingReadAt", new BsonDocument()));
        if (afterId is not null)
        {
            pending &= filter.Gt(row => row.Id, afterId);
        }

        return await _conversations.Find(pending).SortBy(row => row.Id).Limit(take)
            .Project(row => new ChatRecoveryKey(row.Id, row.OrganizationId, row.ParticipantIds))
            .ToListAsync(cancellationToken);
    }

    internal sealed record ChatRecoveryKey(string Id, Guid OrganizationId, List<Guid> Participants);

    public async Task<ChatConversation?> FindByParticipantsAsync(
        IReadOnlyList<Guid> sortedParticipantIds,
        CancellationToken cancellationToken = default)
    {
        var filter = Builders<ChatConversation>.Filter.And(
            TenantWriteFilter(),
            Builders<ChatConversation>.Filter.Eq(
                conversation => conversation.ParticipantIds, sortedParticipantIds.ToList()));

        return await _conversations.Find(filter).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<ChatConversation?> FindForParticipantAsync(
        string conversationId,
        Guid participantUserId,
        CancellationToken cancellationToken = default)
        => await _conversations
            .Find(ConversationOfParticipantForReadFilter(conversationId, participantUserId))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<bool> HasParticipantAsync(string conversationId, Guid participantUserId, CancellationToken cancellationToken) =>
        await _conversations.Find(ConversationOfParticipantForReadFilter(conversationId, participantUserId))
            .Project(conversation => conversation.Id).FirstOrDefaultAsync(cancellationToken) is not null;

    public async Task<List<ChatConversation>> ListForParticipantAsync(
        Guid participantUserId,
        CancellationToken cancellationToken = default)
    {
        var filter = Builders<ChatConversation>.Filter.And(
            TenantReadFilter(),
            Builders<ChatConversation>.Filter.AnyEq(
                conversation => conversation.ParticipantIds, participantUserId));
        var sort = Builders<ChatConversation>.Sort.Descending(conversation => conversation.LastMessageAt);

        return await _conversations.Find(filter).Sort(sort).ToListAsync(cancellationToken);
    }

    public async Task<ChatConversation> OpenAsync(IReadOnlyList<Guid> sortedParticipantIds, CancellationToken cancellationToken = default)
    {
        var existing = await FindByParticipantsAsync(sortedParticipantIds, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var organizationId = RequireOrganizationId();
        var key = $"{organizationId:D}/{string.Join("/", sortedParticipantIds)}";
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        var conversationId = new ObjectId(digest[..12]).ToString();
        var filter = TenantWriteFilter() & Builders<ChatConversation>.Filter.Eq(row => row.Id, conversationId)
            & Builders<ChatConversation>.Filter.Eq(row => row.ParticipantIds, sortedParticipantIds.ToList());
        var update = Builders<ChatConversation>.Update.SetOnInsert(row => row.CreatedAt, DateTime.UtcNow);
        try
        {
            return await _conversations.FindOneAndUpdateAsync(filter, update,
                new FindOneAndUpdateOptions<ChatConversation> { IsUpsert = true, ReturnDocument = ReturnDocument.After },
                cancellationToken);
        }
        catch (MongoCommandException exception) when (exception.Code == 11000)
        {
            return await _conversations.Find(filter).SingleAsync(cancellationToken);
        }
    }

    public async Task<bool> AppendMessageAsync(
        string conversationId,
        Guid senderId,
        ChatMessage message,
        CancellationToken cancellationToken = default)
    {
        var result = await _conversations.UpdateOneAsync(
            ConversationOfParticipantForWriteFilter(conversationId, senderId),
            Builders<ChatConversation>.Update
                .Push(conversation => conversation.Messages, message)
                .Max(conversation => conversation.LastMessageAt, message.SentAt),
            cancellationToken: cancellationToken);
        return result.MatchedCount != 0;
    }

    /// <summary>
    /// Moves one participant's read watermark. The dotted field path addresses that participant's
    /// entry inside the <c>lastReadAt</c> map, so the other participant's watermark is left untouched —
    /// replacing the whole map would silently mark the conversation read for both people.
    ///
    /// <para>
    /// The path is composed from the element name on <c>ChatConversation.LastReadAt</c>; the two must
    /// agree, and nothing but this method writes it.
    /// </para>
    /// </summary>
    public async Task<bool> SetReadWatermarkAsync(
        string conversationId,
        Guid participantUserId,
        DateTime readAt,
        CancellationToken cancellationToken = default)
    {
        var result = await _conversations.UpdateOneAsync(
            ConversationOfParticipantForWriteFilter(conversationId, participantUserId),
            Builders<ChatConversation>.Update
                .Max($"lastReadAt.{participantUserId}", readAt)
                .Max($"pendingReadAt.{participantUserId}", readAt),
            cancellationToken: cancellationToken);
        return result.MatchedCount != 0;
    }

    /// <summary>
    /// Updates by message ID with an explicit array filter so matching a participant cannot select the
    /// message index.
    /// </summary>
    public async Task ConfirmMessageNotificationAsync(
        string conversationId, Guid participantUserId, string messageId, CancellationToken cancellationToken)
    {
        var filter = ConversationOfParticipantForWriteFilter(conversationId, participantUserId);
        var idField = BsonClassMap.LookupClassMap(typeof(ChatMessage)).GetMemberMap(nameof(ChatMessage.Id)).ElementName;
        var options = new UpdateOptions
        {
            ArrayFilters = [new BsonDocumentArrayFilterDefinition<ChatMessage>(new BsonDocument($"sent.{idField}", messageId))],
        };
        await _conversations.UpdateOneAsync(filter,
            Builders<ChatConversation>.Update.Unset(row => row.Messages.AllMatchingElements("sent").NotificationPending),
            options, cancellationToken);
    }

    public async Task ConfirmReadNotificationAsync(
        string conversationId, Guid participantUserId, DateTime readAt, CancellationToken cancellationToken)
        => await _conversations.UpdateOneAsync(
            ConversationOfParticipantForWriteFilter(conversationId, participantUserId)
                & Builders<ChatConversation>.Filter.Eq($"pendingReadAt.{participantUserId}", readAt),
            Builders<ChatConversation>.Update.Unset($"pendingReadAt.{participantUserId}"),
            cancellationToken: cancellationToken);

    /// <summary>
    /// Organization AND membership in one filter, for a read. Platform staff may reach across
    /// organizations here. Keeping the membership check in the filter rather than in the caller is
    /// the point: a "load the conversation, then check the participant" shape works until somebody
    /// adds a sixth call site and forgets the second half.
    /// </summary>
    private FilterDefinition<ChatConversation> ConversationOfParticipantForReadFilter(
        string conversationId, Guid participantUserId)
        => ConversationOfParticipant(TenantReadFilter(), conversationId, participantUserId);

    /// <summary>
    /// The same, for an update. Never reaches across organizations — see
    /// <see cref="TenantWriteFilter"/>.
    /// </summary>
    private FilterDefinition<ChatConversation> ConversationOfParticipantForWriteFilter(
        string conversationId, Guid participantUserId)
        => ConversationOfParticipant(TenantWriteFilter(), conversationId, participantUserId);

    private static FilterDefinition<ChatConversation> ConversationOfParticipant(
        FilterDefinition<ChatConversation> tenantFilter, string conversationId, Guid participantUserId)
        => Builders<ChatConversation>.Filter.And(
            tenantFilter,
            Builders<ChatConversation>.Filter.Eq(conversation => conversation.Id, conversationId),
            Builders<ChatConversation>.Filter.AnyEq(
                conversation => conversation.ParticipantIds, participantUserId));

    /// <summary>
    /// The filter every <b>read</b> in this class starts from — the Mongo counterpart of a policy's
    /// <c>USING</c> clause. A conversation is tenant data, not content: there is no "global
    /// conversation", so this is plain equality with no null branch.
    ///
    /// <para>
    /// Platform-wide mode (validated Sellevate staff, 2026-08-16) drops the organization instead —
    /// Mongo has no row-level security, so what Postgres expresses as an <c>OR</c> in a policy's
    /// <c>USING</c> clause has to be expressed here. It is not a bypass of the unset-tenant rule: a
    /// request with neither an organization nor platform mode still reaches
    /// <see cref="RequireOrganizationId"/> and throws.
    /// </para>
    /// </summary>
    private FilterDefinition<ChatConversation> TenantReadFilter()
        => _tenantContext.IsPlatformWide
            ? Builders<ChatConversation>.Filter.Empty
            : Builders<ChatConversation>.Filter.Eq(
                conversation => conversation.OrganizationId, RequireOrganizationId());

    /// <summary>
    /// The filter every <b>write</b> in this class starts from — the counterpart of a policy's
    /// <c>WITH CHECK</c> clause, and deliberately not the same method as
    /// <see cref="TenantReadFilter"/>.
    ///
    /// <para>
    /// <b>Reads widen for platform staff; writes never widen anywhere</b> (docs/operations/tenancy.md
    /// §1.6a, docs/decisions/README.md 2026-08-16). Postgres gets that asymmetry for free, because
    /// <c>TenantRlsMigrationBuilderExtensions</c> puts the <c>app.platform_mode</c> branch in
    /// <c>USING</c> and pointedly not in <c>WITH CHECK</c>. Mongo has no policies, so until the
    /// 40.14 audit both halves shared one method and a validated administrator could append a
    /// message to, or move the read watermark of, a conversation in an organization they never
    /// named. Splitting the two puts the asymmetry into code instead of into a comment, and stops
    /// the next method added to this class from inheriting the wrong half silently.
    /// </para>
    /// </summary>
    private FilterDefinition<ChatConversation> TenantWriteFilter()
        => Builders<ChatConversation>.Filter.Eq(
            conversation => conversation.OrganizationId, RequireOrganizationId());

    /// <summary>
    /// Fails closed and loudly. Returning every conversation for an unset tenant is the exact
    /// failure 40.14 is written to hunt; returning none would hide a misconfigured host behind an
    /// empty chat list, which is how a tenancy bug survives to production. The message matches
    /// <c>TenantSaveChangesInterceptor</c>'s word for word so operators grep once.
    /// </summary>
    private Guid RequireOrganizationId()
        => _tenantContext.OrganizationId
            ?? throw new InvalidOperationException("Organization context is not set.");
}
