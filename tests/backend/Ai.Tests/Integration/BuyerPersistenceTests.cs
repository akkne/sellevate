using FluentAssertions;
using Microsoft.Extensions.Configuration;
using MongoDB.Driver;
using NUnit.Framework;
using Sellevate.Ai.Features.Dialog.Buyer;
using Sellevate.Ai.Features.Dialog.Coaching;
using Sellevate.Ai.Features.Dialog.Models;
using Sellevate.Ai.Features.Dialog.Services.Implementation;
using Sellevate.Ai.Infrastructure.Mongo;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Ai.Tests.Integration;

[TestFixture]
[Category("Integration")]
internal sealed class BuyerPersistenceTests
{
    [Test]
    public async Task ResumingAndCompletingStayWithinOneTenantUserAndTranscriptRevision()
    {
        if (!await LocalAiStoreTestSettings.IsMongoReachableAsync())
        {
            Assert.Ignore("MongoDB unavailable");
        }

        using var client = new MongoClient(LocalAiStoreTestSettings.MongoConnectionString());
        var name = $"test_buyers_{Guid.NewGuid():N}";
        try
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { ["Mongo:DatabaseName"] = name }).Build();
            var database = new MongoDbContext(client, configuration);
            DialogSessionRepository Scoped()
            {
                var tenant = new TenantContext();
                tenant.SetOrganization(Guid.NewGuid());
                return new DialogSessionRepository(database, tenant);
            }

            var own = Scoped();
            var other = Scoped();
            var manager = Guid.NewGuid();
            var colleague = Guid.NewGuid();
            var scenario = BuyerCatalog.Find("crm-archive");
            var profile = new BuyerProfile(BuyerCatalog.GetPersona(scenario), scenario,
                BuyerLevel.Advanced, scenario.BudgetRubles, false);
            var session = new DialogSession { UserId = manager, BuyerProfile = profile };
            await own.InsertAsync(session);
            var active = (await own.ListForUserAsync(manager)).Single();
            active.MessageCount.Should().Be(0);
            active.PracticeFocus.Should().BeNull();
            (await other.FindForUserAsync(session.Id, manager)).Should().BeNull();
            (await own.FindForUserAsync(session.Id, colleague)).Should().BeNull();

            const string line = "Что для вас важно?";
            var state = BuyerDynamics.Advance(profile, [], line).State;
            DialogMessage[] turn = [
                new() { Role = "user", Content = line, BuyerState = state },
                new() { Role = "assistant", Content = "Мне нужно проверить скидки." }
            ];
            await own.AppendMessagesAsync(session.Id, manager, turn, 0);
            var stale = () => own.AppendMessagesAsync(session.Id, manager, turn, 0);
            await stale.Should().ThrowAsync<InvalidOperationException>();
            var abandonEmpty = () => own.AbandonAsync(session.Id, manager, 0);
            await abandonEmpty.Should().ThrowAsync<InvalidOperationException>();
            var resumed = (await own.FindForUserAsync(session.Id, manager))!;
            resumed.BuyerProfile.Should().Be(profile);
            resumed.Messages[0].BuyerState.Should().Be(state);
            BuyerDynamics.Advance(resumed.BuyerProfile!, resumed.Messages, line).Reaction.Should().Be(BuyerReaction.Interrupt);

