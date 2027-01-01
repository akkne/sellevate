using FluentAssertions;
using NUnit.Framework;
using Sellevate.Ai.Features.Dialog.Coaching;

namespace Sellevate.Ai.Tests.Unit;

[TestFixture]
public class DialogFeedbackSectionTests
{
    [TestCase("[SUMMARY] Ваш итог [DETAILED] Ваш разбор [TEAM_SUMMARY] Менеджер уточнил сроки.")]
    [TestCase("{team_summary} Менеджер уточнил сроки. [SUMMARY] Ваш итог [DETAILED] Ваш разбор")]
    public void SplitTeamSummary_KeepsTheTwoAudiencesSeparate(string feedback)
    {
        var (learner, team) = LegacyFeedback.SplitTeamSummary(feedback);
        team.Should().Be("Менеджер уточнил сроки.");
        LegacyFeedback.ExtractSummaryAndContent(learner).Should().Be(("Ваш итог", "Ваш разбор"));
    }

    [TestCase("[SUMMARY] Итог [DETAILED] Разбор")]
    [TestCase("[DETAILED] Разбор [SUMMARY] Итог")]
    [TestCase("{summary} Итог {detailed} Разбор")]
    [TestCase("Итог [DETAILED] Разбор")]
    public void ExtractSummaryAndContent_ReturnsBothSectionsWithoutMarkers(string response)
    {
        LegacyFeedback.ExtractSummaryAndContent(response).Should().Be(("Итог", "Разбор"));
    }
}
