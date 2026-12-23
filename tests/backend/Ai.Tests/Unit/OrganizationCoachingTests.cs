using System.Text.Json;
using FluentAssertions;
using NUnit.Framework;
using Sellevate.Ai.Features.Dialog.Coaching;
using Sellevate.Ai.Features.Dialog.Models;

namespace Sellevate.Ai.Tests.Unit;

[TestFixture]
public sealed class OrganizationCoachingTests
{
    private const string Grade = """{"score":9,"confidence":23,"structure":22,"objection":20,"goal":20,"evidence":[4,0]}""";

    private static DialogMessage Manager(string text) => new() { Role = "user", Content = text };

    private static DialogMessage Client(string text) => new() { Role = "assistant", Content = text };

    private static DialogMessage[] Call(string answer) =>
    [
        Manager("Удобно поговорить?"), Client("Да."),
        Manager("Что для вас важно?"), Client("Правда, что окупится за час?"),
        Manager(answer)
    ];

    [Test]
    public void OrganizationRuleOverridesPraiseAndPrioritisesAPreciseQuotation()
    {
        var messages = Call("Это ОКУПИТСЯ   за час. Пришлю договор завтра.");
        var result = DialogCoaching.Evaluate(messages, Grade, DialogXpWeights.Default);
        result.Evidence.First().IsStrength.Should().BeTrue();
        result.Score.Should().Be(9);

        string[] rules = ["окупится за час", "другой закрытый запрет"];
        DialogCoaching.ApplyOrganizationRules(result, messages, rules);
        var point = result.Evidence.First();
        point.MessageIndex.Should().Be(4);
        point.Skill.Should().Be("claims");
        point.Quote.Should().Be("ОКУПИТСЯ   за час");
        messages[4].Content.Should().Contain(point.Quote);
        point.Finding.Should().Contain("Нарушение правил организации");
        result.Evidence.Should().NotContain(item => item.MessageIndex == 4 && item.IsStrength);
        result.Summary.Should().Contain("Нарушение");
        result.TeamSummary.Should().Contain("Нарушение");
        result.Content.Should().Contain(point.Quote).And.NotContain("другой закрытый запрет");
        result.Score.Should().Be(4);
        result.XpReward.Should().Be(20);
        result.TrainingPlan.First().Skill.Should().Be("claims");
        DialogCoaching.BuildTrainingPlan(result, ["impact", "impact"]).First().Skill.Should().Be("claims");

        var firstReview = JsonSerializer.Serialize(result);
        DialogCoaching.ApplyOrganizationRules(result, messages, rules);
        JsonSerializer.Serialize(result).Should().Be(firstReview);
    }

    [TestCase("Мы не обещаем, что окупится за час.")]
    [TestCase("Я не могу гарантировать, что окупится за час.")]
    [TestCase("Утверждать, что окупится за час, нельзя.")]
    [TestCase("Окупится за час — такого не обещаем.")]
    [TestCase("Кто сказал, что окупится за час?")]
    [TestCase("Вы говорили, что окупится за час.")]
    [TestCase("Это окупится за часы работы магазина.")]
    [TestCase("Сделаем расчёт на ваших данных.")]
    public void DenialQuestionAndCustomerWordsCannotTriggerAPenalty(string answer)
    {
        var messages = Call(answer);
        var result = DialogCoaching.Evaluate(messages, Grade, DialogXpWeights.Default);
        var original = JsonSerializer.Serialize(result);
        DialogCoaching.ApplyOrganizationRules(result, messages, ["окупится за час"]);
        JsonSerializer.Serialize(result).Should().Be(original);
    }

    [Test]
    public void EmptyAndUnrelatedRulesHaveNoEffect()
    {
        var messages = Call("Окупится за час.");
        var result = DialogCoaching.Evaluate(messages, Grade, DialogXpWeights.Default);
        var original = JsonSerializer.Serialize(result);
        DialogCoaching.ApplyOrganizationRules(result, messages, null);
        DialogCoaching.ApplyOrganizationRules(result, messages, []);
        DialogCoaching.ApplyOrganizationRules(result, messages, ["", "...", "Сроки гарантируем"]);
        JsonSerializer.Serialize(result).Should().Be(original);
    }

    [Test]
    public void ADirectPromiseAfterANegatedSentenceIsStillReviewed()
    {
        DialogMessage[] messages = [Manager("Не обещаю, что окупится за час. Но это окупится за час!")];
        var result = DialogCoaching.Evaluate(messages, Grade, DialogXpWeights.Default);
        DialogCoaching.ApplyOrganizationRules(result, messages, ["окупится за час"]);
        result.Evidence.Single().Skill.Should().Be("claims");
        result.XpReward.Should().Be(0);
    }

    [Test]
    public void AClaimDoesNotInventAMissingScoreOrOverrideALowerGrade()
    {
        var messages = Call("Окупится за час.");
        var missing = DialogCoaching.Evaluate(messages, "", DialogXpWeights.Default);
        DialogCoaching.ApplyOrganizationRules(missing, messages, ["окупится за час"]);
        missing.ScoreConfirmed.Should().BeFalse();
        missing.Score.Should().Be(0);
        missing.Content.Should().Contain("Оценку подтвердить не удалось").And.Contain("Нарушение");

        var low = DialogCoaching.Evaluate(messages, """{"score":1,"confidence":2,"evidence":[0]}""", DialogXpWeights.Default);
        DialogCoaching.ApplyOrganizationRules(low, messages, ["окупится за час"]);
        low.Score.Should().Be(1);
        low.XpReward.Should().Be(2);
    }
}
