using System.Text;

namespace Sellevate.Ai.Features.Voice.Services.Implementation;

/// <summary>
/// Streams captions while preserving punctuation across deltas. The first caption may end at a
/// clause. Later captions wait for a sentence boundary. Speech synthesis uses the whole answer.
///
/// <para>
/// A space or the closing JSON quote confirms a boundary. A trailing dot can still turn into a
/// decimal, a domain or a pause, and a question mark may be followed by a closing quotation mark.
/// </para>
///
/// <para>
/// Stateful and single-threaded: one instance belongs to one turn.
/// </para>
/// </summary>
internal sealed class SentenceChunker
{
    private const int FirstChunkMinimumLength = 12;
    private const int SubsequentChunkMinimumLength = 20;

    private readonly StringBuilder _buffer = new();
    private bool _firstChunkEmitted;

    public void Append(string text) => _buffer.Append(text);

    /// <summary>Replaces the buffered text entirely (used for the plain-text fallback reply).</summary>
    public void Replace(string text)
    {
        _buffer.Clear();
        _buffer.Append(text);
    }

    /// <summary>Returns the buffered tail and clears the buffer.</summary>
    public string DrainRemaining()
    {
        var remaining = _buffer.ToString();
        _buffer.Clear();
        return remaining;
    }

    public bool TryExtractSentence(out string sentence, Func<string, bool>? canSplitBefore = null, bool replyCompleted = false)
    {
        var minimumLength = _firstChunkEmitted ? SubsequentChunkMinimumLength : FirstChunkMinimumLength;
        var text = _buffer.ToString();
        if (text.Length < minimumLength)
        {
            sentence = string.Empty;
            return false;
        }

        var splitIndex = -1;
        for (var index = minimumLength; index < text.Length; index++)
        {
            if (IsSentenceDelimiter(text[index]))
            {
                while (index + 1 < text.Length && IsClosingMark(text[index + 1]))
                {
                    index++;
                }

                if (index + 1 == text.Length ? replyCompleted : text[index + 1] == ' ')
                {
                    splitIndex = index;
                    break;
                }

                continue;
            }

            if (!_firstChunkEmitted && IsClauseDelimiter(text[index])
                && index + 1 < text.Length && text[index + 1] == ' '
                && (canSplitBefore == null || canSplitBefore(text[(index + 1)..])))
            {
                splitIndex = index;
                break;
            }
        }

        if (splitIndex < 0)
        {
            sentence = string.Empty;
            return false;
        }

        sentence = text[..(splitIndex + 1)];
        _buffer.Remove(0, splitIndex + 1);
        _firstChunkEmitted = true;
        return true;
    }

    private static bool IsSentenceDelimiter(char character) => character is '.' or '!' or '?' or '…';

    private static bool IsClosingMark(char character) =>
        IsSentenceDelimiter(character) || character is '»' or '”' or '“' or '"' or ')' or ']';

    private static bool IsClauseDelimiter(char character) => character is ',' or ';' or ':' or '—' or '–';
}
