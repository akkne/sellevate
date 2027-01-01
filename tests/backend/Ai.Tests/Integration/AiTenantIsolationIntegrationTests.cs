using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MongoDB.Driver;
using Npgsql;
using NUnit.Framework;
using Sellevate.Ai.Eventing;
using Sellevate.Ai.Features.Dialog.Models;
using Sellevate.Ai.Features.Dialog.Services.Abstract;
using Sellevate.Ai.Features.Dialog.Services.Implementation;
using Sellevate.Ai.Features.Quotas.Services.Implementation;
using Sellevate.Ai.Infrastructure.Data;
using Sellevate.Ai.Infrastructure.Mongo;
using Sellevate.Ai.Tests.Helpers;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;
using StackExchange.Redis;

namespace Sellevate.Ai.Tests.Integration;

/// <summary>
/// Exercise the AI schema using a NOBYPASSRLS role, tenant-scoped Mongo sessions and Redis key prefixes.
/// Each run owns a uniquely named database and role and never resets an existing store.
/// </summary>
[TestFixture]
[Category("Integration")]
public class AiTenantIsolationIntegrationTests
{
    private static readonly Guid OrganizationAId = new("a0000000-0000-4000-8000-0000000000a1");
    private static readonly Guid OrganizationBId = new("b0000000-0000-4000-8000-0000000000b2");

    private static readonly Guid GlobalBundleId = new("00000000-0000-4000-8000-0000000000c1");
    private static readonly Guid GlobalModeId = new("00000000-0000-4000-8000-0000000000c2");
    private static readonly Guid OrganizationABundleId = new("a0000000-0000-4000-8000-0000000000c1");
    private static readonly Guid OrganizationAModeId = new("a0000000-0000-4000-8000-0000000000c2");
    private static readonly Guid OrganizationBBundleId = new("b0000000-0000-4000-8000-0000000000c1");
    private static readonly Guid OrganizationBModeId = new("b0000000-0000-4000-8000-0000000000c2");

    private static readonly Guid OrganizationAUserId = new("a0000000-0000-4000-8000-0000000000f1");
    private static readonly Guid OrganizationBUserId = new("b0000000-0000-4000-8000-0000000000f2");

    private bool _isPostgresReachable;
    private bool _isMongoReachable;
    private IConnectionMultiplexer? _redis;

    private string _organizationASessionId = string.Empty;
    private string _organizationBSessionId = string.Empty;

