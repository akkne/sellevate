using System.Text.Json;
using FluentAssertions;
using NSubstitute;
using NUnit.Framework;
using Sellevate.Ai.Common.Constants;
using Sellevate.Ai.Features.ContentAdaptation.Services.Abstract;
using Sellevate.Ai.Features.ContentGeneration.Services.Abstract;
using Sellevate.Ai.Features.Dialog.Models;
using Sellevate.Ai.Features.Dialog.Services.Abstract;
using Sellevate.Ai.Features.Evaluation.Services.Abstract;
using Sellevate.Ai.Features.Quotas;
using Sellevate.Ai.Features.Quotas.Models;
using Sellevate.Ai.Features.Quotas.Services.Abstract;
using Sellevate.Ai.Features.Voice.Models;
using Sellevate.Ai.Features.Voice.Services.Abstract;
using Sellevate.Ai.Infrastructure.Data;
using Sellevate.BuildingBlocks.Contracts.Ai;

namespace Sellevate.Ai.Tests.Unit;

[TestFixture]
internal sealed class LearningAiTests
{
    private readonly Guid _account = Guid.NewGuid();
    private readonly AiWorkloadContext _workload = new();
    private AiDbContext _database = null!;
    private IAiSpendMeter _meter = null!;
    private IExerciseEvaluationService _evaluation = null!;
    private IMaterialStructuringService _structuring = null!;
    private IExerciseGenerationService _generation = null!;
    private IExerciseRewriteService _rewrite = null!;
    private IExerciseReviewService _review = null!;
    private IOpenAiChatService _chat = null!;
    private ITtsRouter _speech = null!;
    private ICallAllowanceService _allowances = null!;
    private ILearningAi _ai = null!;

    [SetUp]
    public void SetUp()
    {
        _database = AiDbContextFactory.CreateInMemory();
        _meter = Substitute.For<IAiSpendMeter>();
        _evaluation = Substitute.For<IExerciseEvaluationService>();
        _structuring = Substitute.For<IMaterialStructuringService>();
        _generation = Substitute.For<IExerciseGenerationService>();
        _rewrite = Substitute.For<IExerciseRewriteService>();
        _review = Substitute.For<IExerciseReviewService>();
        _chat = Substitute.For<IOpenAiChatService>();
        _speech = Substitute.For<ITtsRouter>();
        _allowances = Substitute.For<ICallAllowanceService>();
        _ai = Create(AiTestScope.Create(_account));
    }

    [TearDown]
    public async Task TearDown() => await _database.DisposeAsync();

    private ILearningAi Create(AiOperation operation)
        => new LearningAi(operation, _workload, _database, _meter, _evaluation, _structuring,
            _generation, _rewrite, _review, _chat, _speech, _allowances, TimeProvider.System);

    [Test]
    public async Task Content_jobs_use_the_batch_reserve_and_restore_the_interactive_workload_after_failure()
    {
        var seen = new List<AiWorkloadClass>();
        T Record<T>(T result)
        {
            seen.Add(_workload.Current);
            return result;
        }

        var structure = ExtractedContentStructureDto.Empty;
        var adaptation = new AdaptExerciseRequestDto("free_text", JsonSerializer.SerializeToElement("текст"));
        _meter.HasLlmAllowanceAsync(AiWorkloadClass.Batch).Returns(false);
        _structuring.ExtractAsync(Arg.Any<StructureMaterialRequestDto>())
            .Returns(_ => Record(new StructuredMaterialDto(structure, MaterialSufficiencyDto.Sufficient)));
        _generation.GenerateAsync(Arg.Any<GenerateExercisesRequestDto>())
            .Returns(_ => Record(new GeneratedLessonDto("Урок", [])));
        _rewrite.RewriteAsync(adaptation).Returns(_ => Record(new RewrittenExerciseDto(null, null)));
        _review.ReviewAsync(adaptation).Returns<ExerciseReviewDto>(_ => throw Record(
            new AiQuotaExceededException("llm_tokens", "month_batch_reserve", 90, 90)));
        _evaluation.EvaluateAsync(Arg.Any<EvaluateExerciseRequestDto>())
            .Returns(_ => Record(new ExerciseEvaluationResult(true, 90, null, null)));

        (await _ai.HasBatchAllowanceAsync()).Should().BeFalse();
        await _ai.StructureAsync(new StructureMaterialRequestDto("Материал"));
        await _ai.GenerateAsync(new GenerateExercisesRequestDto(structure));
        await _ai.RewriteExerciseAsync(adaptation);
        var review = () => _ai.ReviewExerciseAsync(adaptation);
        (await review.Should().ThrowAsync<AiOperationException>()).Which.Failure.Should().Be(AiFailure.QuotaExceeded);
        await _ai.EvaluateAsync(new EvaluateExerciseRequestDto("free_text", null, adaptation.Content, adaptation.Content));

        seen.Should().Equal(AiWorkloadClass.Batch, AiWorkloadClass.Batch, AiWorkloadClass.Batch,
            AiWorkloadClass.Batch, AiWorkloadClass.Interactive);
    }

