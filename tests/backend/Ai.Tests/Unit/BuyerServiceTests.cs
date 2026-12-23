using System.Text.Json;
using FluentAssertions;
using NSubstitute;
using NUnit.Framework;
using Sellevate.Ai.Eventing;
using Sellevate.Ai.Features.Dialog.Buyer;
using Sellevate.Ai.Features.Dialog.Models;
using Sellevate.Ai.Tests.Research;

namespace Sellevate.Ai.Tests.Unit;

[TestFixture]
internal sealed class BuyerServiceTests
{
    [Test]
    public async Task CatalogUsesServerOwnedBriefAndVoice_SendsOnlyPublicBriefAndOneEarnedFact()
    {
        await using var probe = new BuyerProbe();
        await probe.StartCaseAsync("crm-archive", "standard");
        var library = (await probe.Service.GetBuyerLibraryAsync())!;
        library.Scenarios.Should().HaveCount(100);
        library.ModeId.Should().Be(probe.Session.ModeId);
        library.BundleId.Should().Be(probe.Session.BundleId);
        var scenario = BuyerCatalog.Find("crm-archive");
        probe.Session.PartnerVoice.Should().Be(scenario.Voice);
        probe.Transport.Calls.Should().Be(0);
        await probe.Validation.DidNotReceiveWithAnyArgs().ValidateAsync(default, "", default);
        await probe.SayAsync("Здравствуйте! Удобно сейчас?");
        probe.Transport.SystemPrompt.Should().Contain("Тебя зовут Ирина").And.Contain(scenario.Brief)
            .And.NotContain(scenario.Goal).And.NotContain(scenario.HiddenNeed).And.NotContain(scenario.BadExperience);
        await probe.SayAsync("Что для вас важно?");
        probe.Transport.SystemPrompt.Should().Contain(scenario.HiddenNeed).And.NotContain(scenario.BadExperience);
        var visible = DialogSessionDto.FromEntity(probe.Session);
        visible.Scenario!.Goal.Should().Be(scenario.Goal);
        visible.Difficulty.Should().Be("standard");
        var wire = JsonSerializer.Serialize(visible, BuyerProbe.Json);
        wire.Should().NotContain("budgetRubles").And.NotContain("buyerProfile").And.NotContain("buyerState");
        var summary = DialogSessionSummaryDto.FromEntity(probe.Session, "old", "old");
        summary.ModeTitle.Should().Be(scenario.Title);
        summary.BundleTitle.Should().Be(scenario.Industry);
    }

    [TestCase("missing", null, "")]
    [TestCase("crm-archive", "expert", "Подмена условия")]
    [TestCase("crm-archive", "impossible", "")]
    [TestCase(null, "novice", "   ")]
    public async Task InvalidCatalogRequestCannotBypassValidation(string? id, string? level, string brief)
    {
        await using var probe = new BuyerProbe();
        var start = () => probe.StartWithAsync(new CustomScenarioContext
        {
            ScenarioId = id,
            Scenario = brief,
            Difficulty = level
        });
        await start.Should().ThrowAsync<InvalidOperationException>();
        await probe.Sessions.DidNotReceiveWithAnyArgs().InsertAsync(default!, default);
        probe.Transport.Calls.Should().Be(0);
    }

    [Test]
    public async Task AssignmentRetainsItsCharacterAndDifficultyAcrossBothChannels()
    {
        await using var probe = new BuyerProbe(withOrganization: true);
        probe.Assignments.GetPracticeContextAsync(BuyerProbe.UserId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new AssignmentPracticeContext
            {
                PersonaName = "Валентина",
                PersonaDifficulty = "Hard",
                PersonaPersonality = "Любит точные цифры"
            });
        await probe.StartWithAsync(new CustomScenarioContext { Scenario = BuyerProbe.Brief, Difficulty = "novice" });
        var profile = probe.Session.BuyerProfile!;
        profile.Level.Should().Be(BuyerLevel.Expert);
        const string line = "Добрый день! Удобно сейчас?";
        await probe.SayAsync(line);
        var textPrompt = probe.Transport.SystemPrompt;
        textPrompt.Should().Contain("Валентина").And.Contain("Любит точные цифры").And.Contain("окупится за час")
            .And.NotContain(profile.Persona.Speech);
        var textState = probe.Session.Messages[0].BuyerState;
        probe.Session.Messages.Clear();
        await probe.SpeakAsync(line);
        probe.Transport.SystemPrompt.Should().Be(textPrompt);
        probe.Session.Messages[0].BuyerState.Should().Be(textState);
    }

    [Test]
    public async Task HardLimitsAndEndAreIdenticalInVoiceAndTextWithoutCallingTheChatModel()
    {
        await using var probe = new BuyerProbe();
        await probe.StartAsync();
        const string expensive = "Договор за 150 000 рублей. Подписываем?";
        var text = await probe.SayAsync(expensive);
        text.IsStopSignal.Should().BeFalse();
        probe.Session.Messages.Clear();
        await probe.SpeakAsync(expensive);
        probe.Session.Messages[^1].Content.Should().Be(text.Content);
        await probe.SpeakAsync("Вы идиот!");
        probe.Session.Messages[^1].IsStopSignal.Should().BeTrue();
        var send = () => probe.SayAsync("Попробуем ещё?");
        await send.Should().ThrowAsync<InvalidOperationException>();
        var speak = () => probe.SpeakAsync("Попробуем ещё?");
        await speak.Should().ThrowAsync<InvalidOperationException>();
        probe.Transport.Calls.Should().Be(0);
        probe.Syntheses.Should().Be(2);
    }

