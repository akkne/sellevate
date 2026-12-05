using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Learning.Common.Constants;
using Sellevate.Learning.Eventing;
using Sellevate.Learning.Features.Assignments.Models;
using Sellevate.Learning.Features.Assignments.Services.Implementation;
using Sellevate.Learning.Features.Exercises.Models;
using Sellevate.Learning.Features.Exercises.Services.Abstract;
using Sellevate.Learning.Features.Exercises.Services.Implementation;
using Sellevate.Learning.Features.Lessons.Models;
using Sellevate.Learning.Features.Lessons.Services.Implementation;
using Sellevate.Learning.Features.SkillTree.Models;
using Sellevate.Learning.Infrastructure.Ai;
using Sellevate.Learning.Infrastructure.Configuration;
using Sellevate.Learning.Infrastructure.Data;
using Sellevate.Learning.Tests.Helpers;

namespace Sellevate.Learning.Tests.Unit;

[TestFixture]
public sealed class ExerciseServiceEventEmissionTests
{
    private static ExerciseEvaluationFactory CreateFactory(LearningDbContext databaseContext, IAiEvaluationClient? grader = null)
    {
        var deterministicStrategies = new IExerciseEvaluationStrategy[]
        {
            new ChooseOptionEvaluationStrategy(),
            new FillBlankEvaluationStrategy(),
            new ReorderEvaluationStrategy(),
            new MatchPairsEvaluationStrategy(),
            new CategorizeEvaluationStrategy(),
            new TheoryCardEvaluationStrategy(),
        };

        return new ExerciseEvaluationFactory(
            deterministicStrategies,
            grader ?? Substitute.For<IAiEvaluationClient>(),
            databaseContext,
            new StubOrganizationProfileProvider());
    }

    private static async Task<(Guid SkillId, Guid LessonId, Guid ExerciseId)> SeedSingleLessonSkillAsync(
        LearningDbContext databaseContext)
    {
        var skillId = Guid.NewGuid();
        var topicId = Guid.NewGuid();
        var lessonId = Guid.NewGuid();
        var exerciseId = Guid.NewGuid();

        databaseContext.Skills.Add(new Skill { Id = skillId, IconicName = "cold-calling", Title = "Cold calling" });
        databaseContext.Topics.Add(new Topic { Id = topicId, SkillId = skillId, IconicName = "basics", Title = "Basics" });
        databaseContext.Lessons.Add(new Lesson { Id = lessonId, TopicId = topicId, Title = "Opening", OrderInTopic = 1 });
        databaseContext.Exercises.Add(new Exercise
        {
            Id = exerciseId,
            LessonId = lessonId,
            Type = ExerciseTypes.ChooseOption,
            OrderInLesson = 1,
            SerializedContent = """{"options":[{"text":"a","is_correct":true},{"text":"b","is_correct":false}]}""",
        });
        await databaseContext.SaveChangesAsync();

        return (skillId, lessonId, exerciseId);
    }

