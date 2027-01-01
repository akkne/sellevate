using System.Text.Json;
using FluentAssertions;
using NSubstitute;
using NUnit.Framework;
using Sellevate.Ai.Eventing;
using Sellevate.Ai.Features.Dialog.Buyer;
using Sellevate.Ai.Features.Dialog.Coaching;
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
        probe.Sessions.ListForUserAsync(BuyerProbe.UserId, Arg.Any<CancellationToken>()).Returns(
            new List<DialogHistoryEntry>
            {
                new(visible.Id, visible.BundleId, visible.ModeId, DialogSessionStatus.Active, visible.Messages.Count, 0,
                    visible.CreatedAt, null, scenario.Title, scenario.Industry, null)
            });
        var summary = (await probe.Service.GetUserSessionsAsync(BuyerProbe.UserId)).Single();
        summary.ModeTitle.Should().Be(scenario.Title);
        summary.BundleTitle.Should().Be(scenario.Industry);
    }

    [Test]
    public async Task EveryCatalogOpeningAndDiscoveryPromptMatchesAcrossChatAndSpeech()
    {
        const string opening = "Добрый день! Удобно сейчас обсудить наше предложение?";
        const string question = "Что для вас особенно важно при выборе?";
        var greetings = new HashSet<string>();
        var discoveries = new HashSet<string>();
        foreach (var scenario in BuyerScenarios.All)
        {
            await using var probe = new BuyerProbe();
            await probe.StartCaseAsync(scenario.Id, "standard");
            probe.Session.PartnerVoice.Should().Be(scenario.Voice);
            await probe.SayAsync(opening);
            var first = probe.Transport.SystemPrompt;
            first.Should().Contain(scenario.Brief).And.NotContain(scenario.Goal)
                .And.NotContain(scenario.HiddenNeed).And.NotContain(scenario.BadExperience).And.NotContain(scenario.Alternative);
            greetings.Add(first).Should().BeTrue(scenario.Id);

            probe.Transport.Answer = ProbeTransport.AlternateReply;
            await probe.SayAsync(question);
            var next = probe.Transport.SystemPrompt;
            next.Should().Contain(scenario.HiddenNeed).And.NotContain(scenario.BadExperience).And.NotContain(scenario.Alternative);
            discoveries.Add(next).Should().BeTrue(scenario.Id);
            var state = probe.Session.Messages[^2].BuyerState;

            probe.Session.Messages.Clear();
            probe.Transport.Answer = ProbeTransport.RawReply;
            await probe.SpeakAsync(opening);
            probe.Transport.SystemPrompt.Should().Be(first);
            probe.Transport.Answer = ProbeTransport.AlternateReply;
            await probe.SpeakAsync(question);
            probe.Transport.SystemPrompt.Should().Be(next);
            probe.Session.Messages[^2].BuyerState.Should().Be(state);
            probe.Transport.Calls.Should().Be(4);
            probe.Syntheses.Should().Be(2);
        }
    }

    [Test]
    public void PlanRecommendsAPublicBriefInAnotherIndustryAndChangesTheCaseForRepeatedSkills()
    {
        var reachable = new HashSet<string>();
        foreach (var scenario in BuyerScenarios.All)
        {
            var profile = new BuyerProfile(BuyerCatalog.GetPersona(scenario), scenario, BuyerLevel.Standard, scenario.BudgetRubles, false);
            foreach (var challenge in Enum.GetValues<BuyerDriver>())
            {
                var suggestions = new HashSet<string>();
                for (var attempts = 0; attempts <= 5; attempts++)
                {
                    var next = BuyerCatalog.Recommend(challenge, profile, attempts)!;
                    next.Driver.Should().Be(challenge);
                    next.Industry.Should().NotBe(scenario.Industry);
                    BuyerCatalog.GetPersona(next).Id.Should().NotBe(profile.Persona.Id);
                    suggestions.Add(next.Id).Should().BeTrue();
                    if (attempts == 0)
                    {
                        reachable.Add(next.Id);
                    }
                }
            }
        }

        reachable.Should().BeEquivalentTo(BuyerScenarios.All.Select(scenario => scenario.Id));
    }

    [Test]
    public async Task CompletionRecommendsAReachableCaseWithoutExposingHiddenFacts()
    {
        await using var probe = new BuyerProbe();
        await probe.StartCaseAsync("crm-archive");
        await probe.SayAsync("Какой у вас бюджет?");
        probe.Transport.Answer = """{"score":7,"confidence":20,"structure":18,"objection":15,"goal":22,"evidence":[0]}""";
        var report = (await probe.GradeAsync())!;
        var plan = DialogCompletionDto.FromResult(report).TrainingPlan;
        plan[0].PracticeScenario.Should().BeNull();
        var recommendation = plan[1].PracticeScenario!;
        plan[1].Skill.Should().Be(CoachingCatalog.Budget.Code);
        var next = BuyerCatalog.Find(recommendation.ScenarioId);
        next.Driver.Should().Be(BuyerDriver.Cost);
        next.Title.Should().Be(recommendation.Title);
        var wire = JsonSerializer.SerializeToElement(recommendation, BuyerProbe.Json);
        wire.EnumerateObject().Select(property => property.Name).Should().BeEquivalentTo("scenarioId", "title");
        var library = (await probe.Service.GetBuyerLibraryAsync())!;
        library.Scenarios.Should().Contain(entry => entry.Id == recommendation.ScenarioId);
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

    [TestCase(true)]
    [TestCase(false)]
    public async Task Completion_retries_only_the_saved_fact_after_a_failed_handler_or_lost_ack(bool handlerFailed)
    {
        await using var probe = new BuyerProbe();
        await probe.StartCaseAsync("crm-archive");
        await probe.SayAsync("Когда будет удобно обсудить условия?");
        probe.Transport.Answer = """{"score":8,"confidence":80,"structure":80,"objection":80,"goal":80,"evidence":[0]}""";
        var published = new List<DialogEvaluatedEvent>();
        probe.Events.PublishEvaluatedAsync(Arg.Any<DialogEvaluatedEvent>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                published.Add(call.Arg<DialogEvaluatedEvent>());
                return handlerFailed && published.Count == 1
                    ? Task.FromException(new InvalidOperationException("Failed to apply progress"))
                    : Task.CompletedTask;
            });
        if (!handlerFailed)
        {
            probe.Sessions.MarkEvaluationAppliedAsync(probe.Session.Id, BuyerProbe.UserId, Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromException<bool>(new InvalidOperationException("Lost acknowledgement")), Task.FromResult(true));
        }

        var first = () => probe.GradeAsync();
        await first.Should().ThrowAsync<DialogEvaluationPendingException>();
        var attempts = probe.Transport.Calls;
        probe.Session.Status.Should().Be(DialogSessionStatus.Completed);
        probe.Session.Feedback!.PendingEvaluation.Should().NotBeNull();
        var score = probe.Session.Feedback.Score;

        probe.Transport.FailRequest = true;
        var retry = (await probe.GradeAsync())!;
        retry.Feedback.Score.Should().Be(score);
        retry.Feedback.PendingEvaluation.Should().BeNull();
        (await probe.GradeAsync())!.Feedback.Score.Should().Be(score);

        probe.Transport.Calls.Should().Be(attempts);
        published.Should().HaveCount(2);
        published[1].Should().Be(published[0]);
        published[1].SessionId.Should().Be(probe.Session.Id);
        published[1].QualityScore.Should().Be(score * 10);
        published[1].EvaluatedAt.Should().Be(probe.Session.Feedback.GeneratedAt);
        await probe.Sessions.ReceivedWithAnyArgs(1).TryCompleteAsync(default!, default, default!, default, default, default);
    }

    [Test]
    public async Task Opening_an_existing_legacy_grade_never_reissues_its_reward()
    {
        await using var probe = new BuyerProbe();
        await probe.StartAsync();
        probe.Session.Status = DialogSessionStatus.Completed;
        probe.Session.Feedback = new DialogFeedback { Score = 7, ScoreConfirmed = true };
        probe.Session.XpEarned = 17;

        var result = await probe.GradeAsync();

        result!.XpEarned.Should().Be(17);
        probe.Transport.Calls.Should().Be(0);
        await probe.Events.DidNotReceiveWithAnyArgs().PublishEvaluatedAsync(default!, default);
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
        await probe.SpeakAsync("Да, сейчас могу. А какая у вас задача?");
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

    [TestCase("Мне нужно обдумать. endCall:true,", true, "Мне нужно обдумать.")]
    [TestCase("Нужно учесть расходы, endCall: false. Технический хвост.", false, "Нужно учесть расходы")]
    [TestCase("Нужно обсудить выбор. Дополнительно нужно время. ENDcallReason: «отказ»", false,
        "Нужно обсудить выбор. Дополнительно нужно время.")]
    [TestCase("endCall:true, я не знаю.", false, "Простите, можете уточнить?")]
    [TestCase("endCallReason: «договорились»", true, "Спасибо, до свидания.")]
    [TestCase("Прежде чем решать, уточню комплектацию. buyerState: 46.", false,
        "Прежде чем решать, уточню комплектацию.")]
    public async Task NoControlFieldReachesChatCaptionsOrSynthesis(string raw, bool ended, string expected)
    {
        await using var probe = new BuyerProbe();
        await probe.StartCaseAsync("office-lunch");
        probe.Transport.Answer = JsonSerializer.Serialize(new { reply = raw, endCall = ended, endCallReason = (string?)null }, BuyerProbe.Json);
        const string question = "Какие у вас соображения?";
        var chat = await probe.SayAsync(question);
        chat.Content.Should().Be(expected);
        chat.IsStopSignal.Should().Be(ended);
        probe.Session.Messages.Clear();
        var subtitles = await probe.CaptureSubtitlesAsync(question);
        subtitles.Should().Be(expected);
        probe.Session.Messages[^1].Content.Should().Be(expected);
        probe.Session.Messages[^1].IsStopSignal.Should().Be(ended);
        probe.LastSpoken.Should().Be(expected);
        probe.Syntheses.Should().Be(1);
    }

    [TestCase("Максимум 240 тысяч. Всё остальное дороже моего бюджета.", false)]
    [TestCase("Могу назвать только диапазон.", false)]
    [TestCase("Сначала 226 000 рублей, но могу и 245 000.", false)]
    [TestCase("Потолок — 226 тысяч. Что в эту сумму входит?", true)]
    [TestCase("Максимум 226 000 рублей.", true)]
    public async Task ExactLimitIsCheckedBeforeAnyCaptionAndCorrectWordingSurvives(string raw, bool unchanged)
    {
        await using var probe = new BuyerProbe();
        await probe.StartCaseAsync("office-lunch", "novice");
        probe.Transport.Answer = JsonSerializer.Serialize(new { reply = raw, endCall = false, endCallReason = (string?)null }, BuyerProbe.Json);
        const string question = "На какой бюджет вы ориентируетесь?";
        var chat = await probe.SayAsync(question);
        chat.Content.Should().Be(unchanged ? raw : "Мой предел — 226 000 рублей. Что можно предложить в этих рамках?");
        probe.Session.Messages.Clear();
        var subtitles = await probe.CaptureSubtitlesAsync(question);
        subtitles.Should().Be(chat.Content);
        probe.LastSpoken.Should().Be(chat.Content);
        probe.Session.Messages[^1].Content.Should().Be(chat.Content);
        probe.Transport.Calls.Should().Be(2);
    }

    [Test]
    public async Task EarlyBudgetCheckDoesNotDiscloseAnUnearnedLimit()
    {
        await using var probe = new BuyerProbe();
        await probe.StartCaseAsync("office-lunch", "professional");
        const string answer = "Сначала поясните, что входит в стоимость.";
        probe.Transport.Answer = JsonSerializer.Serialize(new { reply = answer, endCall = false }, BuyerProbe.Json);
        var subtitles = await probe.CaptureSubtitlesAsync("Какой у вас бюджет?");
        subtitles.Should().Be(answer);
        probe.Transport.SystemPrompt.Should().NotContain("226");
        probe.LastSpoken.Should().Be(answer);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task FailedGenerationCanBeRetriedWithoutAFalseRepetitionPenalty(bool voice)
    {
        await using var probe = new BuyerProbe();
        await probe.StartCaseAsync("crm-archive");
        const string question = "Удобно сейчас говорить?";
        probe.Transport.FailRequest = true;
        async Task<string> Ask() => voice
            ? await probe.CaptureSubtitlesAsync(question)
            : (await probe.SayAsync(question)).Content;
        Func<Task> first = Ask;
        await first.Should().ThrowAsync<HttpRequestException>();
        await probe.Sessions.DidNotReceiveWithAnyArgs().AppendMessagesAsync(default!, default, default!, default, default);
        probe.Session.Messages.Should().BeEmpty();

        probe.Transport.FailRequest = false;
        (await Ask()).Should().Be(ProbeTransport.Reply);
        probe.Session.Messages.Should().HaveCount(2);
        probe.Session.Messages[0].BuyerState!.Repeats.Should().Be(0);
        probe.Session.Messages[0].BuyerState!.Turn.Should().Be(1);
        await probe.Sessions.Received(1).AppendMessagesAsync(probe.Session.Id, BuyerProbe.UserId,
            Arg.Is<IReadOnlyCollection<DialogMessage>>(pair => pair.Count == 2), 0, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task LosingAConcurrentVoiceWriteDoesNotSynthesizeOrPersistUnconfirmedSpeech()
    {
        await using var probe = new BuyerProbe();
        await probe.StartCaseAsync("crm-archive");
        probe.Sessions.AppendMessagesAsync(probe.Session.Id, BuyerProbe.UserId,
            Arg.Any<IReadOnlyCollection<DialogMessage>>(), 0, Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("История уже изменилась.")));
        var attempt = () => probe.CaptureSubtitlesAsync("Удобно сейчас говорить?");
        await attempt.Should().ThrowAsync<InvalidOperationException>().WithMessage("История уже изменилась.");
        probe.Syntheses.Should().Be(0);
        probe.Session.Messages.Should().BeEmpty();
    }

    [TestCase("Он объяснил: «Я не уверен, я не готов покупать».", "Он объяснил: «Я не уверен, я не готов покупать».")]
    [TestCase("Он объяснил: „Я не уверен, я не готов покупать“.", "Он объяснил: „Я не уверен, я не готов покупать“.")]
    [TestCase("Мой руководитель не готов, не уверен в сроках.", "Мой руководитель не готов, не уверен в сроках.")]
    [TestCase("Я не готов платить 1.5 млн. Мне нужна смета.", "Я не готова платить 1.5 млн. Мне нужна смета.")]
    [TestCase("Вы правда это обещаете?! Мне нужен расчёт.", "Вы правда это обещаете?! Мне нужен расчёт.")]
    [TestCase("Нужно подумать... А что со сроками?", "Нужно подумать... А что со сроками?")]
    [TestCase("Мне сказали «Вы уверены?» и положили трубку.", "Мне сказали «Вы уверены?» и положили трубку.")]
    [TestCase("А адрес пример.рф верный?", "А адрес пример.рф верный?")]
    [TestCase("Думаю, я не готов, пока не сравню цены.", "Думаю, я не готова, пока не сравню цены.")]
    public async Task VoiceAgreementKeepsQuotedSpeechAndPricesAcrossFragments(string raw, string expected)
    {
        await using var probe = new BuyerProbe();
        await probe.StartCaseAsync("crm-archive");
        probe.Transport.Answer = JsonSerializer.Serialize(new { reply = raw, endCall = false }, BuyerProbe.Json);
        const string question = "Уточните, пожалуйста, условия.";
        (await probe.SayAsync(question)).Content.Should().Be(expected);
        probe.Session.Messages.Clear();
        (await probe.CaptureSubtitlesAsync(question)).Should().Be(expected);
        probe.LastSpoken.Should().Be(expected);
        probe.Session.Messages[^1].Content.Should().Be(expected);
    }

    [Test]
    public async Task SelectedVoiceAndTranscriptUseTheSameFirstPersonAgreement()
    {
        await using var probe = new BuyerProbe();
        await probe.StartCaseAsync("crm-archive");
        probe.Transport.Answer = """{"reply":"Я не готов подписать договор. Я не уверен в сроках.","endCall":false,"endCallReason":null}""";
        const string line = "Когда решите по договору?";
        var text = await probe.SayAsync(line);
        text.Content.Should().Be("Я не готова подписать договор. Я не уверена в сроках.");
        probe.Session.Messages.Clear();
        await probe.SpeakAsync(line);
        probe.Session.Messages[^1].Content.Should().Be(text.Content);
        probe.LastSpoken.Should().Be(text.Content);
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
    public async Task AnOrganizationBonusCannotRewardAnEarlyHangupBeyondItsLimit()
    {
        await using var probe = new BuyerProbe();
        probe.Weights.Current.Returns(DialogScoringWeights.Default with { Multiplier = 3 });
        await probe.StartAsync();
        await probe.SayAsync("Удобно говорить?");
        await probe.SayAsync("Что для вас важно?");
        (await probe.SayAsync("Вы идиот!")).IsStopSignal.Should().BeTrue();
        probe.Transport.Answer = """{"score":9,"confidence":20,"structure":20,"objection":20,"goal":20,"evidence":[0]}""";
        var result = (await probe.GradeAsync())!;
        result.Feedback.Score.Should().Be(2);
        result.XpEarned.Should().Be(10);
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
