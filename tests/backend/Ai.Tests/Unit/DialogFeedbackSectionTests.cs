using FluentAssertions;
using NUnit.Framework;
using Sellevate.Ai.Features.Dialog.Services.Implementation;

namespace Sellevate.Ai.Tests.Unit;

[TestFixture]
public class DialogFeedbackSectionTests
{
    [TestCase("[SUMMARY] Итог [DETAILED] Разбор")]
    [TestCase("[DETAILED] Разбор [SUMMARY] Итог")]
    [TestCase("{summary} Итог {detailed} Разбор")]
    [TestCase("Итог [DETAILED] Разбор")]
    public void ExtractSummaryAndContent_ReturnsBothSectionsWithoutMarkers(string response)
    {
        OpenAiChatService.ExtractSummaryAndContent(response).Should().Be(("Итог", "Разбор"));
    }
}
