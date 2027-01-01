using System.Text.RegularExpressions;
using Sellevate.Ai.Features.Dialog.Constants;
using Sellevate.Ai.Features.Dialog.Models;

namespace Sellevate.Ai.Features.Dialog.Coaching;

/// <summary>Flag explicit manager promises only. Do not copy the organization's private list into the feedback.</summary>
internal static partial class OrganizationClaimReview
{
    internal static List<CoachingPoint> Find(IReadOnlyList<DialogMessage> messages, IEnumerable<string> bannedClaims)
    {
        var prohibited = bannedClaims.Where(claim => !string.IsNullOrWhiteSpace(claim))
            .Select(claim => Word().Matches(claim).Select(Normalize).ToArray())
            .Where(words => words.Length > 0)
            .ToLookup(words => words[0]);
        if (prohibited.Count == 0)
        {
            return [];
        }

        var exercise = CoachingCatalog.Claims;
        var points = new List<CoachingPoint>();
        for (var index = 0; index < messages.Count; index++)
        {
            if (messages[index] is { Role: DialogMessageRoles.User } message && !string.IsNullOrWhiteSpace(message.Content)
                && FindAffirmation(message.Content, prohibited) is { } quote)
            {
                points.Add(new CoachingPoint(exercise.Code, exercise.Title, index, quote,
                    "Нарушение правил организации. Такое обещание запрещено. Объясните, от чего зависит результат.", false));
            }
        }

        return points;
    }

    private static string? FindAffirmation(string content, ILookup<string, string[]> prohibited)
    {
        foreach (var section in CoachingEvidence.Sections(content))
        {
            foreach (Match sentence in Sentence().Matches(section))
            {
                var text = sentence.Value.Trim();
                if (!text.EndsWith('?') && MatchClaim(text, prohibited) is { } quote)
                {
                    return quote;
                }
            }
        }

        return null;
    }

    private static string? MatchClaim(string text, ILookup<string, string[]> prohibited)
    {
        var tokens = Word().Matches(text);
        var words = tokens.Select(Normalize).ToArray();
        var clauseStart = 0;
        for (var index = 0; index < words.Length; index++)
        {
            if (words[index] is "но" or "а" or "однако" or "зато")
            {
                clauseStart = tokens[index].Index;
            }

            foreach (var claim in prohibited[words[index]])
            {
                if (index + claim.Length > words.Length || !words.AsSpan(index, claim.Length).SequenceEqual(claim))
                {
                    continue;
                }

                var start = tokens[index].Index;
                var last = tokens[index + claim.Length - 1];
                var end = last.Index + last.Length;
                if (!Negation().IsMatch(text.AsSpan(clauseStart, start - clauseStart)) && !Disavowal().IsMatch(text.AsSpan(end)))
                {
                    return CoachingEvidence.Excerpt(text[start..end]);
                }
            }
        }

        return null;
    }

    private static string Normalize(Match token) => token.Value.ToLowerInvariant().Replace('ё', 'е');

    [GeneratedRegex(@"[\p{L}\d]+|[%₽]")]
    private static partial Regex Word();

    [GeneratedRegex(@"[^.!?;…]+[.!?;…]?")]
    private static partial Regex Sentence();

    [GeneratedRegex(@"\b(?:не\s*$|не\s+(?:(?:могу|можем|буду|будем|вправе|стоит|следует|готовы?)\s+)?" +
        @"(?:обеща|гарантир|подтвер|утвержда|скажу|знаю|уверен|факт|говор|правда)|нельзя|запрещ|неверно|неправда|" +
        @"нет\s+гарант|без\s+гарант|вы\s+(?:сказали|говорили|упомянули|спросили)|" +
        @"у?слышал[аи]?\s+от\s+вас(?:\s+(?:фразу|слова))?[\s:]*(?:[«„“""'][^»“”""']*)?$)", RegexOptions.IgnoreCase)]
    private static partial Regex Negation();

    [GeneratedRegex(@"^[\s»“”""',—–-]*(?:(?:я|мы)\s+)?(?:(?:такого|этого)\s+)?(?:не\s+(?:(?:могу|можем)\s+)?(?:гарантир|обеща|утвержд)|" +
        @"(?:гарантировать|обещать)\s+(?:не|нельзя)|нельзя|неверно|неправда|запрещ[её]н[аоы]?\b)", RegexOptions.IgnoreCase)]
    private static partial Regex Disavowal();
}
