using FluentAssertions;
using Microsoft.Extensions.Configuration;
using MongoDB.Driver;
using NUnit.Framework;
using Sellevate.Ai.Features.Voice.Models;
using Sellevate.Ai.Features.Voice.Services.Implementation;
using Sellevate.Ai.Infrastructure.Mongo;

namespace Sellevate.Ai.Tests.Integration;

[TestFixture]
[Category("Integration")]
public class CallAllowanceTests
{
    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Test]
    public async Task One_connection_per_account_charges_only_live_time_and_stops_at_five_minutes()
    {
        if (!await LocalAiStoreTestSettings.IsMongoReachableAsync())
        {
            Assert.Ignore("MongoDB unavailable");
        }

        var client = new MongoClient(LocalAiStoreTestSettings.MongoConnectionString());
        var name = $"test_call_allowances_{Guid.NewGuid():N}";
        try
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { ["Mongo:DatabaseName"] = name }).Build();
            var clock = new TestClock();
            var service = new CallAllowanceService(new MongoDbContext(client, configuration), clock);
            var account = Guid.NewGuid();
            var connections = new[] { Guid.NewGuid(), Guid.NewGuid() };
            var opened = await Task.WhenAll(connections.Select(connection =>
                service.ConnectAsync(account, "first", connection, false, default)));
            var first = Guid.Parse(opened.Single(lease => lease is not null)!.Connection!);
            clock.Now = clock.Now.AddSeconds(5);
            await service.DisconnectAsync(account, "first", first, default);
            await service.DisconnectAsync(account, "first", first, default);
            var second = Guid.NewGuid();
            await service.ConnectAsync(account, "second", second, false, default);
            clock.Now = clock.Now.AddDays(1);
            (await service.ConnectAsync(account, "second", second, true, default)).Should().BeNull();
            var active = Guid.NewGuid();
            var lease = await service.ConnectAsync(account, "third", active, false, default);
            lease!.Remaining(clock.Now.ToUnixTimeMilliseconds()).Should().Be(275_000);
            for (var i = 0; i < 27; i++)
            {
                clock.Now = clock.Now.AddSeconds(10);
                await service.ConnectAsync(account, "third", active, true, default);
            }

            clock.Now = clock.Now.AddSeconds(5);
            var startAgain = () => service.ConnectAsync(account, "fourth", Guid.NewGuid(), false, default);
            await startAgain.Should().ThrowAsync<VoiceUsageLimitException>();
            var other = await service.ReadAsync(Guid.NewGuid(), default);
            other.Remaining(clock.Now.ToUnixTimeMilliseconds()).Should().Be(300_000);
        }
        finally
        {
            await client.DropDatabaseAsync(name);
        }
    }
}
