using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using NSubstitute;
using Sellevate.BuildingBlocks.Contracts.Learning;
using Sellevate.BuildingBlocks.DependencyInjection;
using StackExchange.Redis;

namespace Sellevate.Ai.Tests.Helpers;

internal static class AiTestHost
{
    internal static ServiceProvider Build(bool runWorkers = false, string? postgres = null,
        Action<IServiceCollection>? configure = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = postgres ?? "Host=localhost;Database=ai_test",
            ["InternalAuth:ServiceSecret"] = "test-worker-only",
            ["CodexService:BaseUrl"] = "http://codex-worker.test/",
        }).Build();

        var mongo = Substitute.For<IMongoClient>();
        mongo.GetDatabase(Arg.Any<string>(), Arg.Any<MongoDatabaseSettings>()).Returns(Substitute.For<IMongoDatabase>());
        var redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase().Returns(Substitute.For<IDatabase>());

        var services = new ServiceCollection();
        services.AddHttpContextAccessor();
        services.AddSingleton(mongo);
        services.AddSingleton(redis);
        services.AddSingleton(TimeProvider.System);
        services.AddScoped(_ => Substitute.For<ILearningQueries>());
        services.AddSellevateTenancy();
        services.AddSellevateEventing(configuration);
        services.AddAiModule(configuration, runWorkers);
        configure?.Invoke(services);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }
}