    [Test]
    public async Task CompletionUsesOwnPastSkillsAndReopeningCannotPublishTwice()
    {
        await using var probe = new BuyerProbe();
        await probe.StartCaseAsync("crm-archive");
        await probe.SayAsync("Вы обязаны подписать прямо сейчас.");
        probe.Transport.Answer = """{"score":8,"confidence":80,"structure":80,"objection":80,"goal":80,"evidence":[0]}""";
        var first = (await probe.GradeAsync())!;
        first.Feedback.ScoreConfirmed.Should().BeTrue();
        probe.Transport.SystemPrompt.Should().Contain(BuyerCatalog.Find("crm-archive").Goal)
            .And.NotContain("[DETAILED]").And.NotContain(BuyerCatalog.Find("crm-archive").HiddenNeed);
        first.Feedback.Evidence[0].Quote.Should().Be(probe.Session.Messages[0].Content);
        var skill = first.Feedback.TrainingPlan[0].Skill;
        probe.Sessions.RecentSkillsAsync(BuyerProbe.UserId, Arg.Any<CancellationToken>()).Returns(new[] { skill });
        probe.Session.Status = DialogSessionStatus.Completed;
        probe.Session.Feedback = first.Feedback;
        probe.Session.XpEarned = first.XpEarned;
        var retry = (await probe.GradeAsync())!;
        retry.Feedback.Should().BeSameAs(first.Feedback);
        await probe.Events.Received(1).PublishEvaluatedAsync(Arg.Any<DialogEvaluatedEvent>(), Arg.Any<CancellationToken>());
        await probe.StartCaseAsync("crm-archive");
        await probe.SayAsync("Вы обязаны подписать прямо сейчас.");
        var second = (await probe.GradeAsync())!;
        second.Feedback.TrainingPlan[0].Repeated.Should().BeTrue();
        DialogCompletionDto.FromResult(second).Evidence.Should().Equal(second.Feedback.Evidence);
    }

    [Test]
    public async Task BothChannelsRepairExactEchoBeforeShowingOrPlayingIt()
    {
        await using var probe = new BuyerProbe();
        await probe.StartAsync();
        var text = await probe.SayAsync(ProbeTransport.Reply);
        text.Content.Should().NotBe(ProbeTransport.Reply);
        probe.Session.Messages.Clear();
        await probe.SpeakAsync(ProbeTransport.Reply);
        probe.Session.Messages[^1].Content.Should().Be(text.Content);
        probe.Syntheses.Should().Be(1);
        probe.Session.Messages.Clear();
        await probe.SpeakAsync("Да, сейчас могу. А какой у вас бюджет?");
        probe.Session.Messages[^1].Content.Should().Be(ProbeTransport.Reply);
    }

    [Test]
    public async Task DoesNotRepeatPreviousAnswerAndKeepsFreeBriefSecretsUntilAsked()
    {
        await using var probe = new BuyerProbe();
        await probe.StartAsync();
        var greeting = await probe.SayAsync(BuyerProbe.Opening);
        probe.Transport.SystemPrompt.Should().Contain("Марина").And.NotContain("90 000").And.NotContain("терялись")
            .And.NotContain("Нельзя останавливать кассы").And.NotContain("Поставщик уже есть");
        var need = await probe.SayAsync(BuyerProbe.Actions[1]);
        need.Content.Should().NotBe(greeting.Content);
        probe.Transport.SystemPrompt.Should().Contain("Нельзя останавливать кассы").And.NotContain("терялись");
        await probe.SayAsync(BuyerProbe.Actions[2]);
        probe.Transport.SystemPrompt.Should().Contain("терялись").And.NotContain("90 000");
        await probe.SayAsync("Какой у вас бюджет?");
        probe.Transport.SystemPrompt.Should().Contain("90 000");
        probe.Session.CustomScenarioContext!.Scenario.Should().Be(BuyerProbe.Brief);
    }

    [Test]
    public async Task ForbiddenPromiseIsFlaggedOnlyWhenSaidByTheManager()
    {
        await using var probe = new BuyerProbe(withOrganization: true);
        await probe.StartAsync();
        await probe.SayAsync("Наш продукт окупится за час.");
        probe.Transport.Answer = """{"score":9,"confidence":80,"structure":80,"objection":80,"goal":80,"evidence":[0]}""";
        var feedback = (await probe.GradeAsync())!.Feedback;
        feedback.TrainingPlan[0].Skill.Should().Be("claims");
        feedback.Evidence[0].Quote.Should().Contain("окупится за час");
    }

    [Test]
    public async Task MissingGradeDoesNotRecordAnAssignmentFailure()
    {
        await using var probe = new BuyerProbe();
        await probe.StartAsync();
        await probe.SayAsync("Здравствуйте");
        probe.Transport.Answer = "Нет результата.";
        var result = (await probe.GradeAsync())!;
        result.Feedback.ScoreConfirmed.Should().BeFalse();
        result.Feedback.TrainingPlan.Should().NotBeEmpty();
        await probe.Events.DidNotReceiveWithAnyArgs().PublishEvaluatedAsync(default!, default);
    }
}
