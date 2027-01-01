using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Events;
using NSubstitute;
using NUnit.Framework;
using Sellevate.Ai.Eventing;
using Sellevate.Ai.Features.Dialog.Models;
using Sellevate.Ai.Features.Dialog.Seeders;
using Sellevate.Ai.Features.Dialog.Services.Abstract;
using Sellevate.Ai.Features.Dialog.Services.Implementation;
using Sellevate.Ai.Features.Quotas.Services.Abstract;
using Sellevate.Ai.Infrastructure.Configuration;
using Sellevate.Ai.Infrastructure.Learning;
using Sellevate.Ai.Infrastructure.Mongo;
using Sellevate.Ai.Tests.Helpers;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Ai.Tests.Research;

/// <summary>Same application calls and test doubles on both revisions. Only MongoDB uses a real network socket.</summary>
[TestFixture]
[NonParallelizable]
public sealed class BuyerMongoLoad
{
    private const int ParallelManagers = 8;
    private const int CallsPerManager = 10;
    private static readonly string[] Lines = [BuyerProbe.Opening, .. BuyerProbe.Actions.Skip(1)];
    private readonly ConcurrentDictionary<string, int> _commands = new();
    private readonly ConcurrentBag<double> _latencies = [];
    private readonly ConcurrentBag<(Guid Manager, string Session)> _completed = [];
    private long _historyBytes = -1;

    [Test, Explicit("Only an isolated MongoDB instance bound to 127.0.0.1. Set BUYER_MONGO_PORT and BUYER_RESULTS.")]
    public async Task Run()
    {
        if (!int.TryParse(Environment.GetEnvironmentVariable("BUYER_MONGO_PORT"), out var port) || port is < 1024 or > 65535)
        {
            throw new InvalidOperationException("Set BUYER_MONGO_PORT to an isolated local test port.");
        }

        var name = $"test_buyer_load_{Guid.NewGuid():N}";
        var settings = new MongoClientSettings
        {
            Server = new MongoServerAddress("127.0.0.1", port),
            DirectConnection = true,
            ServerSelectionTimeout = TimeSpan.FromSeconds(5),
            ClusterConfigurator = builder => builder.Subscribe<CommandSucceededEvent>(Count)
        };
        using var client = new MongoClient(settings);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Mongo:DatabaseName"] = name }).Build();
        var context = new MongoDbContext(client, configuration);
        var tenant = new TenantContext();
        tenant.SetOrganization(Guid.NewGuid());
        var sessions = new DialogSessionRepository(context, tenant);
        var managers = Enumerable.Range(0, ParallelManagers).Select(_ => Guid.NewGuid()).ToArray();
        try
        {
            await Task.WhenAll(managers.Select(manager => PracticeAsync(sessions, manager, warm: true)));
            _commands.Clear();
            _latencies.Clear();
            _completed.Clear();
            var timer = Stopwatch.StartNew();
            await Task.WhenAll(managers.Select(manager => PracticeAsync(sessions, manager, warm: false)));
            timer.Stop();
            var commands = _commands.OrderBy(pair => pair.Key).ToDictionary();
            var sorted = _latencies.Order().ToArray();
            Assert.That(_completed.Count, Is.EqualTo(ParallelManagers * CallsPerManager));
            Assert.That(sorted.Length, Is.EqualTo(_completed.Count * Lines.Length));

            long bytes = 0;
            foreach (var (manager, session) in _completed)
            {
                var saved = await sessions.FindForUserAsync(session, manager);
                Assert.That(saved?.Messages, Has.Count.EqualTo(2 * Lines.Length));
                Assert.That(saved?.Feedback, Is.Not.Null);
                bytes += saved!.ToBson().Length;
            }

            _historyBytes = 0;
            foreach (var manager in managers)
            {
                var history = await sessions.ListForUserAsync(manager);
                Assert.That(history.Count, Is.EqualTo(CallsPerManager + 1));
                var owned = _completed.Where(entry => entry.Manager == manager).Select(entry => entry.Session);
                Assert.That(history.Select(entry => entry.Id), Is.SupersetOf(owned));
            }

            Assert.That(_historyBytes, Is.Positive);
            BuyerProbe.Save("mongo", new
            {
                managers = ParallelManagers,
                completed = _completed.Count,
                turns = sorted.Length,
                durationMs = Math.Round(timer.Elapsed.TotalMilliseconds, 2),
                p50Ms = Math.Round(sorted[(sorted.Length - 1) / 2], 3),
                p95Ms = Math.Round(sorted[(int)Math.Ceiling(sorted.Length * .95) - 1], 3),
                commands,
                documentBytes = Math.Round((double)bytes / _completed.Count, 1),
                historyRows = CallsPerManager + 1,
                historyBytes = _historyBytes / ParallelManagers
            });
        }
        finally
        {
            await client.DropDatabaseAsync(name);
        }
    }

