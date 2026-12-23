using System.Text.RegularExpressions;

namespace Sellevate.Ai.Features.Dialog.Buyer;

/// <summary>
/// A small Russian agreement repair for unambiguous first-person phrases. The chosen character
/// voice comes from the session, never from the learner. Avoid rewriting quoted speech or a
/// third-party subject. Both subtitles and speech synthesis use the resulting string.
/// </summary>
internal static partial class BuyerSpeech
{
    internal static string Agree(string text, string? voice)
    {
        if (voice is not ("female" or "male") || text.Length < 4)
        {
            return text;
        }

        return FirstPerson().Replace(text, match =>
        {
            if (!match.Groups["word"].Success)
            {
                return match.Value;
            }

            var word = match.Groups["word"].Value;
            var female = voice == "female";
            var agreed = word.ToLowerInvariant() switch
            {
                "уверен" or "уверена" => female ? "уверена" : "уверен",
                "готов" or "готова" => female ? "готова" : "готов",
                "согласен" or "согласна" => female ? "согласна" : "согласен",
                "заинтересован" or "заинтересована" => female ? "заинтересована" : "заинтересован",
                "понял" or "поняла" => female ? "поняла" : "понял",
                "решил" or "решила" => female ? "решила" : "решил",
                _ => word
            };
            if (char.IsUpper(word[0]))
            {
                agreed = char.ToUpperInvariant(agreed[0]) + agreed[1..];
            }

            return match.Groups["prefix"].Value + agreed;
        });
    }

    [GeneratedRegex("""«[^»]*(?:»|$)|„[^“]*(?:“|$)|“[^”]*(?:”|$)|"[^"]*(?:"|$)|(?<prefix>(?:\bя\s+(?:(?:пока|ещё|еще)\s+)?(?:не\s+)?|(?:^|[.!?…]\s+)(?:пока\s+)?не\s+|(?:^|[.!?…]\s+)(?:да|нет|удобно|можно),\s+но\s+не\s+))(?<word>уверена?|готова?|согласен|согласна|заинтересована?|поняла?|решила?)\b""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FirstPerson();
}