    [OneTimeSetUp]
    public async Task OneTimeSetUpAsync()
    {
        _isPostgresReachable = await LocalAiStoreTestSettings.IsPostgresReachableAsync();
        _isMongoReachable = await LocalAiStoreTestSettings.IsMongoReachableAsync();
        _redis = await LocalAiStoreTestSettings.TryConnectRedisAsync();

        if (_isPostgresReachable)
        {
            await SetUpPostgresAsync();
        }

        if (_isMongoReachable)
        {
            await SetUpMongoAsync();
        }
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDownAsync()
    {
        if (_isPostgresReachable)
        {
            try
            {
                await using var maintenanceConnection = new NpgsqlConnection(LocalAiStoreTestSettings.AdminConnectionString());
                await maintenanceConnection.OpenAsync();
                await ExecuteAsync(maintenanceConnection, $"""
                    SELECT pg_terminate_backend(pid) FROM pg_stat_activity
                    WHERE datname = '{LocalAiStoreTestSettings.TestDatabaseName}' AND pid <> pg_backend_pid();
                    """);
                await ExecuteAsync(maintenanceConnection, $"DROP DATABASE IF EXISTS {LocalAiStoreTestSettings.TestDatabaseName};");
                await ExecuteAsync(maintenanceConnection, $"DROP ROLE IF EXISTS {LocalAiStoreTestSettings.ApplicationRoleName};");
            }
            catch
            {
            }
        }

        if (_isMongoReachable)
        {
            try
            {
                await new MongoClient(LocalAiStoreTestSettings.MongoConnectionString())
                    .DropDatabaseAsync(LocalAiStoreTestSettings.MongoDatabaseName);
            }
            catch
            {
            }
        }

        if (_redis is not null)
        {
            try
            {
                var database = _redis.GetDatabase();
                foreach (var organizationId in new[] { OrganizationAId, OrganizationBId })
                {
                    await database.KeyDeleteAsync(VerdictKey(organizationId));
                    await database.KeyDeleteAsync(VoiceQuotaKey(organizationId));
                }
            }
            catch
            {
            }

            await _redis.CloseAsync();
            _redis.Dispose();
        }
    }

    /// <summary>A minimal SQL subscriber in this fixture's disposable database.</summary>
    private sealed class GradeSubscriber : LocalEventHandler
    {
        public int Attempts { get; private set; }

        protected override IReadOnlyCollection<string> Topics => [BuildingBlocks.Eventing.Topics.DialogEvaluated];

        protected override async Task HandleAsync(EventEnvelope envelope, IServiceProvider scopedServices,
            CancellationToken cancellationToken)
        {
            var grade = envelope.DataAs<DialogEvaluatedEvent>()!;
            var database = scopedServices.GetRequiredService<AiDbContext>();
            var organization = scopedServices.GetRequiredService<ITenantContext>().OrganizationId;
            await database.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO ai.test_dialog_grades (organization_id, user_id, session_id, xp)
                VALUES (current_setting('app.organization_id')::uuid, {grade.UserId}, {grade.SessionId}, {grade.XpEarned})
                ON CONFLICT DO NOTHING
                """, cancellationToken);
            if (organization != envelope.OrganizationId || ++Attempts == 1)
            {
                throw new TimeoutException("Rollback after the subscriber write");
            }
        }
    }

    private sealed class LostAcknowledgement(DialogEventPublisher publisher, GradeSubscriber subscriber) : IDialogEventPublisher
    {
        public async Task PublishEvaluatedAsync(DialogEvaluatedEvent payload, CancellationToken cancellationToken = default)
        {
            await publisher.PublishEvaluatedAsync(payload, cancellationToken);
            if (subscriber.Attempts == 2)
            {
                throw new TimeoutException("Committed but unacknowledged");
            }
        }
    }

    [Test]
    public async Task Recovery_retries_failed_and_ambiguous_SQL_commits_with_the_same_tenant_user_and_session()
    {
        SkipIfPostgresIsNotReachable();
        SkipIfMongoIsNotReachable();
        await using var connection = new NpgsqlConnection(
            LocalAiStoreTestSettings.AdminConnectionString(LocalAiStoreTestSettings.TestDatabaseName));
        await connection.OpenAsync();
        await ExecuteAsync(connection, $"""
            CREATE TABLE ai.test_dialog_grades (
                organization_id uuid NOT NULL, user_id uuid NOT NULL, session_id text NOT NULL, xp integer NOT NULL,
                PRIMARY KEY (organization_id, user_id, session_id));
            GRANT INSERT, SELECT ON ai.test_dialog_grades TO {LocalAiStoreTestSettings.ApplicationRoleName};
            """);

        var repository = CreateSessionRepository(OrganizationAId);
        var session = new DialogSession
        {
            UserId = Guid.NewGuid(),
            BundleId = OrganizationABundleId,
            ModeId = OrganizationAModeId,
            Status = DialogSessionStatus.Completed,
            XpEarned = 21,
            Feedback = new DialogFeedback { ScoreConfirmed = true, Score = 7, PendingEvaluation = new("test-mode", 30) }
        };
        await repository.InsertAsync(session);
        var subscriber = new GradeSubscriber();
        await using var host = AiTestHost.Build(true, LocalAiStoreTestSettings.ApplicationRoleConnectionString(), services =>
        {
            services.AddSingleton(CreateMongoContext());
            services.AddSingleton<LocalEventHandler>(subscriber);
            services.AddSingleton(subscriber);
            services.AddScoped<DialogEventPublisher>();
            services.AddScoped<IDialogEventPublisher, LostAcknowledgement>();
        });
        var recovery = host.GetServices<IHostedService>().OfType<DialogEvaluationRecovery>().Single();

        await using var query = new NpgsqlCommand("""
            SELECT COALESCE(SUM(xp), 0) FROM ai.test_dialog_grades
            WHERE organization_id = @organization AND user_id = @user AND session_id = @session
            """, connection);
        query.Parameters.AddWithValue("organization", OrganizationAId);
        query.Parameters.AddWithValue("user", session.UserId);
        query.Parameters.AddWithValue("session", session.Id);

        await recovery.ReconcileAsync(default);
        (await query.ExecuteScalarAsync()).Should().Be(0L);
        (await repository.FindForCompletionAsync(session.Id, session.UserId))!.Feedback!.PendingEvaluation.Should().NotBeNull();
        await recovery.ReconcileAsync(default);
        (await query.ExecuteScalarAsync()).Should().Be(21L);
        (await repository.FindForCompletionAsync(session.Id, session.UserId))!.Feedback!.PendingEvaluation.Should().NotBeNull();
        await recovery.ReconcileAsync(default);
        await recovery.ReconcileAsync(default);
        (await query.ExecuteScalarAsync()).Should().Be(21L);
        (await repository.FindForCompletionAsync(session.Id, session.UserId))!.Feedback!.PendingEvaluation.Should().BeNull();
        subscriber.Attempts.Should().Be(3);
    }

    [Test]
    public async Task Local_handlers_write_into_the_originating_transaction_and_publish_weights_only_after_commit()
    {
        SkipIfPostgresIsNotReachable();
        await using var host = AiTestHost.Build(postgres: LocalAiStoreTestSettings.ApplicationRoleConnectionString());
        await using var scope = host.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().SetOrganization(OrganizationAId);
        var database = services.GetRequiredService<AiDbContext>();
        var publisher = services.GetRequiredService<IEventPublisher>();
        var weights = services.GetRequiredService<IDialogScoringWeightsProvider>();
        var user = new UserRegisteredEvent(Guid.NewGuid(), "ai@example.test", "Пользователь", null);
        var profile = new OrganizationProfileUpdatedEvent(OrganizationAId, "Продукт", null, null,
            "[]", "[]", "{}", "[]", DateTime.UtcNow);
        var updated = new GamificationDialogWeightsUpdatedEvent(10, 20, 30, 40, 1.5);
        var initial = weights.Current;

        async Task PublishAllAsync()
        {
            await publisher.PublishAsync(Topics.UserRegistered, user);
            await publisher.PublishAsync(Topics.OrganizationProfileUpdated, profile, organizationId: OrganizationAId);
            await publisher.PublishAsync(Topics.GamificationDialogWeightsUpdated, updated);
        }

        await using (var transaction = await database.Database.BeginTransactionAsync())
        {
            await PublishAllAsync();
            weights.Current.Should().Be(initial);
            (await database.UserReplicas.AnyAsync(item => item.UserId == user.UserId)).Should().BeTrue();
            (await database.OrganizationProfileReplicas.AnyAsync(item => item.Product == profile.Product)).Should().BeTrue();
            await transaction.RollbackAsync();
        }

        weights.Current.Should().Be(initial);
        await using (var transaction = await database.Database.BeginTransactionAsync())
        {
            (await database.UserReplicas.AnyAsync(item => item.UserId == user.UserId)).Should().BeFalse();
            (await database.OrganizationProfileReplicas.AnyAsync(item => item.Product == profile.Product)).Should().BeFalse();
            await PublishAllAsync();
            weights.Current.Should().Be(initial);
            await transaction.CommitAsync();
        }

        weights.Current.Should().Be(new DialogScoringWeights(10, 20, 30, 40, 1.5));
        await using var other = CreateApplicationContext(OrganizationBId);
        await using var read = await other.Database.BeginTransactionAsync();
        (await other.OrganizationProfileReplicas.IgnoreQueryFilters().AnyAsync(item => item.OrganizationId == OrganizationAId))
            .Should().BeFalse();
        await read.CommitAsync();
    }

    [Test]
    public async Task Global_dialog_library_stays_visible_to_both_organizations()
    {
        SkipIfPostgresIsNotReachable();

        var visibleToA = await ReadVisibleBundleIdsAsync(OrganizationAId);
        var visibleToB = await ReadVisibleBundleIdsAsync(OrganizationBId);

        visibleToA.Should().BeEquivalentTo(new[] { GlobalBundleId, OrganizationABundleId });
        visibleToB.Should().BeEquivalentTo(new[] { GlobalBundleId, OrganizationBBundleId });
    }

    /// <summary>
    /// The query filter is convenience; the policy is the boundary. Stripping the filter on purpose
    /// is the only way to tell which one is actually doing the work.
    /// </summary>
    [Test]
    public async Task Row_level_security_hides_the_other_organization_even_with_query_filters_ignored()
    {
        SkipIfPostgresIsNotReachable();

        await using var context = CreateApplicationContext(OrganizationAId);
        await using var transaction = await context.Database.BeginTransactionAsync();

        var bundleIds = await context.DialogBundles
            .IgnoreQueryFilters()
            .Select(bundle => bundle.Id)
            .ToListAsync();

        bundleIds.Should().NotContain(OrganizationBBundleId);

        await transaction.CommitAsync();
    }

    [Test]
    public async Task Application_role_uses_only_the_AI_schema_for_application_tables()
    {
        SkipIfPostgresIsNotReachable();
        await using var connection = new NpgsqlConnection(LocalAiStoreTestSettings.ApplicationRoleConnectionString());
        await connection.OpenAsync();
        await using var query = new NpgsqlCommand("""
            SELECT current_schema() = 'ai'
                AND current_setting('search_path') = 'ai'
                AND to_regclass('ai."__EFMigrationsHistory"') IS NOT NULL
                AND NOT has_schema_privilege('public', 'USAGE')
            """, connection);

        (await query.ExecuteScalarAsync()).Should().Be(true);
    }

    [Test]
    public async Task Raw_sql_cannot_reach_the_other_organizations_modes()
    {
        SkipIfPostgresIsNotReachable();

        await using var context = CreateApplicationContext(OrganizationAId);
        await using var transaction = await context.Database.BeginTransactionAsync();

        var reachableModeIds = await context.Database
            .SqlQuery<Guid>($"SELECT \"Id\" FROM \"DialogModes\"")
            .ToListAsync();

        reachableModeIds.Should().Contain(GlobalModeId);
        reachableModeIds.Should().Contain(OrganizationAModeId);
        reachableModeIds.Should().NotContain(OrganizationBModeId);

        await transaction.CommitAsync();
    }

    [Test]
    public async Task Writing_a_mode_into_another_organization_is_refused_by_the_policy()
    {
        SkipIfPostgresIsNotReachable();

        await using var context = CreateApplicationContext(OrganizationAId);

        context.DialogModes.Add(new DialogMode
        {
            Id = Guid.NewGuid(),
            OrganizationId = OrganizationBId,
            BundleId = OrganizationBBundleId,
            Key = "smuggled",
            Title = "Smuggled",
            Description = "Should never land",
            ChatSystemPrompt = "x",
            FeedbackSystemPrompt = "x",
        });

        var act = async () => await context.SaveChangesAsync();

        await act.Should().ThrowAsync<DbUpdateException>(
            "the content policy's WITH CHECK refuses a row whose organization is neither NULL nor the "
            + "current one, whatever the application believes");
    }

    [Test]
    public async Task One_organizations_sessions_are_invisible_to_another()
    {
        SkipIfMongoIsNotReachable();

        var repositoryForA = CreateSessionRepository(OrganizationAId);
        var repositoryForB = CreateSessionRepository(OrganizationBId);

        var sessionsVisibleToA = await repositoryForA.ListForUserAsync(OrganizationAUserId);
        var sessionsVisibleToB = await repositoryForB.ListForUserAsync(OrganizationBUserId);

        sessionsVisibleToA.Should().ContainSingle().Which.Id.Should().Be(_organizationASessionId);
        sessionsVisibleToB.Should().ContainSingle().Which.Id.Should().Be(_organizationBSessionId);
    }

    /// <summary>
    /// The important one. Knowing the session id and the user id of another organization's session
    /// — both of which travel in URLs — must not be enough to read it, because in Mongo the
    /// repository is the only thing standing between the two.
    /// </summary>
    [Test]
    public async Task Knowing_another_organizations_session_id_is_not_enough_to_read_it()
    {
        SkipIfMongoIsNotReachable();

        var repositoryForB = CreateSessionRepository(OrganizationBId);

        var stolen = await repositoryForB.FindForUserAsync(_organizationASessionId, OrganizationAUserId);

        stolen.Should().BeNull();
    }

    [Test]
    public async Task Writes_and_deletes_cannot_reach_another_organizations_session()
    {
        SkipIfMongoIsNotReachable();

        var repositoryForA = CreateSessionRepository(OrganizationAId);
        var original = await repositoryForA.FindForUserAsync(_organizationASessionId, OrganizationAUserId);
        original.Should().NotBeNull();
        var repositoryForB = CreateSessionRepository(OrganizationBId);

        var incremented = await repositoryForB.IncrementVoiceSecondsAsync(_organizationASessionId, OrganizationAUserId, 60);
        var deleted = await repositoryForB.DeleteForUserAsync(_organizationASessionId, OrganizationAUserId);

        incremented.Should().BeFalse();
        deleted.Should().BeFalse();

        var session = await repositoryForA.FindForUserAsync(_organizationASessionId, OrganizationAUserId);

        session.Should().NotBeNull();
        session!.VoiceSeconds.Should().Be(original!.VoiceSeconds);
    }

    [Test]
    public async Task Voice_usage_aggregation_never_totals_across_organizations()
    {
        SkipIfMongoIsNotReachable();

        var repositoryForA = CreateSessionRepository(OrganizationAId);
        await repositoryForA.IncrementVoiceSecondsAsync(_organizationASessionId, OrganizationAUserId, 120);

        var now = DateTime.UtcNow;
        var usageForB = await CreateSessionRepository(OrganizationBId)
            .AggregateVoiceUsageAsync(now.AddDays(-1), now.AddDays(-30));

        usageForB.Should().NotContain(entry => entry.UserId == OrganizationAUserId);
    }

    [Test]
    public async Task An_unset_tenant_reading_sessions_raises_instead_of_returning_everything()
    {
        SkipIfMongoIsNotReachable();

        var unscopedRepository = new DialogSessionRepository(CreateMongoContext(), new TenantContext());

        var act = async () => await unscopedRepository.ListForUserAsync(OrganizationAUserId);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Organization context is not set.");
    }

    [Test]
    public async Task Two_organizations_never_read_each_others_cached_verdict()
    {
        SkipIfRedisIsNotReachable();

        var database = _redis!.GetDatabase();
        await database.StringSetAsync(VerdictKey(OrganizationAId), "ok", TimeSpan.FromMinutes(5));

        var readBackByB = await database.StringGetAsync(VerdictKey(OrganizationBId));

        readBackByB.HasValue.Should().BeFalse(
            "the verdict cache key is namespaced by organization, so B's lookup of the same scenario text misses");
    }

    [Test]
    public async Task Voice_quota_keys_do_not_collide_across_organizations()
    {
        SkipIfRedisIsNotReachable();

        var database = _redis!.GetDatabase();
        await database.StringSetAsync(VoiceQuotaKey(OrganizationAId), "1", TimeSpan.FromMinutes(5));

        var seenByB = await database.KeyExistsAsync(VoiceQuotaKey(OrganizationBId));

        seenByB.Should().BeFalse(
            "one organization using its voice allowance must not count against another organization");
    }

    private static async Task SetUpPostgresAsync()
    {
        await using (var maintenanceConnection = new NpgsqlConnection(LocalAiStoreTestSettings.AdminConnectionString()))
        {
            await maintenanceConnection.OpenAsync();
            await ExecuteAsync(maintenanceConnection, $"CREATE DATABASE {LocalAiStoreTestSettings.TestDatabaseName};");
            await ExecuteAsync(maintenanceConnection, $"""
                CREATE ROLE {LocalAiStoreTestSettings.ApplicationRoleName}
                    WITH LOGIN PASSWORD '{LocalAiStoreTestSettings.ApplicationRolePassword}'
                    NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS;
                """);
            await ExecuteAsync(maintenanceConnection, $"""
                GRANT CONNECT ON DATABASE {LocalAiStoreTestSettings.TestDatabaseName}
                    TO {LocalAiStoreTestSettings.ApplicationRoleName};
                """);
        }

        await using (var migrationContext = CreateAdminContext())
        {
            await migrationContext.Database.MigrateAsync();
        }

        await using var testDatabaseConnection = new NpgsqlConnection(
            LocalAiStoreTestSettings.AdminConnectionString(LocalAiStoreTestSettings.TestDatabaseName));
        await testDatabaseConnection.OpenAsync();

        await ExecuteAsync(testDatabaseConnection, $"""
            REVOKE ALL ON SCHEMA public FROM PUBLIC;
            GRANT USAGE ON SCHEMA ai TO {LocalAiStoreTestSettings.ApplicationRoleName};
            GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA ai
                TO {LocalAiStoreTestSettings.ApplicationRoleName};
            GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA ai
                TO {LocalAiStoreTestSettings.ApplicationRoleName};
            """);

        await SeedDialogLibraryAsync(testDatabaseConnection);
    }

    /// <summary>
    /// Seeds one global row and one row per organization, as the database owner. The owner bypasses
    /// nothing, but it is allowed to write on both sides of the boundary — which the fixture needs,
    /// because it has to create the very data the application role must then fail to see. Reads run as
    /// the throwaway NOBYPASSRLS role instead.
    /// </summary>
    private static async Task SeedDialogLibraryAsync(NpgsqlConnection connection)
    {
        await InsertBundleAsync(connection, GlobalBundleId, organizationId: null, "Global");
        await InsertBundleAsync(connection, OrganizationABundleId, OrganizationAId, "A");
        await InsertBundleAsync(connection, OrganizationBBundleId, OrganizationBId, "B");

        await InsertModeAsync(connection, GlobalModeId, organizationId: null, GlobalBundleId, "global-mode");
        await InsertModeAsync(connection, OrganizationAModeId, OrganizationAId, OrganizationABundleId, "a-mode");
        await InsertModeAsync(connection, OrganizationBModeId, OrganizationBId, OrganizationBBundleId, "b-mode");
    }

    private static async Task InsertBundleAsync(
        NpgsqlConnection connection,
        Guid bundleId,
        Guid? organizationId,
        string title)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO "DialogBundles"
                ("Id", "OrganizationId", "SkillId", "Title", "Description", "IconEmoji",
                 "SortOrder", "IsActive", "IsHidden", "CreatedAt", "UpdatedAt")
            VALUES (@id, @organizationId, @skillId, @title, @title, '🎯', 0, true, false, now(), now());
            """;
        command.Parameters.AddWithValue("id", bundleId);
        command.Parameters.AddWithValue("organizationId", (object?)organizationId ?? DBNull.Value);
        command.Parameters.AddWithValue("skillId", Guid.NewGuid());
        command.Parameters.AddWithValue("title", title);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task InsertModeAsync(
        NpgsqlConnection connection,
        Guid modeId,
        Guid? organizationId,
        Guid bundleId,
        string key)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO "DialogModes"
                ("Id", "OrganizationId", "BundleId", "Key", "Title", "Description",
                 "ChatSystemPrompt", "FeedbackSystemPrompt", "SortOrder", "IsActive",
                 "VoiceEnabled", "CreatedAt", "UpdatedAt")
            VALUES (@id, @organizationId, @bundleId, @key, @key, @key, 'chat', 'feedback',
                    0, true, false, now(), now());
            """;
        command.Parameters.AddWithValue("id", modeId);
        command.Parameters.AddWithValue("organizationId", (object?)organizationId ?? DBNull.Value);
        command.Parameters.AddWithValue("bundleId", bundleId);
        command.Parameters.AddWithValue("key", key);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// Seeds both organizations' sessions <b>through the repository</b>, never as hand-written documents.
    ///
    /// <para>
    /// That is the load-bearing choice in this fixture. Mongo has no query filter and no row-level
    /// security, so <see cref="DialogSessionRepository"/> stamping the organization on write is the
    /// entire boundary. Seeding documents by hand would stamp them correctly no matter what the
    /// repository does — every isolation assertion below would keep passing while the thing they exist
    /// to protect had stopped working.
    /// </para>
    /// </summary>
    private async Task SetUpMongoAsync()
    {
        var organizationASession = new DialogSession
        {
            UserId = OrganizationAUserId,
            BundleId = OrganizationABundleId,
            ModeId = OrganizationAModeId,
        };
        await CreateSessionRepository(OrganizationAId).InsertAsync(organizationASession);
        _organizationASessionId = organizationASession.Id;

        var organizationBSession = new DialogSession
        {
            UserId = OrganizationBUserId,
            BundleId = OrganizationBBundleId,
            ModeId = OrganizationBModeId,
        };
        await CreateSessionRepository(OrganizationBId).InsertAsync(organizationBSession);
        _organizationBSessionId = organizationBSession.Id;
    }

    private static AiDbContext CreateAdminContext()
    {
        var tenantContext = new TenantContext();
        tenantContext.EnterSystemMode();

        var options = new DbContextOptionsBuilder<AiDbContext>();
        options.UseModulePostgres<AiDbContext>(LocalAiStoreTestSettings.AdminConnectionString(LocalAiStoreTestSettings.TestDatabaseName));

        return new AiDbContext(options.Options, tenantContext);
    }

    private static AiDbContext CreateApplicationContext(Guid organizationId)
    {
        var tenantContext = new TenantContext();
        tenantContext.SetOrganization(organizationId);

        var options = new DbContextOptionsBuilder<AiDbContext>();
        options.UseModulePostgres<AiDbContext>(LocalAiStoreTestSettings.ApplicationRoleConnectionString())
            .AddInterceptors(
                new TenantSaveChangesInterceptor(tenantContext),
                new TenantConnectionInterceptor(tenantContext));

        return new AiDbContext(options.Options, tenantContext);
    }

    private static MongoDbContext CreateMongoContext()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mongo:DatabaseName"] = LocalAiStoreTestSettings.MongoDatabaseName,
            })
            .Build();

        return new MongoDbContext(new MongoClient(LocalAiStoreTestSettings.MongoConnectionString()), configuration);
    }

    private static IDialogSessionRepository CreateSessionRepository(Guid organizationId)
    {
        var tenantContext = new TenantContext();
        tenantContext.SetOrganization(organizationId);

        return new DialogSessionRepository(CreateMongoContext(), tenantContext);
    }

    private static async Task<List<Guid>> ReadVisibleBundleIdsAsync(Guid organizationId)
    {
        await using var context = CreateApplicationContext(organizationId);
        await using var transaction = await context.Database.BeginTransactionAsync();

        var bundleIds = await context.DialogBundles.Select(bundle => bundle.Id).ToListAsync();

        await transaction.CommitAsync();
        return bundleIds;
    }

    /// <summary>
    /// The shape ScenarioValidationService writes, with the fixture's own prefix so teardown can
    /// delete exactly these keys and nothing the developer's stack owns.
    /// </summary>
    private static string VerdictKey(Guid organizationId)
        => $"{LocalAiStoreTestSettings.RedisKeyPrefix}org:{organizationId}:dialog:scenario-validation:v1:deadbeef";

    private static string VoiceQuotaKey(Guid organizationId)
        => LocalAiStoreTestSettings.RedisKeyPrefix + AiVoiceQuotaKeys.Month(organizationId, DateTime.UnixEpoch);

    private static async Task ExecuteAsync(NpgsqlConnection connection, string commandText)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = commandText;
        await command.ExecuteNonQueryAsync();
    }

    private void SkipIfPostgresIsNotReachable()
    {
        if (!_isPostgresReachable)
        {
            Assert.Ignore("No local Postgres on the dev-infra port; skipping the AI schema RLS isolation checks.");
        }
    }

    private void SkipIfMongoIsNotReachable()
    {
        if (!_isMongoReachable)
        {
            Assert.Ignore("No local Mongo on the dev-infra port; skipping the dialog-session isolation checks.");
        }
    }

    private void SkipIfRedisIsNotReachable()
    {
        if (_redis is null)
        {
            Assert.Ignore("No local Redis on the dev-infra port; skipping the Redis key-namespacing checks.");
        }
    }
}
