using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MongoDB.Driver;
using Npgsql;
using NUnit.Framework;
using Sellevate.Ai.Common.Constants;
using Sellevate.Ai.Features.Dialog.Services.Implementation;
using Sellevate.Ai.Features.Quotas;
using Sellevate.Ai.Features.Quotas.Models;
using Sellevate.Ai.Features.Quotas.Services.Abstract;
using Sellevate.Ai.Infrastructure.Data;
using Sellevate.Ai.Infrastructure.Http;
using Sellevate.Ai.Tests.Helpers;
using Sellevate.BuildingBlocks.Contracts.Ai;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Tenancy;
using StackExchange.Redis;

namespace Sellevate.Ai.Tests.Unit;

[TestFixture]
internal sealed class AiModuleTests
{
    [TestCase(true)]
    [TestCase(false)]
    public async Task Host_owns_shared_connections_and_the_worker_switch(bool workers)
    {
        await using var host = AiTestHost.Build(workers);
        host.GetServices<IMongoClient>().Should().ContainSingle();
        host.GetServices<IConnectionMultiplexer>().Should().ContainSingle();
        host.GetServices<TimeProvider>().Should().ContainSingle();
        host.GetServices<LocalEventHandler>().Should().HaveCount(3);
        host.GetServices<IHostedService>().OfType<UpstreamConnectionWarmupService>().Any().Should().Be(workers);
        host.GetServices<IHostedService>().OfType<DialogEvaluationRecovery>().Any().Should().Be(workers);

        await using var scope = host.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().SetOrganization(Guid.NewGuid());
        services.GetRequiredService<ILearningAi>().Should().NotBeNull();
        services.GetRequiredService<ICompanyAi>().Should().NotBeNull();
        var database = services.GetRequiredService<AiDbContext>();
        database.Model.GetDefaultSchema().Should().Be("ai");
        new NpgsqlConnectionStringBuilder(database.Database.GetConnectionString()).SearchPath.Should().Be("pg_catalog");
        var meter = services.GetRequiredService<IAiSpendMeter>();
        var context = services.GetRequiredService<AiWorkloadContext>();
        (await context.RunBatchAsync(() => Task.FromResult(meter.WorkloadClass))).Should().Be(AiWorkloadClass.Batch);
        meter.WorkloadClass.Should().Be(AiWorkloadClass.Interactive);
    }

    [Test]
    public async Task Only_the_Codex_worker_receives_the_worker_secret()
    {
        await using var host = AiTestHost.Build();
        var factory = host.GetRequiredService<IHttpClientFactory>();

        using var codex = factory.CreateClient(PromptProviderClient.CodexClientName);
        codex.BaseAddress.Should().Be(new Uri("http://codex-worker.test/"));
        codex.DefaultRequestHeaders.GetValues("X-Internal-Service-Secret").Should().Equal("test-worker-only");

        foreach (var name in new[] { AiProviderHttpConstants.OpenAiClientName, AiProviderHttpConstants.WhisperClientName, AiProviderHttpConstants.YandexTtsClientName,
                     AiProviderHttpConstants.FishAudioClientName, string.Empty })
        {
            using var provider = factory.CreateClient(name);
            provider.DefaultRequestHeaders.Contains("X-Internal-Service-Secret").Should().BeFalse();
        }
    }
}
