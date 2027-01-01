using FluentAssertions;
using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Contracts.Ai;
using Sellevate.Learning.Infrastructure.Ai;

namespace Sellevate.Learning.Tests.Unit;

[TestFixture]
public sealed class OpenAiProviderErrorTests
{
    private static AiChatClient RejectingClient(AiFailure failure, int? statusCode = null)
    {
        var ai = Substitute.For<ILearningAi>();
        ai.SendChatMessageAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<AiChatMessage>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<AiChatReply>(new AiOperationException(failure, statusCode)));
        return new AiChatClient(ai);
    }

    [Test]
    public async Task InvalidRequest_PreservesStatusAndRedactsProviderDetail()
    {
        var service = RejectingClient(AiFailure.InvalidRequest, 400);
        var act = () => service.SendChatMessageAsync("secret system prompt", []);

        var exception = (await act.Should().ThrowAsync<OpenAiRequestException>()).Which;
        exception.StatusCode.Should().Be(400);
        exception.Message.Should().Be("AI provider error");
        exception.InnerException.Should().BeNull();
    }

    [TestCase(AiFailure.PaymentRequired, typeof(OpenAiPaymentRequiredException))]
    [TestCase(AiFailure.RateLimited, typeof(OpenAiRateLimitException))]
    [TestCase(AiFailure.Authentication, typeof(OpenAiAuthenticationException))]
    [TestCase(AiFailure.Provider, typeof(OpenAiRequestException))]
    [TestCase(AiFailure.QuotaExceeded, typeof(OpenAiRateLimitException))]
    [TestCase(AiFailure.AccessDenied, typeof(OpenAiRequestException))]
    [TestCase((AiFailure)999, typeof(OpenAiRequestException))]
    public async Task ProviderFailureCode_MapsOntoItsTypedException(AiFailure failure, Type exceptionType)
    {
        var service = RejectingClient(failure);
        var act = () => service.SendChatMessageAsync("system", []);
        (await act.Should().ThrowAsync<OpenAiException>()).Which.Should().BeOfType(exceptionType);
    }

    [Test]
    public async Task Chat_MapsTurnAndSignalsAcrossTheModuleBoundary()
    {
        var ai = Substitute.For<ILearningAi>();
        using var lifetime = new CancellationTokenSource();
        ai.SendChatMessageAsync("system", Arg.Is<IReadOnlyList<AiChatMessage>>(history =>
                history.Count == 1 && history[0] == new AiChatMessage("user", "answer")), lifetime.Token)
            .Returns(new AiChatReply("reply", true));
        var service = new AiChatClient(ai);

        var result = await service.SendChatMessageAsync(
            "system", [new DialogMessage { Role = "user", Content = "answer" }], lifetime.Token);

        result.Content.Should().Be("reply");
        result.IsStopSignal.Should().BeTrue();
    }

    [Test]
    public async Task Streaming_TranslatesFailureAfterAnInitialFrame()
    {
        var ai = Substitute.For<ILearningAi>();
        ai.StreamChatMessageAsync("system", Arg.Any<IReadOnlyList<AiChatMessage>>(), Arg.Any<CancellationToken>())
            .Returns(PartialStream());
        var service = new AiChatClient(ai);

        await using var iterator = service.StreamChatMessageAsync("system", []).GetAsyncEnumerator();
        (await iterator.MoveNextAsync()).Should().BeTrue();
        iterator.Current.Should().Be("first");
        var next = () => iterator.MoveNextAsync().AsTask();
        await next.Should().ThrowAsync<OpenAiRateLimitException>();

        static async IAsyncEnumerable<string> PartialStream()
        {
            yield return "first";
            await Task.Yield();
            throw new AiOperationException(AiFailure.QuotaExceeded);
        }
    }

    [Test]
    public async Task Cancellation_PropagatesToGenerationWithoutTranslation()
    {
        using var lifetime = new CancellationTokenSource();
        lifetime.Cancel();
        var ai = Substitute.For<ILearningAi>();
        ai.GenerateTextAsync("system", "question", lifetime.Token).Returns(Task.FromCanceled<string>(lifetime.Token));
        var service = new AiChatClient(ai);
        var act = () => service.GenerateTextAsync("system", "question", lifetime.Token);
        (await act.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(lifetime.Token);
    }
}
