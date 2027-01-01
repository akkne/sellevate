using System.Collections.Concurrent;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.Gamification.Eventing;
using Sellevate.Gamification.Features.Admin;
using Sellevate.Gamification.Features.Admin.Models;
using Sellevate.Gamification.Features.Gamification.Models;
using Sellevate.Gamification.Features.Gamification.Services.Abstract;
using Sellevate.Gamification.Infrastructure.Data;
using EventTypes = Sellevate.BuildingBlocks.Eventing.Topics;

namespace Sellevate.Gamification.Tests.Integration;

[TestFixture]
[Category("Integration")]
public sealed class GamificationSettingsTests : GamificationPostgresFixture
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly UpdateGamificationSettingsRequestDto Defaults = new(100, 500, 1, 25, 25, 25, 25);

    private sealed class WeightListener(bool pauseFirst = false) : LocalEventHandler
    {
        private int _calls;
        protected override IReadOnlyCollection<string> Topics => [EventTypes.GamificationDialogWeightsUpdated];
        protected override bool RequiresOrganization => false;
        protected override bool AfterCommit => true;
        public TaskCompletionSource Paused { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Resume { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public ConcurrentQueue<GamificationDialogWeightsUpdatedEvent> Received { get; } = new();

        protected override async Task HandleAsync(EventEnvelope envelope, IServiceProvider scopedServices, CancellationToken cancellationToken)
        {
            if (pauseFirst && Interlocked.Increment(ref _calls) == 1)
            {
                Paused.TrySetResult();
                await Resume.Task.WaitAsync(Timeout);
            }

            Received.Enqueue(envelope.DataAs<GamificationDialogWeightsUpdatedEvent>()!);
        }
    }

    private sealed class FailFirstSave(CancellationTokenSource? abort) : LocalEventHandler
    {
        private int _calls;
        protected override IReadOnlyCollection<string> Topics => [EventTypes.GamificationDialogWeightsUpdated];
        protected override bool RequiresOrganization => false;

        protected override async Task HandleAsync(EventEnvelope envelope, IServiceProvider scopedServices, CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref _calls) == 1)
            {
                abort?.Cancel();
                cancellationToken.ThrowIfCancellationRequested();
                var database = scopedServices.GetRequiredService<GamificationDbContext>();
                await database.Database.ExecuteSqlRawAsync("SELECT 1 / 0", cancellationToken);
            }
        }
    }

    [Test]
    public async Task ConcurrentPuts_WaitForPreviousAiUpdate_AndDeliverTheSameValuesAsPostgres()
    {
        await using (var seed = CreateProvider())
        {
            await using var scope = seed.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IGamificationSettingsService>().UpdateSettingsAsync(Defaults);
        }

        var listener = new WeightListener(pauseFirst: true);
        await using var provider = CreateProvider(false, listener);
        await using var first = provider.CreateAsyncScope();
        await using var second = provider.CreateAsyncScope();
        await using var reader = provider.CreateAsyncScope();
        var controllerA = ActivatorUtilities.CreateInstance<AdminGamificationController>(first.ServiceProvider);
        var controllerB = ActivatorUtilities.CreateInstance<AdminGamificationController>(second.ServiceProvider);
        var reads = reader.ServiceProvider.GetRequiredService<IGamificationSettingsService>();
        var initial = await second.ServiceProvider.GetRequiredService<IGamificationSettingsService>().GetSettingsAsync();
        var multiplier = Math.BitIncrement(initial.DialogXpMultiplier);
        var firstRequest = Defaults with { DialogXpMultiplier = multiplier };
        var secondRequest = Defaults with { DialogXpMultiplier = initial.DialogXpMultiplier, DialogWeightConfidence = 37 };

        var firstPut = controllerA.UpdateSettings(firstRequest);
        await listener.Paused.Task.WaitAsync(Timeout);
        Task<ActionResult<GamificationSettingsDto>> secondPut;
        try
        {
            secondPut = controllerB.UpdateSettings(secondRequest);
            using var cancelled = new CancellationTokenSource();
            var waiting = reads.UpdateSettingsAsync(Defaults, cancelled.Token);
            cancelled.Cancel();
            Func<Task> wait = () => waiting;
            await wait.Should().ThrowAsync<OperationCanceledException>();

            // GET remains independent even while the first post-commit callback is blocked.
            var committed = await reads.GetSettingsAsync().WaitAsync(Timeout);
            BitConverter.DoubleToInt64Bits(committed.DialogXpMultiplier).Should().Be(BitConverter.DoubleToInt64Bits(multiplier));
            committed.DialogWeightConfidence.Should().Be(firstRequest.DialogWeightConfidence);
            secondPut.IsCompleted.Should().BeFalse();
            listener.Received.Should().BeEmpty();
        }
        finally
        {
            listener.Resume.TrySetResult();
        }

        var writes = await Task.WhenAll(firstPut, secondPut).WaitAsync(Timeout);
        writes.Should().OnlyContain(result => result.Result is OkObjectResult);
        var persisted = await reader.ServiceProvider.GetRequiredService<GamificationDbContext>()
            .GamificationSettings.AsNoTracking().SingleAsync();
        persisted.DialogWeightConfidence.Should().Be(secondRequest.DialogWeightConfidence);
        persisted.DialogXpMultiplier.Should().Be(secondRequest.DialogXpMultiplier);
        listener.Received.Should().HaveCount(2);
        var delivered = listener.Received.ToArray();
        BitConverter.DoubleToInt64Bits(delivered[0].Multiplier).Should().Be(BitConverter.DoubleToInt64Bits(multiplier));
        delivered[1].Should().Be(GamificationDialogWeightsUpdatedEvent.From(persisted));
        BitConverter.DoubleToInt64Bits(delivered[1].Multiplier)
            .Should().Be(BitConverter.DoubleToInt64Bits(persisted.DialogXpMultiplier));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task CancelledOrFailedSave_ReleasesWriterAndAllowsRetry(bool cancel)
    {
        using var token = new CancellationTokenSource(Timeout);
        var listener = new WeightListener();
        await using var provider = CreateProvider(false, new FailFirstSave(cancel ? token : null), listener);
        await using var scope = provider.CreateAsyncScope();
        var writer = scope.ServiceProvider.GetRequiredService<IGamificationSettingsService>();
        var previous = await writer.GetSettingsAsync();

        Func<Task> update = () => writer.UpdateSettingsAsync(Defaults with { DialogXpMultiplier = 5.2 }, token.Token);
        if (cancel)
        {
            await update.Should().ThrowAsync<OperationCanceledException>();
        }
        else
        {
            (await update.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.DivisionByZero);
        }

        listener.Received.Should().BeEmpty();
        (await writer.GetSettingsAsync()).DialogXpMultiplier.Should().Be(previous.DialogXpMultiplier);

        using var retry = new CancellationTokenSource(Timeout);
        var request = Defaults with { DialogXpMultiplier = 5.2 };
        await writer.UpdateSettingsAsync(request, retry.Token);
        var persisted = await writer.GetSettingsAsync(retry.Token);
        persisted.DialogXpMultiplier.Should().Be(request.DialogXpMultiplier);
        listener.Received.Should().ContainSingle().Which.Should().Be(GamificationDialogWeightsUpdatedEvent.From(persisted));
    }
}