    private void Count(CommandSucceededEvent result)
    {
        _commands.AddOrUpdate(result.CommandName, 1, (_, count) => count + 1);
        if (_historyBytes < 0 || !result.Reply.TryGetValue("cursor", out var cursor))
        {
            return;
        }

        var batch = cursor.AsBsonDocument;
        if (batch.TryGetValue("firstBatch", out var rows) || batch.TryGetValue("nextBatch", out rows))
        {
            Interlocked.Add(ref _historyBytes, rows.AsBsonArray.Sum(row => row.AsBsonDocument.ToBson().Length));
        }
    }

    private async Task PracticeAsync(DialogSessionRepository sessions, Guid manager, bool warm)
    {
        await using var database = Unit.AiDbContextFactory.CreateInMemory();
        await CustomScenarioModeSeeder.SeedAsync(database);
        using var transport = new ProbeTransport();
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("OpenAI").Returns(_ => new HttpClient(transport, disposeHandler: false));
        var settings = Options.Create(new OpenAiConfiguration
        {
            Provider = OpenAiProvider.OpenAi,
            BaseUrl = ProbeTransport.Endpoint,
            ApiKey = "test-fixture",
            DialogModel = "buyer-probe",
            OpenQuestionModel = "buyer-probe",
            DialogTemperature = .4,
            MaximumDialogTokenCount = 192
        });
        var chat = new OpenAiChatService(factory, settings, Substitute.For<IAiSpendMeter>(), NullLogger<OpenAiChatService>.Instance);
        var weights = Substitute.For<IDialogScoringWeightsProvider>();
        weights.Current.Returns(DialogScoringWeights.Default);
        var validation = Substitute.For<IScenarioValidationService>();
        validation.ValidateAsync(manager, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(ScenarioValidationResult.Valid("female"));
        var service = new DialogService(database, sessions, chat, weights,
            new DialogEvaluationDelivery(sessions, Substitute.For<IDialogEventPublisher>(), NullLogger<DialogEvaluationDelivery>.Instance),
            validation, new StubOrganizationProfileProvider(null), Substitute.For<IAssignmentPracticeContextClient>(), NullLogger<DialogService>.Instance);

        for (var call = 0; call < (warm ? 1 : CallsPerManager); call++)
        {
            var session = await service.StartSessionAsync(manager, CustomScenarioModeSeeder.CustomScenarioBundleId,
                CustomScenarioModeSeeder.CustomScenarioModeId, null, new CustomScenarioContext { Scenario = BuyerProbe.Brief });
            for (var index = 0; index < Lines.Length; index++)
            {
                transport.Answer = index % 2 == 0 ? ProbeTransport.RawReply : ProbeTransport.AlternateReply;
                var start = Stopwatch.GetTimestamp();
                await service.SendMessageAsync(session.Id, manager, Lines[index]);
                _latencies.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            }

            transport.Answer = "[SUMMARY]Итог\n[DETAILED]Обсудили риски.\n[SCORE:7]\n[XP:50]\n[TEAM_SUMMARY]Нужна практика.";
            var result = await service.CompleteSessionAsync(session.Id, manager);
            Assert.That(result?.Feedback.Score, Is.EqualTo(7));
            var history = await service.GetUserSessionsAsync(manager);
            Assert.That(history.Count, Is.EqualTo(call + (warm ? 1 : 2)));
            _completed.Add((manager, session.Id));
        }
    }
}
