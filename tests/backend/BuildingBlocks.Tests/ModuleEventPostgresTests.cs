using System.Data.Common;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NUnit.Framework;
using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.BuildingBlocks.Tests.Tenancy.Support;

namespace Sellevate.BuildingBlocks.Tests;

/// <summary>Exercises EF save callbacks and actual commits with two independently configured schemas.</summary>
[TestFixture]
public sealed partial class ModuleEventPostgresTests
{
    private sealed class Row
    {
        public Guid Id { get; set; }
        public string Kind { get; set; } = "";
    }

    private abstract class ModuleContext(DbContextOptions options, string schema) : DbContext(options)
    {
        public DbSet<Row> Rows => Set<Row>();

        protected override void OnModelCreating(ModelBuilder builder)
            => builder.Entity<Row>().ToTable("rows", schema).HasKey(row => new { row.Id, row.Kind });
    }

    private sealed class Origin(DbContextOptions<Origin> options) : ModuleContext(options, Schema), IModuleDbContext
    {
        public static string Schema => "origin";
    }

    private sealed class Projection(DbContextOptions<Projection> options) : ModuleContext(options, Schema), IModuleDbContext
    {
        public static string Schema => "projection";
    }

    private readonly string _database = $"module_events_{Guid.NewGuid():N}";
    private bool _created;
    private string ConnectionString => new NpgsqlConnectionStringBuilder(
        LocalPostgresTestSettings.AdminConnectionString(_database))
    { Pooling = false }.ConnectionString;

    [OneTimeSetUp]
    public async Task SetUpDatabase()
    {
        if (!await LocalPostgresTestSettings.IsReachableAsync())
        {
            Assert.Ignore("PostgreSQL is unavailable. Set LOCAL_POSTGRES_PORT to run the module transaction tests.");
        }

        await ExecuteAdminAsync($"CREATE DATABASE {_database}");
        _created = true;
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            CREATE SCHEMA origin;
            CREATE SCHEMA projection;
            CREATE TABLE origin.rows (
                "Id" uuid NOT NULL, "Kind" text NOT NULL,
                xid bigint NOT NULL DEFAULT txid_current(),
                organization text DEFAULT current_setting('app.organization_id', true),
                platform text DEFAULT current_setting('app.platform_mode', true),
                PRIMARY KEY ("Id", "Kind")
            );
            CREATE TABLE projection.rows (LIKE origin.rows INCLUDING ALL);
            """, connection);
        await command.ExecuteNonQueryAsync();
    }

    [OneTimeTearDown]
    public async Task TearDownDatabase()
    {
        if (_created)
        {
            foreach (var system in new[] { false, true })
            {
                await using var pool = new NpgsqlConnection(PostgresConnectionStrings.Workload(Configuration(), system));
                NpgsqlConnection.ClearPool(pool);
            }

            await ExecuteAdminAsync($"DROP DATABASE {_database}");
        }
    }

    private static async Task ExecuteAdminAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(LocalPostgresTestSettings.AdminConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private sealed record Stored(string Kind, long Transaction, string? Organization, string? Platform);

    private async Task<List<Stored>> ReadCommittedAsync(Guid id)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT "Kind", xid, organization, platform FROM origin.rows WHERE "Id" = $1
            UNION ALL
            SELECT "Kind", xid, organization, platform FROM projection.rows WHERE "Id" = $1;
            """, connection);
        command.Parameters.AddWithValue(id);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<Stored>();
        while (await reader.ReadAsync())
        {
            rows.Add(new Stored(reader.GetString(0), reader.GetInt64(1),
                reader[2] as string, reader[3] as string));
        }

