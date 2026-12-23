using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sellevate.Ai.Features.Dialog.Buyer;
using Sellevate.Ai.Features.Dialog.Constants;
using Sellevate.Ai.Features.Dialog.Models;
using Sellevate.Ai.Features.Dialog.Services.Abstract;
using Sellevate.Ai.Features.Dialog.Services.Implementation;
using Sellevate.Ai.Features.Organizations;
using Sellevate.Ai.Features.Voice.Services.Abstract;
using Sellevate.Ai.Infrastructure.Data;

namespace Sellevate.Ai.Features.Voice.Services.Implementation;

/// <summary>
/// Turns one learner utterance into an interleaved stream of reply text and synthesized audio.
///
/// <para>
/// Text is streamed as it arrives. The complete reply is synthesized once to preserve sentence rhythm.
/// </para>
///
/// <para>
/// <b>A failed synthesis degrades to text.</b> Only cancellation propagates; anything else is logged
/// and the turn continues silently, because a learner reading the reply is a degraded call and a torn
/// stream is a broken one.
/// </para>
///
/// <para>
/// Both messages are persisted, so a voice turn is replayable and gradable exactly like a typed one —
/// including <c>IsStopSignal</c>, which is how the character hanging up survives a page reload.
/// </para>
///
/// <para>
/// Phase 40.23. A voice turn is graded by the same completion path as a typed one and counts towards
/// the same assignment threshold, so it has to meet the same character: the assignment persona is
/// spliced in here too. The context was resolved and frozen when the session started; this path only
/// reads it.
/// </para>
/// </summary>
internal sealed class VoiceDialogService : IVoiceDialogService
{
    private readonly AiDbContext _dbContext;
    private readonly IDialogSessionRepository _sessionRepository;
    private readonly IOpenAiChatService _openAiService;
    private readonly ITtsRouter _ttsRouter;
    private readonly IOrganizationProfileProvider _organization;
    private readonly ILogger<VoiceDialogService> _logger;

    public VoiceDialogService(
        AiDbContext dbContext,
        IDialogSessionRepository sessionRepository,
        IOpenAiChatService openAiService,
        ITtsRouter ttsRouter,
        IOrganizationProfileProvider organization,
        ILogger<VoiceDialogService> logger)
    {
        _dbContext = dbContext;
        _sessionRepository = sessionRepository;
        _openAiService = openAiService;
        _ttsRouter = ttsRouter;
        _organization = organization;
        _logger = logger;
    }

