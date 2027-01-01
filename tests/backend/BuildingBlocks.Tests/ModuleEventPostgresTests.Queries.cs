using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.BuildingBlocks.Tests;

public sealed partial class ModuleEventPostgresTests
{
    [TestCase("runtime", true)]
    [TestCase("platform", false)]
    [TestCase("system", true)]
    public async Task Read_BorrowsOnlyForItsDurationAndPreservesTheTransactionOwner(string mode, bool commit)
    {
        await using var provider = Build();
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var tenant = services.GetRequiredService<TenantContext>();
        if (mode == "system")
        {
            tenant.EnterSystemMode();
        }
        else
        {
            tenant.SetOrganization(Guid.NewGuid());
            if (mode == "platform")
            {
                tenant.EnterPlatformMode();
            }
        }

        var source = services.GetRequiredService<Origin>();
        var projection = services.GetRequiredService<Projection>();
        var connection = projection.Database.GetDbConnection();
        var queries = services.GetRequiredService<IModuleQueries<Projection>>();
        var id = Guid.NewGuid();
        await using var transaction = await source.Database.BeginTransactionAsync();
        source.Rows.Add(new Row { Id = id, Kind = "first" });
        await source.SaveChangesAsync();

        await services.GetRequiredService<IModuleQueries<Origin>>().ReadAsync(database =>
        {
            database.Should().BeSameAs(source);
            return database.Rows.AnyAsync(row => row.Id == id);
        }, default);
        for (var index = 0; index < 2; index++)
        {
            var application = await queries.ReadAsync(async database =>
            {
                database.Should().NotBeSameAs(projection);
                database.Database.CurrentTransaction!.GetDbTransaction().Should().BeSameAs(transaction.GetDbTransaction());
                database.ChangeTracker.QueryTrackingBehavior.Should().Be(QueryTrackingBehavior.NoTracking);
                return await database.Database.SqlQueryRaw<string>(
                    "SELECT current_setting('application_name') AS \"Value\"").SingleAsync();
            }, default);
            application.Should().Be(mode == "system" ? "system-job" : "runtime");
            projection.Database.CurrentTransaction.Should().BeNull();
            projection.Database.GetDbConnection().Should().BeSameAs(connection);
        }

        source.Rows.Add(new Row { Id = id, Kind = "second" });
        await source.SaveChangesAsync();
        if (commit)
        {
            await transaction.CommitAsync();
        }
        else
        {
            await transaction.RollbackAsync();
        }

        (await ReadCommittedAsync(id)).Should().HaveCount(commit ? 2 : 0);
        await queries.ReadAsync(database =>
        {
            database.Should().BeSameAs(projection);
            database.Database.CurrentTransaction.Should().BeNull();
            return database.Rows.CountAsync();
        }, default);
    }

    [TestCase("organization")]
    [TestCase("platform")]
    [TestCase("system")]
    public async Task Read_RejectsLateChangesOfTenantOrRole(string change)
    {
        await using var provider = Build();
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var tenant = services.GetRequiredService<TenantContext>();
        var source = services.GetRequiredService<Origin>();
        await using var transaction = await source.Database.BeginTransactionAsync();
        switch (change)
        {
            case "organization":
                tenant.SetOrganization(Guid.NewGuid());
                break;
            case "platform":
                tenant.EnterPlatformMode();
                break;
            case "system":
                tenant.EnterSystemMode();
                break;
        }

        var queries = services.GetRequiredService<IModuleQueries<Projection>>();
        var read = () => queries.ReadAsync(database => database.Rows.CountAsync(), default);
        await read.Should().ThrowAsync<InvalidOperationException>().WithMessage("*tenant or role*");
        await transaction.RollbackAsync();
    }

    [Test]
    public async Task Read_IgnoresAbandonedTransactionsAndNeverReusesAReaderAfterFailure()
    {
        await using var provider = Build();
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().SetOrganization(Guid.NewGuid());
        var source = services.GetRequiredService<Origin>();
        var queries = services.GetRequiredService<IModuleQueries<Projection>>();
        var scoped = services.GetRequiredService<Projection>();
        Projection? abandoned = null;
        await using (await source.Database.BeginTransactionAsync())
        {
            var read = () => queries.ReadAsync<int>(database =>
            {
                abandoned = database;
                throw new TimeoutException();
            }, default);
            await read.Should().ThrowAsync<TimeoutException>();
            Action reused = () => _ = abandoned!.Database;
            reused.Should().Throw<ObjectDisposedException>();
            await source.Rows.CountAsync();
        }

        await queries.ReadAsync(database =>
        {
            database.Should().BeSameAs(scoped);
            database.Database.CurrentTransaction.Should().BeNull();
            return database.Rows.CountAsync();
        }, default);
    }

    [Test]
    public async Task Read_IgnoresATransactionDisposedWithItsOwningContext()
    {
        await using var provider = Build();
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().SetOrganization(Guid.NewGuid());
        var source = services.GetRequiredService<Origin>();
        await source.Database.BeginTransactionAsync();
        await source.DisposeAsync();

        var queries = services.GetRequiredService<IModuleQueries<Projection>>();
        await queries.ReadAsync(database =>
        {
            database.Database.CurrentTransaction.Should().BeNull();
            return database.Rows.CountAsync();
        }, default);
    }

    [Test]
    public async Task Read_RejectsAnExternallyAttachedTransaction()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var provider = Build();
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().SetOrganization(Guid.NewGuid());
        var projection = services.GetRequiredService<Projection>();
        projection.Database.SetDbConnection(connection, contextOwnsConnection: false);
        await projection.Database.UseTransactionAsync(transaction);
        var queries = services.GetRequiredService<IModuleQueries<Projection>>();
        var read = () => queries.ReadAsync(database => database.Rows.CountAsync(), default);
        await read.Should().ThrowAsync<InvalidOperationException>().WithMessage("*outside this scope*");
        await transaction.RollbackAsync();
    }

    [Test]
    public async Task Read_CannotCommitTheCallersTransaction()
    {
        await using var provider = Build();
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().SetOrganization(Guid.NewGuid());
        var source = services.GetRequiredService<Origin>();
        var id = Guid.NewGuid();
        await using var transaction = await source.Database.BeginTransactionAsync();
        source.Rows.Add(new Row { Id = id, Kind = "source" });
        await source.SaveChangesAsync();
        var queries = services.GetRequiredService<IModuleQueries<Projection>>();
        var read = () => queries.ReadAsync(async database =>
        {
            await database.Database.CommitTransactionAsync();
            return true;
        }, default);
        await read.Should().ThrowAsync<InvalidOperationException>().WithMessage("*originating scope*");
        await transaction.RollbackAsync();
        (await ReadCommittedAsync(id)).Should().BeEmpty();
    }
}
