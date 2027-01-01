using System.Text.RegularExpressions;
using Sellevate.Ai.Features.Dialog.Constants;

namespace Sellevate.Ai.Features.Dialog.Coaching;

/// <summary>Read the older sections solely to recover scores and select matching evidence. Never publish model HTML.</summary>
internal static class LegacyFeedback
{
    private const string TeamSummaryTag = "[TEAM_SUMMARY]";

    internal static (string LearnerFeedback, string? TeamSummary) SplitTeamSummary(string response)
    {
        const StringComparison comparison = StringComparison.OrdinalIgnoreCase;
        response = response.Replace("{TEAM_SUMMARY}", TeamSummaryTag, comparison);
        var start = response.IndexOf(TeamSummaryTag, comparison);
        if (start < 0)
        {
            return (response, null);
        }

        var textStart = start + TeamSummaryTag.Length;
        var nextSection = Regex.Match(response[textStart..], @"[\[{](?:DETAILED|SUMMARY)[\]}]", RegexOptions.IgnoreCase);
        var end = nextSection.Success ? textStart + nextSection.Index : response.Length;
        return ((response[..start] + "\n" + response[end..]).Trim(), response[textStart..end].Trim());
    }

    /// <summary>
    /// Splits the short summary from the detailed breakdown. A model that omitted the delimiter is not
    /// an error: the leading sentences become the summary and the whole answer the detail, so the
    /// learner still gets both panes filled rather than one blank one.
    /// </summary>
    internal static (string Summary, string Content) ExtractSummaryAndContent(string response)
    {
        const StringComparison comparison = StringComparison.OrdinalIgnoreCase;
        const string summaryTag = DialogFeedbackMarkup.SummarySectionDelimiter;
        const string detailTag = DialogFeedbackMarkup.DetailedSectionDelimiter;
        response = response.Replace("{SUMMARY}", summaryTag, comparison).Replace("{DETAILED}", detailTag, comparison);

        var summaryIndex = response.IndexOf(summaryTag, comparison);
        var detailIndex = response.IndexOf(detailTag, comparison);
        if (detailIndex >= 0 && summaryIndex > detailIndex)
        {
            return (response[(summaryIndex + summaryTag.Length)..].Trim(), response[(detailIndex + detailTag.Length)..summaryIndex].Trim());
        }

        var summaryStart = summaryIndex < 0 ? 0 : summaryIndex + summaryTag.Length;
        var summary = response[summaryStart..(detailIndex < 0 ? response.Length : detailIndex)].Trim();
        var content = detailIndex < 0 ? summary : response[(detailIndex + detailTag.Length)..].Trim();
        if (summaryIndex < 0 && (detailIndex < 0 || summary.Length == 0))
        {
            summary = ExtractFirstSentences(content, DialogFeedbackMarkup.SummaryFallbackSentenceCount);
        }

        return (summary, content);
    }

    private static string ExtractFirstSentences(string text, int count)
    {
        var plainText = Regex.Replace(text, @"<[^>]+>", " ");
        plainText = Regex.Replace(plainText, @"\s+", " ").Trim();

        var sentences = Regex.Split(plainText, @"(?<=[.!?])\s+");
        var result = string.Join(" ", sentences.Take(count));

        return string.IsNullOrWhiteSpace(result) ? text : result;
    }
}