            var feedback = new DialogFeedback
            {
                Summary = "Задача",
                Content = "Разбор",
                Score = 4,
                ScoreConfirmed = true,
                PendingEvaluation = new PendingDialogEvaluation("mode", 7),
                Evidence = [new CoachingPoint("risk", "Риск", 0, line, "Уточните последствия.", false)],
                TrainingPlan = [new TrainingPlanStep("risk", "Риск", "Спросите", "Что помешало?", "Назван риск", 3, false,
                    new PracticeScenario("bakery-route", "Хлеб к открытию"))]
            };
            (await other.TryCompleteAsync(session.Id, manager, feedback, 5, 2)).Should().BeFalse();
            (await own.TryCompleteAsync(session.Id, colleague, feedback, 5, 2)).Should().BeFalse();
            (await own.TryCompleteAsync(session.Id, manager, feedback, 5, 0)).Should().BeFalse();
            var race = await Task.WhenAll(own.TryCompleteAsync(session.Id, manager, feedback, 5, 2),
                own.TryCompleteAsync(session.Id, manager, feedback, 5, 2));
            race.Count(completed => completed).Should().Be(1);
            var tooLate = () => own.AppendMessagesAsync(session.Id, manager, turn, 2);
            await tooLate.Should().ThrowAsync<InvalidOperationException>();
            var saved = (await own.FindForUserAsync(session.Id, manager))!;
            saved.XpEarned.Should().Be(5);
            saved.Feedback!.Evidence.Should().Equal(feedback.Evidence);
            saved.Feedback.TrainingPlan.Should().Equal(feedback.TrainingPlan);
            saved.Feedback.PendingEvaluation.Should().Be(feedback.PendingEvaluation);
            (await other.FindForCompletionAsync(session.Id, manager)).Should().BeNull();
            (await own.FindForCompletionAsync(session.Id, colleague)).Should().BeNull();
            var staff = new TenantContext();
            staff.EnterPlatformMode();
            staff.SetOrganization(Guid.NewGuid());
            var platform = new DialogSessionRepository(database, staff);
            (await platform.FindForUserAsync(session.Id, manager)).Should().NotBeNull();
            (await platform.FindForCompletionAsync(session.Id, manager)).Should().BeNull();
            (await platform.TryClaimEvaluationAsync(session.Id, manager, "platform")).Should().BeNull();
            (await other.TryClaimEvaluationAsync(session.Id, manager, "other")).Should().BeNull();
            (await own.TryClaimEvaluationAsync(session.Id, colleague, "colleague")).Should().BeNull();
            var claim = await own.TryClaimEvaluationAsync(session.Id, manager, "owner");
            claim.Should().Be(new ClaimedDialogEvaluation(session.BundleId, session.ModeId, "mode", 4, 7, 5, saved.Feedback.GeneratedAt));
            (await own.DeleteForUserAsync(session.Id, manager)).Should().BeFalse();
            (await platform.MarkEvaluationAppliedAsync(session.Id, manager, "owner")).Should().BeFalse();
            (await other.MarkEvaluationAppliedAsync(session.Id, manager, "owner")).Should().BeFalse();
            (await own.MarkEvaluationAppliedAsync(session.Id, colleague, "owner")).Should().BeFalse();
            (await own.MarkEvaluationAppliedAsync(session.Id, manager, "stale")).Should().BeFalse();
            (await own.FindForCompletionAsync(session.Id, manager))!.Feedback!.PendingEvaluation!.ClaimId.Should().Be("owner");
            (await own.MarkEvaluationAppliedAsync(session.Id, manager, "owner")).Should().BeTrue();
            var applied = (await own.FindForCompletionAsync(session.Id, manager))!;
            applied.Feedback!.PendingEvaluation.Should().BeNull();
            applied.Feedback.Score.Should().Be(4);
            applied.XpEarned.Should().Be(5);
            (await own.RecentSkillsAsync(manager)).Should().Equal("risk");
            var summary = (await own.ListForUserAsync(manager)).Single();
            summary.Id.Should().Be(session.Id);
            summary.ModeId.Should().Be(session.ModeId);
            summary.ScenarioTitle.Should().Be(scenario.Title);
            summary.Industry.Should().Be(scenario.Industry);
            summary.PracticeFocus.Should().Be("Риск");
            summary.MessageCount.Should().Be(2);
            (await other.RecentSkillsAsync(manager)).Should().BeEmpty();
            (await own.RecentSkillsAsync(colleague)).Should().BeEmpty();

            var unconfirmed = new DialogSession
            {
                UserId = manager,
                Status = DialogSessionStatus.Completed,
                Feedback = new DialogFeedback { ScoreConfirmed = false }
            };
            await own.InsertAsync(unconfirmed);
            (await own.ListGradedForOrganizationAsync(manager, null, 4, 10)).Select(item => item.Id).Should().Equal(session.Id);
            (await own.ListGradedForOrganizationAsync(manager, null, null, 10)).Should().HaveCount(2);
            for (var index = 0; index < 6; index++)
            {
                feedback.TrainingPlan =
                [
                    feedback.TrainingPlan[0] with { Skill = $"skill-{index}" },
                    feedback.TrainingPlan[0] with { Skill = "other", AfterDays = 3 }
                ];
                await own.InsertAsync(new DialogSession
                {
                    UserId = manager,
                    Status = DialogSessionStatus.Completed,
                    Feedback = feedback,
                    CreatedAt = session.CreatedAt.AddMinutes(index + 1),
                    CompletedAt = session.CreatedAt.AddHours(1).AddMinutes(6 - index)
                });
            }

            await own.InsertAsync(new DialogSession
            {
                UserId = manager,
                Status = DialogSessionStatus.Completed,
                Feedback = new DialogFeedback(),
                CreatedAt = session.CreatedAt.AddHours(1)
            });
            (await own.RecentSkillsAsync(manager)).Should().Equal("skill-0", "skill-1", "skill-2", "skill-3", "skill-4");
            var history = await own.ListForUserAsync(manager);
            history.First().PracticeFocus.Should().BeNull();
            history.First().ScenarioTitle.Should().BeNull();
        }
        finally
        {
            await client.DropDatabaseAsync(name);
        }
    }
}