        return rows;
    }

    private IConfiguration Configuration()
        => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = new NpgsqlConnectionStringBuilder(ConnectionString)
            { ApplicationName = "runtime", Pooling = true, Timeout = 1 }.ConnectionString,
            ["ConnectionStrings:PostgresSystem"] = new NpgsqlConnectionStringBuilder(ConnectionString)
            { ApplicationName = "system-job", Pooling = true, Timeout = 1 }.ConnectionString,
            ["Database:ApplicationPoolSize"] = "1",
            ["Database:SystemPoolSize"] = "1",
        }).Build();

    private ServiceProvider Build(params LocalEventHandler[] handlers)
        => BuildWithProbe(null, handlers);

    private ServiceProvider BuildWithProbe(IDbTransactionInterceptor? probe, params LocalEventHandler[] handlers)
    {
        var configuration = Configuration();
        var services = new ServiceCollection()
            .AddSellevateTenancy()
            .AddSellevateEventing(configuration)
            .AddModuleDbContext<Origin>((provider, options) =>
            {
                options.UseModulePostgres<Origin>(provider, configuration)
                    .AddInterceptors(provider.GetRequiredService<TenantConnectionInterceptor>());
                if (probe is not null)
                {
                    options.AddInterceptors(probe);
                }
            })
            .AddModuleDbContext<Projection>((provider, options) => options.UseModulePostgres<Projection>(provider, configuration)
                .AddInterceptors(provider.GetRequiredService<TenantConnectionInterceptor>()));
        foreach (var handler in handlers)
        {
            services.AddSingleton(handler);
        }

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    private static async Task SaveAsync(IServiceProvider services, Guid id, Guid? organizationId = null,
        CancellationToken cancellationToken = default)
    {
        var source = services.GetRequiredService<Origin>();
        source.Rows.Add(new Row { Id = id, Kind = "source" });
        services.GetRequiredService<IModuleEvents>().Raise(Topics.DialogEvaluated, id, organizationId);
        await source.SaveChangesAsync(cancellationToken);
    }

    private static TestEventHandler WriteProjection()
        => new(Topics.DialogEvaluated, async (envelope, services, token) =>
        {
            var id = envelope.DataAs<Guid>();
            var projection = services.GetRequiredService<Projection>();
            projection.Rows.Add(new Row { Id = id, Kind = "projection" });
            services.GetRequiredService<IModuleEvents>().Raise(Topics.XpGranted, id);
            await projection.SaveChangesAsync(token);
        });

    private static TestEventHandler NestedProjection(bool fail = false)
        => new(Topics.XpGranted, async (envelope, services, token) =>
        {
            var id = envelope.DataAs<Guid>();
            var projection = services.GetRequiredService<Projection>();
            (await projection.Rows.AnyAsync(row => row.Id == id && row.Kind == "projection", token))
                .Should().BeTrue("the previous handler has saved the projection in this transaction");
            projection.Rows.Add(new Row { Id = id, Kind = "nested" });
            await projection.SaveChangesAsync(token);
            if (fail)
            {
                throw new InvalidOperationException("Nested projection failed");
            }
        });

    [TestCase(true)]
    [TestCase(false)]
    public async Task Save_DispatchesAfterSqlAndDefersNestedEffectsUntilCommit(bool explicitTransaction)
    {
        var id = Guid.NewGuid();
        var organization = Guid.NewGuid();
        var calls = new List<(Guid? Organization, int VisibleRows, bool HasTransaction)>();
        DbTransaction? callbackTransaction = null;
        await using var provider = Build(
            new TestEventHandler(Topics.DialogEvaluated, async (_, services, token) =>
            {
                var origin = services.GetRequiredService<Origin>();
                callbackTransaction = origin.Database.CurrentTransaction!.GetDbTransaction();
                (await origin.Rows.AnyAsync(row => row.Id == id, token)).Should().BeTrue();
                services.GetRequiredService<ITenantContext>().OrganizationId.Should().Be(organization);
            }),
            WriteProjection(), NestedProjection(),
            new TestEventHandler(Topics.XpGranted, async (_, services, _) =>
            {
                var tenant = services.GetRequiredService<ITenantContext>();
                var database = services.GetRequiredService<Projection>();
                calls.Add((tenant.OrganizationId, (await ReadCommittedAsync(id)).Count,
                    database.Database.CurrentTransaction is not null));
            }, afterCommit: true));
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().SetOrganization(organization);
        var source = services.GetRequiredService<Origin>();
        await using var transaction = explicitTransaction ? await source.Database.BeginTransactionAsync() : null;

        await SaveAsync(services, id);
        if (transaction is not null)
        {
            callbackTransaction.Should().BeSameAs(transaction.GetDbTransaction());
            calls.Should().BeEmpty();
            (await ReadCommittedAsync(id)).Should().BeEmpty();
            await transaction.CommitAsync();
        }

        var rows = await ReadCommittedAsync(id);
        rows.Select(row => row.Kind).Should().BeEquivalentTo("source", "projection", "nested");
        rows.Select(row => row.Transaction).Distinct().Should().ContainSingle();
        rows.Should().OnlyContain(row => row.Organization == organization.ToString());
        calls.Should().Equal((organization, 3, false));
        source.Database.CurrentTransaction.Should().BeNull();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task NestedFailure_RollsBackAllWritesAndPreventsCommitEvenWhenCaught(bool explicitTransaction)
    {
        var id = Guid.NewGuid();
        var effects = new List<Guid>();
        await using var provider = Build(WriteProjection(), NestedProjection(fail: true),
            new TestEventHandler(Topics.DialogEvaluated, (envelope, _, _) =>
            {
                effects.Add(envelope.EventId);
                return Task.CompletedTask;
            }, afterCommit: true));
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(Guid.NewGuid());
        var source = scope.ServiceProvider.GetRequiredService<Origin>();
        await using var transaction = explicitTransaction ? await source.Database.BeginTransactionAsync() : null;
        var save = () => SaveAsync(scope.ServiceProvider, id);
        await save.Should().ThrowAsync<InvalidOperationException>().WithMessage("Nested projection failed");

        if (transaction is not null)
        {
            var commit = () => transaction.CommitAsync();
            await commit.Should().ThrowAsync<InvalidOperationException>().WithMessage("*required module handler*");
            await transaction.RollbackAsync();
        }

        source.Database.CurrentTransaction.Should().BeNull();
        effects.Should().BeEmpty();
        (await ReadCommittedAsync(id)).Should().BeEmpty();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task DirectPublisher_SharedTransactionSetsBothLocalSettingsAndRollsBackOnFailure(bool fail)
    {
        var organization = Guid.NewGuid();
        var id = Guid.NewGuid();
        await using var provider = Build(WriteProjection(), NestedProjection(),
            new TestEventHandler(Topics.DialogEvaluated, async (envelope, services, token) =>
            {
                var origin = services.GetRequiredService<Origin>();
                var tenant = services.GetRequiredService<ITenantContext>();
                tenant.OrganizationId.Should().Be(organization);
                tenant.IsPlatformWide.Should().BeTrue();
                origin.Rows.Add(new Row { Id = envelope.DataAs<Guid>(), Kind = "second" });
                await origin.SaveChangesAsync(token);
                if (fail)
                {
                    throw new InvalidOperationException("Second handler failed");
                }
            }));
        await using var scope = provider.CreateAsyncScope();
        var tenant = scope.ServiceProvider.GetRequiredService<TenantContext>();
        tenant.SetOrganization(organization);
        tenant.EnterPlatformMode();
        var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();
        var publish = () => publisher.PublishAsync(Topics.DialogEvaluated, id, organizationId: organization);

        if (fail)
        {
            await publish.Should().ThrowAsync<InvalidOperationException>().WithMessage("Second handler failed");
            (await ReadCommittedAsync(id)).Should().BeEmpty();
            return;
        }

        await publish();
        var rows = await ReadCommittedAsync(id);
        rows.Select(row => row.Kind).Should().BeEquivalentTo("projection", "nested", "second");
        rows.Select(row => row.Transaction).Distinct().Should().ContainSingle();
        rows.Should().OnlyContain(row => row.Organization == organization.ToString() && row.Platform == "on");
    }

    [Test]
    public async Task BackToBackTransactions_DoNotDeliverRolledBackEffectsOrUnflushedEvents()
    {
        var rolledBack = Guid.NewGuid();
        var abandoned = Guid.NewGuid();
        var committed = Guid.NewGuid();
        var effects = new List<Guid>();
        await using var provider = Build(WriteProjection(),
            new TestEventHandler(Topics.DialogEvaluated, (envelope, _, _) =>
            {
                effects.Add(envelope.DataAs<Guid>());
                return Task.CompletedTask;
            }, afterCommit: true));
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().SetOrganization(Guid.NewGuid());
        var source = services.GetRequiredService<Origin>();
        await using (var transaction = await source.Database.BeginTransactionAsync())
        {
            await SaveAsync(services, rolledBack);
            await transaction.RollbackAsync();
        }

        await using (await source.Database.BeginTransactionAsync())
        {
            services.GetRequiredService<IModuleEvents>().Raise(Topics.DialogEvaluated, abandoned);
        }

        await SaveAsync(services, committed);
        effects.Should().Equal(committed);
        (await ReadCommittedAsync(rolledBack)).Should().BeEmpty();
        (await ReadCommittedAsync(abandoned)).Should().BeEmpty();
    }

    [Test]
    public async Task PublishInsideAnExplicitTransaction_JoinsThatTransaction()
    {
        var organization = Guid.NewGuid();
        var id = Guid.NewGuid();
        await using var provider = Build(WriteProjection(), NestedProjection());
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().SetOrganization(organization);
        var source = services.GetRequiredService<Origin>();
        await using var transaction = await source.Database.BeginTransactionAsync();
        await services.GetRequiredService<IEventPublisher>().PublishAsync(
            Topics.DialogEvaluated, id, organizationId: organization);

        (await ReadCommittedAsync(id)).Should().BeEmpty();
        await transaction.RollbackAsync();
        (await ReadCommittedAsync(id)).Should().BeEmpty();
    }

    [Test]
    public async Task DifferentOrganization_CannotWriteWithinAnotherTenantsTransaction()
    {
        var id = Guid.NewGuid();
        await using var provider = Build(WriteProjection());
        await using var scope = provider.CreateAsyncScope();
        var tenant = scope.ServiceProvider.GetRequiredService<TenantContext>();
        var organization = Guid.NewGuid();
        tenant.SetOrganization(organization);
        var save = () => SaveAsync(scope.ServiceProvider, id, Guid.NewGuid());
        await save.Should().ThrowAsync<InvalidOperationException>().WithMessage("*organization differs*");
        tenant.OrganizationId.Should().Be(organization);
        (await ReadCommittedAsync(id)).Should().BeEmpty();
    }

    [Test]
    public async Task HandlerCannotCommitABorrowedTransaction()
    {
        var id = Guid.NewGuid();
        await using var provider = Build(WriteProjection(),
            new TestEventHandler(Topics.DialogEvaluated, (_, services, token) =>
                services.GetRequiredService<Projection>().Database.CommitTransactionAsync(token)));
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(Guid.NewGuid());
        var save = () => SaveAsync(scope.ServiceProvider, id);
        await save.Should().ThrowAsync<InvalidOperationException>().WithMessage("*originating scope*");
        (await ReadCommittedAsync(id)).Should().BeEmpty();
    }

    [TestCase(true, "system-job")]
    [TestCase(false, "runtime")]
    public async Task GlobalPublisher_UsesSystemConnectionOnlyForAnExplicitSystemJob(bool system, string expected)
    {
        string? application = null;
        await using var provider = Build(new TestEventHandler(Topics.UserRegistered, async (_, services, token) =>
        {
            services.GetRequiredService<ITenantContext>().IsSystem.Should().BeTrue();
            var projection = services.GetRequiredService<Projection>();
            application = await projection.Database
                .SqlQueryRaw<string>("SELECT current_setting('application_name') AS \"Value\"").SingleAsync(token);
        }, requiresOrganization: false));
        await using var scope = provider.CreateAsyncScope();
        if (system)
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().EnterSystemMode();
        }

        await scope.ServiceProvider.GetRequiredService<IEventPublisher>()
            .PublishAsync(Topics.UserRegistered, Guid.NewGuid());
        application.Should().Be(expected);
    }

    [Test]
    public async Task DuplicateSaveInExplicitTransaction_DiscardsItsOwnBatchAndPreservesEarlierEffects()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var effects = new List<Guid>();
        await using var provider = Build(WriteProjection(),
            new TestEventHandler(Topics.DialogEvaluated, (envelope, _, _) =>
            {
                effects.Add(envelope.DataAs<Guid>());
                return Task.CompletedTask;
            }, afterCommit: true));
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().SetOrganization(Guid.NewGuid());
        var source = services.GetRequiredService<Origin>();
        await using var transaction = await source.Database.BeginTransactionAsync();
        await SaveAsync(services, first);
        source.ChangeTracker.Clear();
        var duplicate = () => SaveAsync(services, first);
        await duplicate.Should().ThrowAsync<DbUpdateException>();
        source.ChangeTracker.Clear();
        await SaveAsync(services, second);
        effects.Should().BeEmpty();
        await transaction.CommitAsync();
        effects.Should().Equal(first, second);
    }

    [Test]
    public async Task PostCommitFailure_DoesNotUndoCommitOrSkipRemainingSubscribers()
    {
        var id = Guid.NewGuid();
        var remaining = 0;
        await using var provider = Build(WriteProjection(),
            new TestEventHandler(Topics.DialogEvaluated, (_, _, _) => throw new TimeoutException(), afterCommit: true),
            new TestEventHandler(Topics.DialogEvaluated, (_, _, _) =>
            {
                remaining++;
                return Task.CompletedTask;
            }, afterCommit: true));
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(Guid.NewGuid());
        await SaveAsync(scope.ServiceProvider, id);
        remaining.Should().Be(1);
        (await ReadCommittedAsync(id)).Should().HaveCount(2);
    }

    [TestCase("concurrency")]
    [TestCase("conflict")]
    [TestCase("canceled")]
    public async Task FailedSave_DiscardsOnlyItsOwnBatchAndRestoresContext(string failure)
    {
        var id = Guid.NewGuid();
        var effects = new List<Guid>();
        await using var provider = Build(WriteProjection(),
            new TestEventHandler(Topics.DialogEvaluated, (envelope, _, _) =>
            {
                effects.Add(envelope.DataAs<Guid>());
                return Task.CompletedTask;
            }, afterCommit: true));
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().SetOrganization(Guid.NewGuid());
        var source = services.GetRequiredService<Origin>();

        switch (failure)
        {
            case "concurrency":
                source.Remove(new Row { Id = id, Kind = "missing" });
                var missing = () => SaveAsync(services, id);
                await missing.Should().ThrowAsync<DbUpdateConcurrencyException>();
                break;
            case "conflict":
                source.Rows.Add(new Row { Id = id, Kind = "source" });
                await source.SaveChangesAsync();
                source.ChangeTracker.Clear();
                var duplicate = () => SaveAsync(services, id);
                await duplicate.Should().ThrowAsync<DbUpdateException>();
                break;
            case "canceled":
                var cancel = () => SaveAsync(services, id, cancellationToken: new CancellationToken(canceled: true));
                await cancel.Should().ThrowAsync<OperationCanceledException>();
                break;
        }

        source.Database.CurrentTransaction.Should().BeNull();
        source.ChangeTracker.Clear();
        var successful = Guid.NewGuid();
        await SaveAsync(services, successful);
        effects.Should().Equal(successful);
        (await ReadCommittedAsync(id)).Should().NotContain(row => row.Kind == "projection");
    }
}