    [Test]
    public async Task Invalid_input_and_missing_organization_never_reach_the_provider()
    {
        var oversized = new string('a', AiRequestSizeLimits.MaximumSourceMaterialCharacters + 1);
        var answer = JsonSerializer.SerializeToElement(oversized);
        Func<Task>[] actions =
        [
            () => _ai.GenerateTextAsync("system", oversized),
            () => _ai.EvaluateAsync(new EvaluateExerciseRequestDto("free_text", null, answer, answer)),
            () => _ai.StructureAsync(new StructureMaterialRequestDto(oversized)),
            () => _ai.GenerateAsync(new GenerateExercisesRequestDto(null!)),
            () => _ai.RewriteExerciseAsync(new AdaptExerciseRequestDto("", answer)),
            () => _ai.ReviewExerciseAsync(new AdaptExerciseRequestDto("", answer)),
            () => _ai.SynthesizeSpeechAsync(" ", null)
        ];
        foreach (var action in actions)
        {
            (await action.Should().ThrowAsync<AiOperationException>()).Which.Failure.Should().Be(AiFailure.InvalidRequest);
        }

        var missing = Create(AiTestScope.Create(_account, hasOrganization: false));
        var send = () => missing.GenerateTextAsync("system", "prompt");
        (await send.Should().ThrowAsync<AiOperationException>()).Which.Failure.Should().Be(AiFailure.AccessDenied);
        await _chat.DidNotReceiveWithAnyArgs().GenerateTextAsync(default!, default!, default, default, default);
        await _evaluation.DidNotReceiveWithAnyArgs().EvaluateAsync(default!, default);
    }

    [Test]
    public async Task Chat_preserves_history_and_stop_signal_and_translates_a_failure_after_the_first_delta()
    {
        const string providerDetail = "fixture-upstream-detail-b4aa637e";
        const string providerToken = "fixture-token-785baab1";
        var history = new[] { new AiChatMessage("user", "Привет") };
        _chat.SendChatMessageAsync("system", Arg.Is<List<DialogMessage>>(messages =>
                messages.Count == 1 && messages[0].Role == "user" && messages[0].Content == "Привет"))
            .Returns(new ChatMessageResult { Content = "Ответ", IsStopSignal = true });
        _chat.StreamChatMessageAsync("system", Arg.Any<List<DialogMessage>>())
            .Returns(PartialStream($"{providerDetail} Bearer {providerToken}"));

        (await _ai.SendChatMessageAsync("system", history)).Should().Be(new AiChatReply("Ответ", true));
        await using var iterator = _ai.StreamChatMessageAsync("system", history).GetAsyncEnumerator();
        (await iterator.MoveNextAsync()).Should().BeTrue();
        iterator.Current.Should().Be("Начало");
        var next = () => iterator.MoveNextAsync().AsTask();
        var error = (await next.Should().ThrowAsync<AiOperationException>()).Which;
        error.Failure.Should().Be(AiFailure.Provider);
        error.UpstreamStatusCode.Should().Be(502);
        error.InnerException.Should().BeNull();
        error.ToString().Should().NotContain(providerDetail).And.NotContain(providerToken);
    }

    private static async IAsyncEnumerable<string> PartialStream(string providerMessage)
    {
        yield return "Начало";
        await Task.Yield();
        throw new OpenAiRequestException(providerMessage, 502);
    }

    [Test]
    public async Task Cancelling_a_request_is_not_a_provider_error()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var action = () => _ai.GenerateTextAsync("system", "prompt", cancellation.Token);
        await action.Should().ThrowAsync<OperationCanceledException>();
        await _chat.DidNotReceiveWithAnyArgs().GenerateTextAsync(default!, default!, default, default, default);
    }

    [Test]
    public async Task Speech_preserves_stream_ownership_and_voice_id()
    {
        _speech.IsConfigured.Returns(true);
        var stream = new MemoryStream([1, 2, 3]);
        _speech.SynthesizeSpeechAsync("Слова", "voice").Returns(stream);

        await using var result = await _ai.SynthesizeSpeechAsync("Слова", "voice");
        result.Should().BeSameAs(stream);
        result.ReadByte().Should().Be(1);
    }

    [Test]
    public async Task Voice_checks_the_authenticated_account_exercise_connection_and_lease()
    {
        var exercise = Guid.NewGuid();
        var connection = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var lease = new CallAllowance(_account.ToString(), Session: exercise.ToString(),
            Connection: connection.ToString(), Since: now, Until: now + CallAllowance.LeaseMilliseconds);
        _allowances.ReadAsync(_account, default).Returns(lease, lease, lease, lease with { Until = now });

        (await _ai.ReadExerciseCallAsync(exercise, connection)).Connected.Should().BeTrue();
        (await _ai.ReadExerciseCallAsync(Guid.NewGuid(), connection)).Connected.Should().BeFalse();
        (await _ai.ReadExerciseCallAsync(exercise, Guid.NewGuid())).Connected.Should().BeFalse();
        (await _ai.ReadExerciseCallAsync(exercise, connection)).Connected.Should().BeFalse();

        var anonymous = Create(AiTestScope.Create());
        var action = () => anonymous.ReadExerciseCallAsync(exercise, connection);
        (await action.Should().ThrowAsync<AiOperationException>()).Which.Failure.Should().Be(AiFailure.AccessDenied);
        await _allowances.Received(4).ReadAsync(_account, default);
    }
}