    public async IAsyncEnumerable<VoiceStreamChunk> StreamVoiceMessageAsync(
        string sessionId,
        Guid userId,
        string transcript,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var session = await _sessionRepository.FindForUserAsync(sessionId, userId, cancellationToken);

        if (session == null)
        {
            throw new InvalidOperationException(DialogMessages.SessionNotFound);
        }

        if (session.Status != DialogSessionStatus.Active || session.Messages.LastOrDefault()?.IsStopSignal == true)
        {
            throw new InvalidOperationException("Этот разговор завершён. Начните новый.");
        }

        DialogMode? mode;
        await using (await AiTenantTransactionScope.BeginReadAsync(_dbContext, cancellationToken))
        {
            mode = await _dbContext.DialogModes
                .FirstOrDefaultAsync(dialogMode => dialogMode.Id == session.ModeId, cancellationToken);
        }

        if (mode == null)
        {
            throw new InvalidOperationException("Режим тренировки недоступен.");
        }

        if (!mode.VoiceEnabled)
        {
            throw new InvalidOperationException("Звонки для этого режима недоступны.");
        }

        var userMessage = new DialogMessage
        {
            Role = DialogMessageRoles.User,
            Content = transcript,
            Timestamp = DateTime.UtcNow,
            IsStopSignal = false
        };
        var voiceId = session.PartnerVoice ?? mode.VoiceId;
        var organization = await _organization.GetCurrentAsync(cancellationToken);
        var turn = BuyerPrompt.Prepare(mode, session, userMessage, organization, _logger);
        await _sessionRepository.AppendMessagesAsync(sessionId, userId, [userMessage], session.Messages.Count, cancellationToken);
        session.Messages.Add(userMessage);

        var replyParser = new StreamingChatReplyParser();
        var sentenceChunker = new SentenceChunker();
        var firstSentence = true;
        var validate = session.BuyerProfile != null && turn.DirectReply == null;
        var holdReply = turn.DisclosedLimit != null;
        var controlSeen = false;
        var agreementVoice = session.BuyerProfile == null ? null : voiceId;
        var spoken = new System.Text.StringBuilder();
        var changed = false;

        await foreach (var delta in StreamReplyAsync(turn, session.Messages, cancellationToken))
        {
            var replyText = replyParser.Push(delta);
            if (replyText.Length == 0 || holdReply || controlSeen)
            {
                continue;
            }

            sentenceChunker.Append(replyText);

            while (sentenceChunker.TryExtractSentence(out var sentence, validate ? BuyerReplyGuard.CanFollowClause : null))
            {
                var cleanedSentence = sentence.Trim();
                if (string.IsNullOrWhiteSpace(cleanedSentence))
                {
                    continue;
                }

                if (validate)
                {
                    var prefix = BuyerReplyGuard.BeforeControlField(cleanedSentence);
                    if (prefix != cleanedSentence)
                    {
                        controlSeen = true;
                        sentenceChunker.Replace(prefix);
                        break;
                    }

                    if (firstSentence && BuyerReplyGuard.MayEcho(session.Messages, cleanedSentence))
                    {
                        holdReply = true;
                        break;
                    }
                }

                firstSentence = false;
                var fragment = BuyerSpeech.Agree(cleanedSentence, agreementVoice);
                changed |= fragment != cleanedSentence;
                spoken.Append(fragment).Append(' ');
                yield return new VoiceStreamChunk(fragment, Array.Empty<byte>(), IsStopSignal: false, IsFinal: false);
            }
        }

        var parseResult = replyParser.Complete();
        if (parseResult.UsedFallback)
        {
            _logger.LogWarning(
                "Chat model ignored the JSON reply contract for session {SessionId}; recovered plain-text reply ({Length} chars)",
                sessionId, parseResult.Reply.Length);
        }

        if (validate)
        {
            var (content, ended) = BuyerReplyGuard.Validate(session.Messages, parseResult.Reply,
                parseResult.EndCall, turn.DisclosedLimit, checkEcho: firstSentence);
            parseResult = parseResult with { Reply = content, EndCall = ended, EndCallReason = ended ? parseResult.EndCallReason : null };
        }

        if (firstSentence)
        {
            sentenceChunker.Replace(parseResult.Reply);
        }

        var cleanedTail = sentenceChunker.DrainRemaining().Trim();
        if (validate && !firstSentence)
        {
            cleanedTail = BuyerReplyGuard.BeforeControlField(cleanedTail);
        }

        if (!string.IsNullOrWhiteSpace(cleanedTail))
        {
            var tail = BuyerSpeech.Agree(cleanedTail, agreementVoice);
            changed |= tail != cleanedTail;
            spoken.Append(tail);
            yield return new VoiceStreamChunk(tail, Array.Empty<byte>(), IsStopSignal: parseResult.EndCall, IsFinal: false);
        }

        if (changed && spoken.Length > 0)
        {
            parseResult = parseResult with { Reply = spoken.ToString().Trim() };
        }

        if (!string.IsNullOrWhiteSpace(parseResult.Reply))
        {
            var audio = await TrySynthesizeAsync(parseResult.Reply.Trim(), voiceId, sessionId, cancellationToken);
            if (audio is { Length: > 0 })
            {
                yield return new VoiceStreamChunk(string.Empty, audio, IsStopSignal: false, IsFinal: false);
            }
        }

        var assistantMessage = new DialogMessage
        {
            Role = DialogMessageRoles.Assistant,
            Content = parseResult.Reply,
            Timestamp = DateTime.UtcNow,
            IsStopSignal = parseResult.EndCall
        };
        await _sessionRepository.AppendMessagesAsync(sessionId, userId, [assistantMessage], session.Messages.Count, cancellationToken);
        session.Messages.Add(assistantMessage);

        _logger.LogInformation(
            "Streamed voice message for session {SessionId}: user {UserLen} chars, AI {AiLen} chars, endCall={EndCall}, endCallReason={EndCallReason}",
            sessionId, transcript.Length, parseResult.Reply.Length, parseResult.EndCall, parseResult.EndCallReason ?? "unspecified");

        yield return new VoiceStreamChunk(string.Empty, Array.Empty<byte>(), IsStopSignal: parseResult.EndCall, IsFinal: true);
    }

    private async IAsyncEnumerable<string> StreamReplyAsync(
        PreparedReply turn,
        List<DialogMessage> history,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (turn.DirectReply is { } direct)
        {
            yield return JsonSerializer.Serialize(new { reply = direct.Content, endCall = direct.IsStopSignal, endCallReason = (string?)null });
            yield break;
        }

        await foreach (var delta in _openAiService.StreamChatMessageAsync(turn.Prompt, history, cancellationToken))
        {
            yield return delta;
        }
    }

    /// <summary>
    /// Synthesis that never breaks the turn. Cancellation propagates; any other failure yields
    /// <see langword="null"/> so the reply is delivered as text only.
    /// </summary>
    private async Task<byte[]?> TrySynthesizeAsync(string text, string? voiceId, string sessionId, CancellationToken cancellationToken)
    {
        try
        {
            return await SynthesizeAsync(text, voiceId, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "TTS synthesis failed for session {SessionId} ({TextLength} chars); reply delivered as text only", sessionId, text.Length);
            return null;
        }
    }

    private async Task<byte[]> SynthesizeAsync(string text, string? voiceId, CancellationToken cancellationToken)
    {
        var audioStream = await _ttsRouter.SynthesizeSpeechAsync(text, voiceId, cancellationToken);
        await using (audioStream)
        {
            using var buffer = new MemoryStream();
            await audioStream.CopyToAsync(buffer, cancellationToken);
            return buffer.ToArray();
        }
    }
}