    [Test]
    public async Task SubmitAnswer_PersistsLessonAndHomeworkBeforeReturning()
    {
        await using var db = LearningDbContextFactory.CreateInMemory();
        var (_, lessonId, firstId) = await SeedSingleLessonSkillAsync(db);
        var secondId = Guid.NewGuid();
        db.Exercises.Add(new Exercise
        {
            Id = secondId,
            LessonId = lessonId,
            Type = ExerciseTypes.TheoryCard,
            OrderInLesson = 2,
            SerializedContent = "{}",
        });
        await db.SaveChangesAsync();
        var versions = new LessonVersionService(db);
        var versionId = await versions.EnsurePublishedVersionIdAsync(lessonId);
        var userId = Guid.NewGuid();
        var assignment = new Assignment
        {
            Id = Guid.NewGuid(),
            Status = AssignmentStatuses.Active,
            ActivatedAt = DateTime.UtcNow.AddMinutes(-1),
            Content = JsonSerializer.Serialize(new { items = new[] { new { kind = "lesson_version", reference = versionId, orderIndex = 0 } } }),
            CompletionRule = """{"kind":"exercise_accuracy","minimumAccuracyPercent":65}""",
        };
        db.Assignments.Add(assignment);
        db.AssignmentProgressRecords.Add(new AssignmentProgress { Id = Guid.NewGuid(), AssignmentId = assignment.Id, UserId = userId });
        await db.SaveChangesAsync();
        var events = Substitute.For<ILearningEventPublisher>();
        var evaluator = new AssignmentThresholdEvaluator(db, events, NullLogger<AssignmentThresholdEvaluator>.Instance);
        var service = new ExerciseService(db, CreateFactory(db), events, Substitute.For<IExerciseDialogService>(),
            versions, new StubOrganizationProfileProvider(), evaluator, NullLogger<ExerciseService>.Instance);

        async Task AssertProgressAsync(string lessonStatus, string homeworkStatus, int attempts)
        {
            db.ChangeTracker.Clear();
            (await service.GetLessonsForSkillAsync(userId, "cold-calling"))!.Single().Status.Should().Be(lessonStatus);
            var homework = db.AssignmentProgressRecords.Single(row => row.UserId == userId);
            homework.Status.Should().Be(homeworkStatus);
            homework.AttemptCount.Should().Be(attempts);
            var active = await new MyAssignmentService(db).GetActiveForUserAsync(userId);
            active.Count.Should().Be(homeworkStatus == AssignmentProgressStatuses.Completed ? 0 : 1);
        }

        await service.SubmitExerciseAnswerAsync(userId, firstId, JsonSerializer.SerializeToElement(new { selectedOptionIndex = 1 }));
        await AssertProgressAsync(LessonProgressStatuses.InProgress, AssignmentProgressStatuses.InProgress, 1);
        await service.SubmitExerciseAnswerAsync(userId, secondId, JsonSerializer.SerializeToElement(new { }));
        await AssertProgressAsync(LessonProgressStatuses.Completed, AssignmentProgressStatuses.FailedThreshold, 2);
        await service.SubmitExerciseAnswerAsync(userId, firstId, JsonSerializer.SerializeToElement(new { selectedOptionIndex = 0 }));
        await AssertProgressAsync(LessonProgressStatuses.Completed, AssignmentProgressStatuses.Completed, 3);

        (await evaluator.EvaluateForUserAsync(userId, AssignmentCompletionRuleKinds.ExerciseAccuracy)).Should().Be(0);
        await events.Received(1).PublishAssignmentProgressChangedAsync(
            Arg.Is<AssignmentProgressChangedEvent>(e => e.Status == AssignmentProgressStatuses.Completed), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Regression: finishing a topic's last lesson must roll over and unlock the first lesson of the next
    /// topic, not leave it locked.
    /// </summary>
    [Test]
    public async Task CompletingLastLessonInTopic_UnlocksFirstLessonOfNextTopic()
    {
        await using var databaseContext = LearningDbContextFactory.CreateInMemory();

        var skillId = Guid.NewGuid();
        var topic1Id = Guid.NewGuid();
        var topic2Id = Guid.NewGuid();
        var lesson1Id = Guid.NewGuid();
        var lesson2Id = Guid.NewGuid();
        var exercise1Id = Guid.NewGuid();

        databaseContext.Skills.Add(new Skill { Id = skillId, IconicName = "cold-calling", Title = "Cold calling" });
        databaseContext.Topics.Add(new Topic { Id = topic1Id, SkillId = skillId, IconicName = "basics", Title = "Basics", OrderInSkill = 1 });
        databaseContext.Topics.Add(new Topic { Id = topic2Id, SkillId = skillId, IconicName = "advanced", Title = "Advanced", OrderInSkill = 2 });
        databaseContext.Lessons.Add(new Lesson { Id = lesson1Id, TopicId = topic1Id, Title = "Opening", OrderInTopic = 1 });
        databaseContext.Lessons.Add(new Lesson { Id = lesson2Id, TopicId = topic2Id, Title = "Objections", OrderInTopic = 1 });
        databaseContext.Exercises.Add(new Exercise
        {
            Id = exercise1Id,
            LessonId = lesson1Id,
            Type = ExerciseTypes.ChooseOption,
            OrderInLesson = 1,
            SerializedContent = """{"options":[{"text":"a","is_correct":true},{"text":"b","is_correct":false}]}""",
        });
        await databaseContext.SaveChangesAsync();

        var eventPublisher = Substitute.For<ILearningEventPublisher>();
        var service = new ExerciseService(
            databaseContext, CreateFactory(databaseContext), eventPublisher,
            Substitute.For<IExerciseDialogService>(),
            new LessonVersionService(databaseContext),
            new StubOrganizationProfileProvider(),
            new AssignmentThresholdEvaluator(databaseContext, eventPublisher, NullLogger<AssignmentThresholdEvaluator>.Instance),
            NullLogger<ExerciseService>.Instance);

        var userId = Guid.NewGuid();
        var answer = JsonDocument.Parse("""{"selectedOptionIndex":0}""").RootElement;

        var skillLessons = await service.GetLessonsForSkillAsync(userId, "cold-calling");
        skillLessons!.Single(lesson => lesson.LessonId == lesson2Id).Status.Should().Be(LessonProgressStatuses.Available,
            "the first lesson of each topic is available before the preceding topic is finished");
        (await service.GetLessonsForTopicAsync(userId, topic2Id)).Single().Status.Should().Be(LessonProgressStatuses.Available);

        await service.SubmitExerciseAnswerAsync(userId, exercise1Id, answer);

        var lesson2Progress = databaseContext.UserLessonProgressRecords
            .SingleOrDefault(record => record.UserId == userId && record.LessonId == lesson2Id);

        lesson2Progress.Should().NotBeNull("finishing the last lesson of topic 1 should unlock topic 2");
        lesson2Progress!.Status.Should().Be(LessonProgressStatuses.Available);
    }

    [TestCase(true, """{"text":"Реплика"}""")]
    [TestCase(false, """{"text":"   "}""")]
    [TestCase(false, """{"text":null}""")]
    [TestCase(false, """{}""")]
    public async Task RequiredPracticeCannotBeSkippedOrCompletedWithoutText(bool skipped, string answer)
    {
        await using var databaseContext = LearningDbContextFactory.CreateInMemory();
        var (_, lessonId, exerciseId) = await SeedSingleLessonSkillAsync(databaseContext);
        var exercise = databaseContext.Exercises.Single();
        exercise.Type = ExerciseTypes.FreeText;
        exercise.SerializedContent = """{"practice_mode":"voice_or_text","instruction":"Ответьте","ai_prompt":"private","evaluation_criteria":["Уточняет срок"]}""";
        await databaseContext.SaveChangesAsync();
        var eventPublisher = Substitute.For<ILearningEventPublisher>();
        var service = new ExerciseService(databaseContext, CreateFactory(databaseContext),
            eventPublisher, Substitute.For<IExerciseDialogService>(),
            new LessonVersionService(databaseContext), new StubOrganizationProfileProvider(),
            new AssignmentThresholdEvaluator(databaseContext, eventPublisher, NullLogger<AssignmentThresholdEvaluator>.Instance),
            NullLogger<ExerciseService>.Instance);

        using var payload = JsonDocument.Parse(answer);
        var submit = () => service.SubmitExerciseAnswerAsync(Guid.NewGuid(), exerciseId, payload.RootElement, skipped);
        await submit.Should().ThrowAsync<ExerciseAnswerValidationException>();
        databaseContext.UserExerciseAttempts.Should().BeEmpty();
        databaseContext.UserLessonProgressRecords.Should().BeEmpty();

        var learnerExercises = await service.GetExercisesForLessonAsync(lessonId);
        var learnerContent = learnerExercises!.Single().Content;
        learnerContent.TryGetProperty("ai_prompt", out _).Should().BeFalse();
        learnerContent.GetProperty("evaluation_criteria")[0].GetString().Should().Be("Уточняет срок");
    }

    private sealed class GradingResponseHandler(string body) : HttpMessageHandler
    {
        public string Body { get; set; } = body;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Body) });
    }

    [TestCase("""{"isCorrect":false,"aiFeedback":"Reviewed"}""")]
    [TestCase("""{"score":50,"aiFeedback":"Reviewed"}""")]
    [TestCase("""{"isCorrect":true,"score":999}""")]
    [TestCase("invalid JSON")]
    public async Task UnavailableGradeLeavesAttemptAndProgressEmptyUntilSuccessfulRetry(string incompleteGrade)
    {
        await using var db = LearningDbContextFactory.CreateInMemory();
        var (_, _, exerciseId) = await SeedSingleLessonSkillAsync(db);
        var exercise = db.Exercises.Single();
        exercise.Type = ExerciseTypes.FreeText;
        exercise.SerializedContent = """{"instruction":"Respond","practice_mode":"voice_or_text"}""";
        await db.SaveChangesAsync();

        var response = new GradingResponseHandler(incompleteGrade);
        using var http = new HttpClient(response);
        var tenant = new TenantContext();
        tenant.SetOrganization(Guid.NewGuid());
        var grader = new AiEvaluationClient(http, Options.Create(new AiServiceConfiguration { BaseUrl = "http://ai" }),
            tenant, NullLogger<AiEvaluationClient>.Instance);
        var events = Substitute.For<ILearningEventPublisher>();
        var service = new ExerciseService(db, CreateFactory(db, grader), events,
            Substitute.For<IExerciseDialogService>(), new LessonVersionService(db), new StubOrganizationProfileProvider(),
            new AssignmentThresholdEvaluator(db, events, NullLogger<AssignmentThresholdEvaluator>.Instance),
            NullLogger<ExerciseService>.Instance);
        var user = Guid.NewGuid();
        using var answer = JsonDocument.Parse("""{"text":"My answer"}""");
        var submit = () => service.SubmitExerciseAnswerAsync(user, exerciseId, answer.RootElement);

        await submit.Should().ThrowAsync<InvalidOperationException>();
        db.UserExerciseAttempts.Should().BeEmpty();
        db.UserLessonProgressRecords.Should().BeEmpty();
        events.ReceivedCalls().Should().BeEmpty();

        response.Body = """{"isCorrect":true,"score":80,"aiFeedback":"Reviewed"}""";
        await submit();
        db.UserExerciseAttempts.Single().Score.Should().Be(80);
        db.UserLessonProgressRecords.Should().ContainSingle();
    }

    [Test]
    public async Task LegacyFreeTextCanStillBeSkipped()
    {
        await using var databaseContext = LearningDbContextFactory.CreateInMemory();
        var (_, _, exerciseId) = await SeedSingleLessonSkillAsync(databaseContext);
        var exercise = databaseContext.Exercises.Single();
        exercise.Type = ExerciseTypes.FreeText;
        exercise.SerializedContent = """{"instruction":"Ответьте"}""";
        await databaseContext.SaveChangesAsync();
        var eventPublisher = Substitute.For<ILearningEventPublisher>();
        var service = new ExerciseService(databaseContext, CreateFactory(databaseContext),
            eventPublisher, Substitute.For<IExerciseDialogService>(),
            new LessonVersionService(databaseContext), new StubOrganizationProfileProvider(),
            new AssignmentThresholdEvaluator(databaseContext, eventPublisher, NullLogger<AssignmentThresholdEvaluator>.Instance),
            NullLogger<ExerciseService>.Instance);

        using var payload = JsonDocument.Parse("{}");
        await service.SubmitExerciseAnswerAsync(Guid.NewGuid(), exerciseId, payload.RootElement, isSkipped: true);
        databaseContext.UserExerciseAttempts.Should().ContainSingle();
    }

    [Test]
    public async Task SubmitCorrectAnswer_EmitsExerciseLessonAndSkillCompletedEvents()
    {
        await using var databaseContext = LearningDbContextFactory.CreateInMemory();
        var (skillId, lessonId, exerciseId) = await SeedSingleLessonSkillAsync(databaseContext);

        var eventPublisher = Substitute.For<ILearningEventPublisher>();
        var dialogService = Substitute.For<IExerciseDialogService>();

        var service = new ExerciseService(
            databaseContext, CreateFactory(databaseContext), eventPublisher, dialogService,
            new LessonVersionService(databaseContext),
            new StubOrganizationProfileProvider(),
            new AssignmentThresholdEvaluator(databaseContext, eventPublisher, NullLogger<AssignmentThresholdEvaluator>.Instance),
            NullLogger<ExerciseService>.Instance);

        var userId = Guid.NewGuid();
        var answer = JsonDocument.Parse("""{"selectedOptionIndex":0}""").RootElement;

        var result = await service.SubmitExerciseAnswerAsync(userId, exerciseId, answer);

        result.IsCorrect.Should().BeTrue();
        result.XpEarned.Should().Be(0);

        await eventPublisher.Received(1).PublishExerciseCompletedAsync(
            Arg.Is<ExerciseCompletedEvent>(payload =>
                payload.UserId == userId
                && payload.ExerciseType == ExerciseTypes.ChooseOption
                && payload.IsCorrect
                && payload.Score == 100),
            Arg.Any<CancellationToken>());

        await eventPublisher.Received(1).PublishLessonCompletedAsync(
            Arg.Is<LessonCompletedEvent>(payload =>
                payload.UserId == userId && payload.LessonId == lessonId && payload.BestScore == 100),
            Arg.Any<CancellationToken>());

        await eventPublisher.Received(1).PublishSkillCompletedAsync(
            Arg.Is<SkillCompletedEvent>(payload =>
                payload.UserId == userId && payload.SkillId == skillId),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Lesson completion is <b>attempt-based</b>: attempting the only exercise, even wrongly, means every
    /// exercise has been attempted, so the lesson can still be passed.
    /// </summary>
    [Test]
    public async Task SubmitWrongAnswer_SingleExerciseLesson_StillCompletesLesson()
    {
        await using var databaseContext = LearningDbContextFactory.CreateInMemory();
        var (skillId, lessonId, exerciseId) = await SeedSingleLessonSkillAsync(databaseContext);

        var eventPublisher = Substitute.For<ILearningEventPublisher>();
        var service = new ExerciseService(
            databaseContext, CreateFactory(databaseContext), eventPublisher,
            Substitute.For<IExerciseDialogService>(),
            new LessonVersionService(databaseContext),
            new StubOrganizationProfileProvider(),
            new AssignmentThresholdEvaluator(databaseContext, eventPublisher, NullLogger<AssignmentThresholdEvaluator>.Instance),
            NullLogger<ExerciseService>.Instance);

        var userId = Guid.NewGuid();
        var answer = JsonDocument.Parse("""{"selectedOptionIndex":1}""").RootElement;

        var result = await service.SubmitExerciseAnswerAsync(userId, exerciseId, answer);

        result.IsCorrect.Should().BeFalse();

        await eventPublisher.Received(1).PublishExerciseCompletedAsync(
            Arg.Is<ExerciseCompletedEvent>(payload => !payload.IsCorrect), Arg.Any<CancellationToken>());
        await eventPublisher.Received(1).PublishLessonCompletedAsync(
            Arg.Is<LessonCompletedEvent>(payload =>
                payload.UserId == userId && payload.LessonId == lessonId),
            Arg.Any<CancellationToken>());
        await eventPublisher.Received(1).PublishSkillCompletedAsync(
            Arg.Is<SkillCompletedEvent>(payload =>
                payload.UserId == userId && payload.SkillId == skillId),
            Arg.Any<CancellationToken>());
    }
}
