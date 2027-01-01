using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Contracts.Ai;
using Sellevate.BuildingBlocks.Contracts.Learning;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.Learning.Eventing;
using Sellevate.Learning.Features.Assignments.Services.Abstract;
using Sellevate.Learning.Features.Exercises;
using Sellevate.Learning.Features.Exercises.Models;
using Sellevate.Learning.Features.Exercises.Services.Abstract;
using Sellevate.Learning.Features.SkillTree.Models;

namespace Sellevate.Learning.Tests.Unit;

[TestFixture]
public sealed class LearningModuleTests
{
    [Test]
    public async Task RequiredEvents_UseStableDomainIdentifiers()
    {
        var events = Substitute.For<IModuleEvents>();
        var publisher = new LearningEventPublisher(events);
        var learner = Guid.NewGuid();
        var attempt = new ExerciseCompletedEvent(learner, "choose_option", 100, true, Guid.NewGuid());
        var lesson = new LessonCompletedEvent(learner, Guid.NewGuid(), 80);
        var skill = new SkillCompletedEvent(learner, Guid.NewGuid());

        await publisher.PublishExerciseCompletedAsync(attempt);
        await publisher.PublishLessonCompletedAsync(lesson);
        await publisher.PublishSkillCompletedAsync(skill);

        Received.InOrder(() =>
        {
            events.Raise(Topics.ExerciseCompleted, attempt, null);
            events.Raise(Topics.LessonCompleted, lesson, null);
            events.Raise(Topics.SkillCompleted, skill, null);
        });
    }

    [Test]
    public async Task CancelledOperation_DoesNotStageACompletion()
    {
        var events = Substitute.For<IModuleEvents>();
        var publisher = new LearningEventPublisher(events);
        var act = () => publisher.PublishSkillCompletedAsync(
            new SkillCompletedEvent(Guid.NewGuid(), Guid.NewGuid()), new CancellationToken(true));

        await act.Should().ThrowAsync<OperationCanceledException>();
        events.ReceivedCalls().Should().BeEmpty();
    }

    [Test]
    public async Task PracticeContext_RequiresTheAuthenticatedLearnerAndPropagatesCancellation()
    {
        await using var database = LearningDbContextFactory.CreateInMemory();
        var learner = Guid.NewGuid();
        var assignments = Substitute.For<IMyAssignmentService>();
        var accessor = new HttpContextAccessor { HttpContext = Principal(learner) };
        var queries = new LearningQueries(database, assignments, accessor);
        using var lifetime = new CancellationTokenSource();
        var practice = new AssignmentPracticeInfo(Guid.NewGuid(), "Practice", null, "Title", null, null, null);
        assignments.GetPracticeContextAsync(learner, "cold-call", lifetime.Token).Returns(practice);

        (await queries.GetPracticeContextAsync(Guid.NewGuid(), "cold-call", lifetime.Token)).Should().BeNull();
        (await queries.GetPracticeContextAsync(learner, "cold-call", lifetime.Token)).Should().Be(practice);
        accessor.HttpContext = null;
        (await queries.GetPracticeContextAsync(learner, "cold-call", lifetime.Token)).Should().BeNull();
        assignments.ReceivedCalls().Should().ContainSingle();
    }

    [Test]
    public async Task AiSkillLookup_DoesNotExposeAnotherOrganizationsLibrary()
    {
        var own = LearningDbContextFactory.DefaultOrganizationId;
        await using var database = LearningDbContextFactory.CreateInMemory();
        database.Skills.AddRange(
            new Skill { Id = Guid.NewGuid(), Title = "Shared" },
            new Skill { Id = Guid.NewGuid(), Title = "Own", OrganizationId = own },
            new Skill { Id = Guid.NewGuid(), Title = "Hidden", OrganizationId = Guid.NewGuid() });
        await database.SaveChangesAsync();

        var queries = new LearningQueries(database, Substitute.For<IMyAssignmentService>(), new HttpContextAccessor());
        (await queries.GetSkillsAsync()).Select(skill => skill.Title).Should().BeEquivalentTo(["Shared", "Own"]);
    }

    [TestCase(0L, true, 429)]
    [TestCase(30_000L, false, 409)]
    public async Task ExerciseVoice_RejectsExhaustedOrDisconnectedCalls(long remaining, bool connected, int status)
    {
        var exerciseId = Guid.NewGuid();
        var connection = Guid.NewGuid();
        var exercises = Substitute.For<IExerciseService>();
        var ai = Substitute.For<ILearningAi>();
        ai.ReadExerciseCallAsync(exerciseId, connection, CancellationToken.None)
            .Returns(new ExerciseCallAllowance(remaining, connected));

        var controller = Controller(exercises, Guid.NewGuid());
        await controller.StreamVoiceMessage(exerciseId, new ExerciseVoiceRequestDto("hi", connection), ai, CancellationToken.None);

        controller.Response.StatusCode.Should().Be(status);
        exercises.DidNotReceiveWithAnyArgs().StreamExerciseVoiceAsync(default, default, null!, default);
    }

    [Test]
    public async Task ExerciseVoice_ForwardsOnlyFramesAllowedByThisConnection()
    {
        var user = Guid.NewGuid();
        var exercise = Guid.NewGuid();
        var connection = Guid.NewGuid();
        var exercises = Substitute.For<IExerciseService>();
        var ai = Substitute.For<ILearningAi>();
        ai.ReadExerciseCallAsync(exercise, connection, Arg.Any<CancellationToken>())
            .Returns(new ExerciseCallAllowance(60_000, true), new ExerciseCallAllowance(50_000, true), new ExerciseCallAllowance(0, false));
        exercises.StreamExerciseVoiceAsync(user, exercise, "hi", Arg.Any<CancellationToken>()).Returns(Frames());

        var controller = Controller(exercises, user);
        await controller.StreamVoiceMessage(exercise, new ExerciseVoiceRequestDto("hi", connection), ai, CancellationToken.None);

        controller.Response.StatusCode.Should().Be(200);
        controller.Response.ContentType.Should().Be("application/octet-stream");
        ((MemoryStream)controller.Response.Body).ToArray().Should().Equal(
            0, 0, 0, 2, 0, 0, 0, 1, (byte)'A', 0, 0, 0, 2, 3, 5);
        await ai.Received(3).ReadExerciseCallAsync(exercise, connection, Arg.Any<CancellationToken>());

        static async IAsyncEnumerable<VoiceStreamChunk> Frames()
        {
            yield return new VoiceStreamChunk("A", [3, 5], IsStopSignal: true, IsFinal: false);
            await Task.Yield();
            yield return new VoiceStreamChunk("B", [7], IsStopSignal: false, IsFinal: true);
        }
    }

    private static ExerciseController Controller(IExerciseService exercises, Guid user)
    {
        var context = Principal(user);
        context.Response.Body = new MemoryStream();
        return new ExerciseController(exercises, NullLogger<ExerciseController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
        };
    }

    private static DefaultHttpContext Principal(Guid user) => new()
    {
        User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.ToString())], "Test")),
    };
}
