using FluentAssertions;
using NUnit.Framework;
using Sellevate.Ai.Features.Dialog.Services.Implementation;

namespace Sellevate.Ai.Tests.Unit;

[TestFixture]
public class DialogFeedbackSectionTests
{
    [TestCase("[SUMMARY] Ваш итог [DETAILED] Ваш разбор [TEAM_SUMMARY] Менеджер уточнил сроки.")]
    [TestCase("{team_summary} Менеджер уточнил сроки. [SUMMARY] Ваш итог [DETAILED] Ваш разбор")]
    public void SplitTeamSummary_KeepsTheTwoAudiencesSeparate(string feedback)
    {
        var (learner, team) = OpenAiChatService.SplitTeamSummary(feedback);
        team.Should().Be("Менеджер уточнил сроки.");
        OpenAiChatService.ExtractSummaryAndContent(learner).Should().Be(("Ваш итог", "Ваш разбор"));
    }

    [TestCase("[SUMMARY] Итог [DETAILED] Разбор")]
    [TestCase("[DETAILED] Разбор [SUMMARY] Итог")]
    [TestCase("{summary} Итог {detailed} Разбор")]
    [TestCase("Итог [DETAILED] Разбор")]
    public void ExtractSummaryAndContent_ReturnsBothSectionsWithoutMarkers(string response)
    {
        OpenAiChatService.ExtractSummaryAndContent(response).Should().Be(("Итог", "Разбор"));
    }
}
