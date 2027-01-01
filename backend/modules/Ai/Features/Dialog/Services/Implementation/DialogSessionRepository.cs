using MongoDB.Bson;
using MongoDB.Driver;
using Sellevate.Ai.Features.Dialog.Coaching;
using Sellevate.Ai.Features.Dialog.Models;
using Sellevate.Ai.Features.Dialog.Services.Abstract;
using Sellevate.Ai.Infrastructure.Mongo;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Ai.Features.Dialog.Services.Implementation;

/// <summary>
/// The only access to <c>dialog_sessions</c>. Session data is read through the tenant read filter.
/// Every mutation requires the exact organization, including platform requests. Only system-mode
/// discovery may read pending session identifiers across organizations. It never loads transcripts
/// or awards and has no path to modify them.
/// </summary>
internal sealed class DialogSessionRepository : IDialogSessionRepository
{
    /// <summary>
    /// The collection name lives here and only here; see the class remarks. Keep it a literal on
    /// this line — the tripwire test greps for it.
    /// </summary>
    private const string CollectionName = "dialog_sessions";

    /// <summary>
    /// Phase 40.25. Ceiling on the РОП's transcript list. A meeting is prepared from a handful of
    /// conversations, and an unbounded list of documents that each carry their whole message array
    /// is a response nobody reads and a query nobody notices growing.
    /// </summary>
    private const int MaximumAdminPageSize = 100;

    private readonly IMongoCollection<DialogSession> _sessions;
    private readonly ITenantContext _tenantContext;
    private readonly TimeProvider _clock;

    public DialogSessionRepository(MongoDbContext mongoContext, ITenantContext tenantContext, TimeProvider? clock = null)
    {
        _sessions = mongoContext.Database.GetCollection<DialogSession>(CollectionName);
        _tenantContext = tenantContext;
        _clock = clock ?? TimeProvider.System;
    }

    public async Task InsertAsync(DialogSession session, CancellationToken cancellationToken = default)
    {
        var organizationId = RequireOrganizationId();

        if (session.OrganizationId != Guid.Empty && session.OrganizationId != organizationId)
        {
            throw new CrossTenantWriteException(nameof(DialogSession), organizationId);
        }

        session.OrganizationId = organizationId;
        await _sessions.InsertOneAsync(session, cancellationToken: cancellationToken);
    }

    public async Task<DialogSession?> FindForUserAsync(
        string sessionId,
        Guid userId,
        CancellationToken cancellationToken = default)
        => await _sessions.Find(SessionOfUserForReadFilter(sessionId, userId)).FirstOrDefaultAsync(cancellationToken);

    public async Task<List<DialogHistoryEntry>> ListForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var filter = Builders<DialogSession>.Filter.And(
            TenantReadFilter(),
            Builders<DialogSession>.Filter.Eq(session => session.UserId, userId));
        var sort = Builders<DialogSession>.Sort.Descending(session => session.CreatedAt);

