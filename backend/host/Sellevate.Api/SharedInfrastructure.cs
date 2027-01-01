using Microsoft.Extensions.Diagnostics.HealthChecks;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;
using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.HealthChecks;
using StackExchange.Redis;

namespace Sellevate.Api;

internal static class SharedInfrastructure
{
    internal static void AddSharedInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddHttpClient();
        services.AddProblemDetails();
        services.AddSellevateTenancy();
        services.AddSellevateEventing(configuration);
        services.AddSellevateEmail(configuration);

        BsonSerializer.TryRegisterSerializer(new GuidSerializer(GuidRepresentation.Standard));
        services.AddSingleton<IMongoClient>(_ => new MongoClient(Required("Mongo")));
        services.AddSingleton<IConnectionMultiplexer>(_ => Connect("Redis"));
        services.AddKeyedSingleton<IConnectionMultiplexer>("analytics", (_, _) => Connect("AnalyticsRedis"));

        services.AddSellevateHealthChecks().AddRedis();
        services.AddHealthChecks()
            .AddCheck<PostgresProbe>(HealthCheckConstants.PostgresCheckName, tags: [HealthCheckConstants.ReadinessTag])
            .AddCheck<MongoProbe>(HealthCheckConstants.MongoCheckName, tags: [HealthCheckConstants.ReadinessTag])
            .AddCheck<AnalyticsRedisProbe>("analytics-redis", tags: [HealthCheckConstants.ReadinessTag]);

        string Required(string name) => configuration.GetConnectionString(name) is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"Missing connection string for {name}.");

        IConnectionMultiplexer Connect(string name)
        {
            var options = ConfigurationOptions.Parse(Required(name));
            options.AbortOnConnectFail = false;
            return ConnectionMultiplexer.Connect(options);
        }
    }

    private sealed class PostgresProbe(ModuleDatabase database, IConfiguration configuration) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
        {
            await database.CheckAsync(configuration, cancellationToken);
            return HealthCheckResult.Healthy();
        }
    }

    private sealed class MongoProbe(IMongoClient client, IConfiguration configuration) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
        {
            var database = client.GetDatabase(configuration["Mongo:DatabaseName"] ?? "sallevate");
            await database.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1), cancellationToken: cancellationToken);
            return HealthCheckResult.Healthy();
        }
    }

    private sealed class AnalyticsRedisProbe([FromKeyedServices("analytics")] IConnectionMultiplexer redis) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
        {
            await redis.GetDatabase().PingAsync().WaitAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
    }
}
