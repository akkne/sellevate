using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NUnit.Framework;
using Sellevate.Ai.Features.Dialog;
using Sellevate.Ai.Features.Dialog.Models;
using Sellevate.Ai.Features.Dialog.Services.Abstract;
using Sellevate.Ai.Infrastructure.Learning;

namespace Sellevate.Ai.Tests.Unit;

/// <summary>
/// A rejected or unreachable LLM must degrade into a meaningful status code. Before this,
/// a provider 400 escaped <see cref="DialogController"/> as an unhandled exception, which
/// the pipeline turned into a 500 and logged as a service defect.
/// </summary>
[TestFixture]
public class DialogControllerProviderFailureTests
{
    private IDialogService _dialogService = null!;
    private DialogController _controller = null!;

    [SetUp]
    public void SetUp()
    {
        _dialogService = Substitute.For<IDialogService>();
        _dialogService.IsOpenAiConfigured.Returns(true);

        _controller = new DialogController(
            _dialogService,
            Substitute.For<IScenarioValidationService>(),
            Substitute.For<ISkillLookupClient>(),
            NullLogger<DialogController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())], "test"))
                }
            }
        };
    }

    private void FailSendMessageWith(Exception exception) =>
        _dialogService
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<DialogMessage>(_ => throw exception);

    private Task<IActionResult> SendMessageAsync() =>
        _controller.SendMessage("session-1", new SendMessageRequestDto { Content = "привет" });

    [Test]
    public async Task SendMessage_ReturnsBadGateway_WhenProviderRejectsTheRequest()
    {
        FailSendMessageWith(new OpenAiRequestException("AI provider error", 400));

        var result = await SendMessageAsync();

        result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(502);
    }

    [Test]
    public async Task SendMessage_ReturnsServiceUnavailable_WhenProviderIsUnreachable()
    {
        FailSendMessageWith(new HttpRequestException("connection refused"));

        var result = await SendMessageAsync();

        result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(503);
    }

    [Test]
    public async Task SendMessage_ReturnsTooManyRequests_WhenProviderRateLimits()
    {
        FailSendMessageWith(new OpenAiRateLimitException("slow down"));

        var result = await SendMessageAsync();

        result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(429);
    }

    [Test]
    public async Task CompleteSession_ReturnsBadGateway_WhenFeedbackGenerationIsRejected()
    {
        _dialogService
            .CompleteSessionAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns<DialogFeedbackResult?>(_ => throw new OpenAiRequestException("AI provider error", 400));

        var result = await _controller.CompleteSession("session-1");

        result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(502);
    }

    [Test]
    public async Task CompleteSession_returns_a_safe_retry_message_when_submission_fails_after_grading()
    {
        _dialogService.CompleteSessionAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns<DialogFeedbackResult?>(_ => throw new DialogEvaluationPendingException(new InvalidOperationException("private")));

        var result = (await _controller.CompleteSession("session-1")).Should().BeOfType<ObjectResult>().Which;
        result.StatusCode.Should().Be(503);
        result.Value!.ToString().Should().Contain("Оценка сохранена").And.NotContain("private");
    }

    [TestCase("crm-archive")]
    [TestCase(null)]
    public async Task StartSession_PreservesThePersonaChoiceForServiceValidation(string? scenarioId)
    {
        _dialogService.StartSessionAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>(), null,
            Arg.Any<CustomScenarioContext>(), Arg.Any<CancellationToken>())
            .Returns(new DialogSession { Id = "practice" });

        var result = await _controller.StartSession(new StartSessionRequestDto { PersonaId = "whole-bill", ScenarioId = scenarioId });
        result.Should().BeOfType<OkObjectResult>();
        await _dialogService.Received().StartSessionAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>(), null,
            Arg.Is<CustomScenarioContext?>(item => item != null && item.ScenarioId == scenarioId && item.PersonaId == "whole-bill"),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task StartSession_ReturnsBadGateway_WhenProviderRejectsTheRequest()
    {
        _dialogService
            .StartSessionAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>(),
                Arg.Any<CompanyCallContext?>(), Arg.Any<CustomScenarioContext?>(), Arg.Any<CancellationToken>())
            .Returns<DialogSession>(_ => throw new OpenAiRequestException("AI provider error", 400));

        var result = await _controller.StartSession(new StartSessionRequestDto
        {
            BundleId = Guid.NewGuid(),
            ModeId = Guid.NewGuid()
        });

        result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(502);
    }
}
