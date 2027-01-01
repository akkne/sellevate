using System.Data.Common;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.BuildingBlocks.Tests;

public sealed partial class ModuleEventPostgresTests
{
    [TestCase("publisher")]
    [TestCase("implicit")]
    [TestCase("explicit")]
    public async Task PostCommitHandler_CanReuseASingleConnectionPool(string source)
    {
        var id = Guid.NewGuid();
        var organization = Guid.NewGuid();
        var observed = false;
        await using var provider = Build(WriteProjection(),
            new TestEventHandler(Topics.DialogEvaluated, async (_, services, token) =>
            {
                var projection = services.GetRequiredService<Projection>();
                observed = await projection.Rows.AnyAsync(row => row.Id == id, token);
            }, afterCommit: true));
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().SetOrganization(organization);
        if (source == "publisher")
        {
            await services.GetRequiredService<IEventPublisher>()
                .PublishAsync(Topics.DialogEvaluated, id, organizationId: organization);
        }
        else
        {
            var origin = services.GetRequiredService<Origin>();
            await using var transaction = source == "explicit" ? await origin.Database.BeginTransactionAsync() : null;
            await SaveAsync(services, id);
            if (transaction is not null)
            {
                await transaction.CommitAsync();
            }
        }

        observed.Should().BeTrue("the committed row is readable with MaxPoolSize=1");
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task ManuallyOpenedConnection_RemainsOpenAndEffectsRunOnceBeforeReturning(bool disposeAsync)
    {
        var calls = new List<Guid>();
        await using var provider = Build(new TestEventHandler(Topics.DialogEvaluated, (envelope, _, _) =>
        {
            calls.Add(envelope.DataAs<Guid>());
            return Task.CompletedTask;
        }, afterCommit: true));
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().SetOrganization(Guid.NewGuid());
        var source = services.GetRequiredService<Origin>();
        await source.Database.OpenConnectionAsync();
        var connection = (NpgsqlConnection)source.Database.GetDbConnection();
        var originalBackend = connection.ProcessID;
        var expected = new List<Guid>();
        for (var index = 0; index < 2; index++)
        {
            var id = Guid.NewGuid();
            var transaction = await source.Database.BeginTransactionAsync();
            await SaveAsync(services, id);
            await transaction.CommitAsync();
            expected.Add(id);
            calls.Should().Equal(expected);
            if (disposeAsync)
            {
                await transaction.DisposeAsync();
            }
            else
            {
                transaction.Dispose();
            }

            connection.ProcessID.Should().Be(originalBackend);
            (await source.Rows.AnyAsync(row => row.Id == id)).Should().BeTrue();
        }

        await source.Database.CloseConnectionAsync();
        calls.Should().Equal(expected);
    }

    private sealed class CancelAtCommit(CancellationTokenSource request) : IDbTransactionInterceptor
    {
        public Task TransactionCommittedAsync(
            DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            request.Cancel();
            return Task.CompletedTask;
        }
    }

    [Test]
    public async Task RequestCanceledAfterDatabaseCommit_CannotCancelTheEffect()
    {
        using var request = new CancellationTokenSource();
        var calls = new List<bool>();
        await using var provider = BuildWithProbe(new CancelAtCommit(request),
            new TestEventHandler(Topics.DialogEvaluated, (_, _, token) =>
            {
                calls.Add(token.IsCancellationRequested);
                return Task.CompletedTask;
            }, afterCommit: true));
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().SetOrganization(Guid.NewGuid());
        var id = Guid.NewGuid();
        await SaveAsync(services, id, cancellationToken: request.Token);
        request.IsCancellationRequested.Should().BeTrue();
        calls.Should().Equal(false);
        (await ReadCommittedAsync(id)).Should().ContainSingle();
    }
}