        return await _sessions.Find(filter).Sort(sort)
            .Project(session => new DialogHistoryEntry(
                session.Id, session.BundleId, session.ModeId, session.Status,
                (session.Messages ?? new List<DialogMessage>()).Count, session.XpEarned,
                session.CreatedAt, session.CompletedAt,
                session.BuyerProfile!.Scenario!.Title, session.BuyerProfile.Scenario.Industry,
                (session.Feedback!.TrainingPlan ?? Array.Empty<TrainingPlanStep>()).FirstOrDefault()!.Title))
            .ToListAsync(cancellationToken);
    }

    public async Task AppendMessagesAsync(
        string sessionId,
        Guid userId,
        IReadOnlyCollection<DialogMessage> messages,
        int expectedMessageCount,
        CancellationToken cancellationToken = default)
    {
        var result = await _sessions.UpdateOneAsync(
            ActiveTranscript(sessionId, userId, expectedMessageCount),
            Builders<DialogSession>.Update.PushEach(session => session.Messages, messages),
            cancellationToken: cancellationToken);
        EnsureCurrent(result);
    }

    public async Task AbandonAsync(
        string sessionId,
        Guid userId,
        int expectedMessageCount,
        CancellationToken cancellationToken = default)
    {
        var result = await _sessions.UpdateOneAsync(
            ActiveTranscript(sessionId, userId, expectedMessageCount),
            Builders<DialogSession>.Update
                .Set(session => session.Status, DialogSessionStatus.Abandoned)
                .Set(session => session.XpEarned, 0)
                .Set(session => session.CompletedAt, DateTime.UtcNow),
            cancellationToken: cancellationToken);
        EnsureCurrent(result);
    }

    public async Task<IReadOnlyList<string>> RecentSkillsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var filter = Builders<DialogSession>.Filter.And(
            TenantWriteFilter(),
            Builders<DialogSession>.Filter.Eq(session => session.UserId, userId),
            Builders<DialogSession>.Filter.Eq(session => session.Status, DialogSessionStatus.Completed),
            Builders<DialogSession>.Filter.Exists("feedback.trainingPlan.0.skill"));
        var skills = await _sessions.Find(filter)
            .SortByDescending(session => session.CompletedAt)
            .ThenByDescending(session => session.CreatedAt)
            .Limit(5)
            .Project(session => session.Feedback!.TrainingPlan.First().Skill)
            .ToListAsync(cancellationToken);
        return skills.Where(skill => !string.IsNullOrWhiteSpace(skill)).ToArray();
    }

    public async Task<DialogSession?> FindForCompletionAsync(
        string sessionId,
        Guid userId,
        CancellationToken cancellationToken = default)
        => await _sessions.Find(SessionOfUserForWriteFilter(sessionId, userId)).FirstOrDefaultAsync(cancellationToken);

    private static FilterDefinition<DialogSession> Claimable(DateTime now)
    {
        var filters = Builders<DialogSession>.Filter;
        return filters.Eq(session => session.Status, DialogSessionStatus.Completed)
               & filters.Exists(session => session.Feedback!.PendingEvaluation)
               & filters.Type(session => session.Feedback!.PendingEvaluation, BsonType.Document)
               & filters.Ne(session => session.Feedback!.ScoreConfirmed, false)
               & (filters.Eq(session => session.Feedback!.PendingEvaluation!.ClaimUntil, null)
                  | filters.Lte(session => session.Feedback!.PendingEvaluation!.ClaimUntil, now));
    }

    public async Task<ClaimedDialogEvaluation?> TryClaimEvaluationAsync(
        string sessionId, Guid userId, string claimId, CancellationToken cancellationToken = default)
    {
        var owner = SessionOfUserForWriteFilter(sessionId, userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(claimId);
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User id must not be empty.", nameof(userId));
        }

        var now = _clock.GetUtcNow().UtcDateTime;
        var update = Builders<DialogSession>.Update
            .Set(session => session.Feedback!.PendingEvaluation!.ClaimId, claimId)
            .Set(session => session.Feedback!.PendingEvaluation!.ClaimUntil, now.AddMinutes(2));
        var options = new FindOneAndUpdateOptions<DialogSession, ClaimedDialogEvaluation>
        {
            ReturnDocument = ReturnDocument.After,
            Projection = Builders<DialogSession>.Projection.Expression(session => new ClaimedDialogEvaluation(
                session.BundleId, session.ModeId, session.Feedback!.PendingEvaluation!.ModeKey,
                session.Feedback.Score, session.Feedback.PendingEvaluation.RawScore, session.XpEarned, session.Feedback.GeneratedAt))
        };
        return await _sessions.FindOneAndUpdateAsync(owner & Claimable(now), update, options, cancellationToken);
    }

    private FilterDefinition<DialogSession> OwnedClaim(string sessionId, Guid userId, string claimId)
    {
        var owner = SessionOfUserForWriteFilter(sessionId, userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(claimId);
        return owner
               & Builders<DialogSession>.Filter.Eq(session => session.Status, DialogSessionStatus.Completed)
               & Builders<DialogSession>.Filter.Eq(session => session.Feedback!.PendingEvaluation!.ClaimId, claimId);
    }

    public async Task<bool> MarkEvaluationAppliedAsync(
        string sessionId, Guid userId, string claimId, CancellationToken cancellationToken = default)
    {
        var result = await _sessions.UpdateOneAsync(OwnedClaim(sessionId, userId, claimId),
            Builders<DialogSession>.Update.Unset(session => session.Feedback!.PendingEvaluation),
            cancellationToken: cancellationToken);
        return result.MatchedCount == 1;
    }

    public async Task ReleaseEvaluationClaimAsync(
        string sessionId, Guid userId, string claimId, CancellationToken cancellationToken = default)
    {
        var update = Builders<DialogSession>.Update
            .Unset(session => session.Feedback!.PendingEvaluation!.ClaimId)
            .Unset(session => session.Feedback!.PendingEvaluation!.ClaimUntil);
        await _sessions.UpdateOneAsync(OwnedClaim(sessionId, userId, claimId), update, cancellationToken: cancellationToken);
    }

    internal Task EnsurePendingIndexAsync(CancellationToken cancellationToken)
    {
        RequireSystemScan();
        var index = new CreateIndexModel<DialogSession>(
            Builders<DialogSession>.IndexKeys.Ascending(session => session.Status).Ascending(session => session.Id),
            new CreateIndexOptions<DialogSession>
            {
                Name = "dialog_pending_evaluations",
                PartialFilterExpression = Builders<DialogSession>.Filter.Exists(session => session.Feedback!.PendingEvaluation)
            });
        return _sessions.Indexes.CreateOneAsync(index, cancellationToken: cancellationToken);
    }

    /// <summary>Read identifiers only and skip malformed owners without losing the rest of the page.</summary>
    internal async Task<PendingEvaluationPage> FindPendingAsync(
        string? after, int limit, CancellationToken cancellationToken)
    {
        RequireSystemScan();
        var filter = Claimable(_clock.GetUtcNow().UtcDateTime)
                     & Builders<DialogSession>.Filter.Type(session => session.Id, BsonType.ObjectId);
        if (after is not null)
        {
            filter &= Builders<DialogSession>.Filter.Gt(session => session.Id, after);
        }

        var rows = await _sessions.Find(filter)
            .SortBy(session => session.Id)
            .Limit(limit)
            .Project(Builders<DialogSession>.Projection
                .Include(session => session.Id).Include(session => session.OrganizationId).Include(session => session.UserId))
            .ToListAsync(cancellationToken);
        var references = new List<PendingEvaluationReference>(rows.Count);
        foreach (var row in rows)
        {
            if (TryReadId(row, "organizationId", out var organizationId) && TryReadId(row, "userId", out var userId))
            {
                references.Add(new PendingEvaluationReference(row["_id"].AsObjectId.ToString(), organizationId, userId));
            }
        }

        var next = rows.Count == limit ? rows[^1]["_id"].AsObjectId.ToString() : null;
        return new PendingEvaluationPage(references, next, rows.Count - references.Count);

        static bool TryReadId(BsonDocument row, string field, out Guid id)
        {
            id = default;
            return row.TryGetValue(field, out var value) && value.IsString
                   && Guid.TryParseExact(value.AsString, "D", out id) && id != Guid.Empty;
        }
    }

    private void RequireSystemScan()
    {
        if (!_tenantContext.IsSystem || _tenantContext.OrganizationId is not null || _tenantContext.IsPlatformWide)
        {
            throw new InvalidOperationException("Only a dedicated system scope may discover pending evaluations.");
        }
    }

    public async Task<bool> TryCompleteAsync(
        string sessionId,
        Guid userId,
        DialogFeedback feedback,
        int experiencePointsEarned,
        int expectedMessageCount,
        CancellationToken cancellationToken = default)
    {
        var result = await _sessions.UpdateOneAsync(
            ActiveTranscript(sessionId, userId, expectedMessageCount),
            Builders<DialogSession>.Update
                .Set(session => session.Status, DialogSessionStatus.Completed)
                .Set(session => session.Feedback, feedback)
                .Set(session => session.XpEarned, experiencePointsEarned)
                .Set(session => session.CompletedAt, DateTime.UtcNow),
            cancellationToken: cancellationToken);
        return result.MatchedCount == 1;
    }

    private FilterDefinition<DialogSession> ActiveTranscript(string sessionId, Guid userId, int count)
        => Builders<DialogSession>.Filter.And(
            SessionOfUserForWriteFilter(sessionId, userId),
            Builders<DialogSession>.Filter.Eq(session => session.Status, DialogSessionStatus.Active),
            Builders<DialogSession>.Filter.Size(session => session.Messages, count));

    private static void EnsureCurrent(UpdateResult result)
    {
        if (result.MatchedCount != 1)
        {
            throw new InvalidOperationException("Разговор изменился. Откройте его заново, чтобы увидеть последние реплики.");
        }
    }

    public async Task<bool> DeleteForUserAsync(
        string sessionId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var filter = SessionOfUserForWriteFilter(sessionId, userId)
                     & Builders<DialogSession>.Filter.Eq(session => session.Feedback!.PendingEvaluation, null);
        var result = await _sessions.DeleteOneAsync(filter, cancellationToken);
        return result.DeletedCount > 0;
    }

    public async Task<bool> IncrementVoiceSecondsAsync(
        string sessionId,
        Guid userId,
        int seconds,
        CancellationToken cancellationToken = default)
    {
        var result = await _sessions.UpdateOneAsync(
            SessionOfUserForWriteFilter(sessionId, userId),
            Builders<DialogSession>.Update.Inc(session => session.VoiceSeconds, seconds),
            cancellationToken: cancellationToken);

        return result.MatchedCount > 0;
    }

    public async Task<int> SumVoiceSecondsForUserAsync(
        Guid userId,
        DateTime since,
        CancellationToken cancellationToken = default)
    {
        var matchStage = new BsonDocument
        {
            { "userId", userId.ToString() },
            { "createdAt", new BsonDocument("$gte", since) },
            { "voiceSeconds", new BsonDocument("$gt", 0) },
        };
        AddTenantMatch(matchStage);

        var pipeline = new[]
        {
            new BsonDocument("$match", matchStage),
            new BsonDocument("$group", new BsonDocument
            {
                { "_id", BsonNull.Value },
                { "total", new BsonDocument("$sum", "$voiceSeconds") },
            }),
        };

        using var cursor = await _sessions.AggregateAsync<BsonDocument>(pipeline, cancellationToken: cancellationToken);
        var document = await cursor.FirstOrDefaultAsync(cancellationToken);

        return document is null ? 0 : document["total"].ToInt32();
    }

    /// <summary>
    /// Per-user voice totals for the caller's organization.
    ///
    /// <para>
    /// The first stage narrows the aggregation to the organization using the existing
    /// MongoDB compound index. Later stages cannot widen that scope.
    /// Platform staff are the one caller for whom the key is absent, and the admin voice-usage screen is
    /// exactly the screen they need it absent for.
    /// </para>
    /// </summary>
    public async Task<List<DialogSessionVoiceUsage>> AggregateVoiceUsageAsync(
        DateTime dayStart,
        DateTime monthStart,
        CancellationToken cancellationToken = default)
    {
        var matchStage = new BsonDocument
        {
            { "voiceSeconds", new BsonDocument("$gt", 0) },
        };
        AddTenantMatch(matchStage);

        var pipeline = new[]
        {
            new BsonDocument("$match", matchStage),
            new BsonDocument("$group", new BsonDocument
            {
                { "_id", "$userId" },
                { "total", new BsonDocument("$sum", "$voiceSeconds") },
                { "sessionCount", new BsonDocument("$sum", 1) },
                { "lastCallAt", new BsonDocument("$max", "$createdAt") },
                { "daily", new BsonDocument("$sum", new BsonDocument("$cond", new BsonArray
                    {
                        new BsonDocument("$gte", new BsonArray { "$createdAt", dayStart }),
                        "$voiceSeconds",
                        0,
                    })) },
                { "monthly", new BsonDocument("$sum", new BsonDocument("$cond", new BsonArray
                    {
                        new BsonDocument("$gte", new BsonArray { "$createdAt", monthStart }),
                        "$voiceSeconds",
                        0,
                    })) },
            }),
            new BsonDocument("$sort", new BsonDocument("monthly", -1)),
        };

        using var cursor = await _sessions.AggregateAsync<BsonDocument>(pipeline, cancellationToken: cancellationToken);
        var documents = await cursor.ToListAsync(cancellationToken);

        var usageEntries = new List<DialogSessionVoiceUsage>();
        foreach (var document in documents)
        {
            if (!Guid.TryParse(document["_id"].AsString, out var documentUserId))
            {
                continue;
            }

            usageEntries.Add(new DialogSessionVoiceUsage(
                documentUserId,
                document["total"].ToInt32(),
                document["sessionCount"].ToInt32(),
                document["lastCallAt"].ToUniversalTime(),
                document["daily"].ToInt32(),
                document["monthly"].ToInt32()));
        }

        return usageEntries;
    }

    /// <summary>
    /// Phase 40.25. The РОП's list of graded conversations. The tenant filter comes first, as it
    /// does everywhere in this class, so no combination of the optional filters can widen the read.
    /// </summary>
    public async Task<List<DialogSession>> ListGradedForOrganizationAsync(
        Guid? userId,
        Guid? modeId,
        int? maximumScore,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var filters = new List<FilterDefinition<DialogSession>>
        {
            TenantReadFilter(),
            Builders<DialogSession>.Filter.Ne(session => session.Feedback, null),
        };

        if (userId is { } requestedUserId && requestedUserId != Guid.Empty)
        {
            filters.Add(Builders<DialogSession>.Filter.Eq(session => session.UserId, requestedUserId));
        }

        if (modeId is { } requestedModeId && requestedModeId != Guid.Empty)
        {
            filters.Add(Builders<DialogSession>.Filter.Eq(session => session.ModeId, requestedModeId));
        }

        if (maximumScore is { } score)
        {
            filters.Add(Builders<DialogSession>.Filter.Ne(session => session.Feedback!.ScoreConfirmed, false));
            filters.Add(Builders<DialogSession>.Filter.Lte(session => session.Feedback!.Score, score));
        }

        var sort = Builders<DialogSession>.Sort.Descending(session => session.CreatedAt);

        return await _sessions
            .Find(Builders<DialogSession>.Filter.And(filters))
            .Sort(sort)
            .Limit(Math.Clamp(limit, 1, MaximumAdminPageSize))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Phase 40.25. One conversation of this organization, whoever held it. A read, so platform
    /// staff reach it under the same rule as every other read here.
    /// </summary>
    public async Task<DialogSession?> FindForOrganizationAsync(
        string sessionId,
        CancellationToken cancellationToken = default)
    {
        var filter = Builders<DialogSession>.Filter.And(
            TenantReadFilter(),
            Builders<DialogSession>.Filter.Eq(session => session.Id, sessionId));

        return await _sessions.Find(filter).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// One session, for a read. Platform staff may reach across organizations here.
    /// </summary>
    private FilterDefinition<DialogSession> SessionOfUserForReadFilter(string sessionId, Guid userId)
        => SessionOfUser(TenantReadFilter(), sessionId, userId);

    /// <summary>
    /// One session, for an update or a delete. Never reaches across organizations — see
    /// <see cref="TenantWriteFilter"/>.
    /// </summary>
    private FilterDefinition<DialogSession> SessionOfUserForWriteFilter(string sessionId, Guid userId)
        => SessionOfUser(TenantWriteFilter(), sessionId, userId);

    private static FilterDefinition<DialogSession> SessionOfUser(
        FilterDefinition<DialogSession> tenantFilter, string sessionId, Guid userId)
        => Builders<DialogSession>.Filter.And(
            tenantFilter,
            Builders<DialogSession>.Filter.Eq(session => session.Id, sessionId),
            Builders<DialogSession>.Filter.Eq(session => session.UserId, userId));

    /// <summary>
    /// The filter every <b>read</b> in this class starts from — the Mongo counterpart of a policy's
    /// <c>USING</c> clause. Sessions are tenant data, not content: there is no "global session", so
    /// this is plain equality with no null branch.
    ///
    /// <para>
    /// Platform-wide mode (validated Sellevate staff, 2026-08-16) drops the organization instead —
    /// Mongo has no row-level security, so what Postgres expresses as an <c>OR</c> in a policy's
    /// <c>USING</c> clause has to be expressed here. It is still not a bypass of the unset-tenant
    /// rule: a request with neither an organization nor platform mode reaches
    /// <see cref="RequireOrganizationId"/> and throws exactly as before.
    /// </para>
    /// </summary>
    private FilterDefinition<DialogSession> TenantReadFilter()
        => _tenantContext.IsPlatformWide
            ? Builders<DialogSession>.Filter.Empty
            : Builders<DialogSession>.Filter.Eq(session => session.OrganizationId, RequireOrganizationId());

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
    /// 40.14 audit both halves shared one method and a validated administrator could mutate or
    /// delete a document in an organization they never named. Splitting the two is what puts the
    /// asymmetry into code instead of into a comment — and it is what stops the next method added to
    /// this class from inheriting the wrong half silently.
    /// </para>
    /// </summary>
    private FilterDefinition<DialogSession> TenantWriteFilter()
        => Builders<DialogSession>.Filter.Eq(session => session.OrganizationId, RequireOrganizationId());

    /// <summary>
    /// The aggregation-pipeline counterpart of <see cref="TenantReadFilter"/>. The organization
    /// leads the <c>$match</c> stage to use the existing compound index. Platform-wide
    /// reads intentionally omit this key.
    /// </summary>
    private void AddTenantMatch(BsonDocument matchStage)
    {
        if (_tenantContext.IsPlatformWide)
        {
            return;
        }

        matchStage.InsertAt(0, new BsonElement("organizationId", RequireOrganizationId().ToString()));
    }

    /// <summary>
    /// Fails closed and loudly. Returning every session for an unset tenant would be the exact
    /// failure the roadmap names in 40.14; returning none would hide a missing tenant binding behind
    /// an empty history screen, which is how a tenancy bug survives to production. The message
    /// matches <c>TenantSaveChangesInterceptor</c>'s word for word so operators grep once.
    /// </summary>
    private Guid RequireOrganizationId()
        => _tenantContext.OrganizationId
            ?? throw new InvalidOperationException("Organization context is not set.");
}

internal sealed record PendingEvaluationReference(string SessionId, Guid OrganizationId, Guid UserId);
internal sealed record PendingEvaluationPage(IReadOnlyList<PendingEvaluationReference> Items, string? NextId, int InvalidCount);
