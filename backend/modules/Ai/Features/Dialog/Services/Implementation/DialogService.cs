using Microsoft.EntityFrameworkCore;
using Sellevate.Ai.Eventing;
using Sellevate.Ai.Features.Dialog.Buyer;
using Sellevate.Ai.Features.Dialog.Coaching;
using Sellevate.Ai.Features.Dialog.Constants;
using Sellevate.Ai.Features.Dialog.Helpers;
using Sellevate.Ai.Features.Dialog.Models;
using Sellevate.Ai.Features.Dialog.Overrides;
using Sellevate.Ai.Features.Dialog.Seeders;
using Sellevate.Ai.Features.Dialog.Services.Abstract;
using Sellevate.Ai.Features.Organizations;
using Sellevate.Ai.Infrastructure.Data;
using Sellevate.Ai.Infrastructure.Learning;
using Sellevate.BuildingBlocks.ContentTemplating;

namespace Sellevate.Ai.Features.Dialog.Services.Implementation;

/// <summary>
/// The dialog roleplay lifecycle: choose a mode, start a session, exchange turns, grade the result.
///
/// <para>
/// <b>Prompt assembly has a fixed order and the order is the contract</b> (Phase 40.19). The mode's own
/// <c>{{organization.*}}</c> placeholders are resolved first, so a base persona written once serves
/// every customer instead of being forked per customer. Then the human-authored data blocks — company,
/// scenario, assignment — are appended, each fenced as data rather than instructions. The banned-claims
/// compliance rule goes last, after every block that carries text a human wrote, because a rule that
/// something later can qualify is not a rule. The grader is given the same blocks as the character: a
/// persona that stays silent while the grader keeps rewarding the forbidden claim teaches it anyway.
/// </para>
///
/// <para>
/// At session start, AI asks Learning for the assignment persona using the current
/// user and mode key. The saved brief takes precedence over subsequent assignment
/// edits and cannot be supplied by the learner.
/// </para>
///
/// <para>
/// <b>A custom scenario is re-validated here even though the client already validated it.</b> That
/// earlier call exists to give fast feedback in the compose dialog and proves nothing about what
/// arrives; re-checking is what enforces the rule, and it is near-free because the text hashes to the
/// cache key the client's call just populated.
/// </para>
///
/// <para>
/// <b>A conversation with no learner turn is abandoned, not graded.</b> It yields no feedback and no
/// award, so an accidental open-and-close cannot enter the record as a failed call.
/// </para>
/// </summary>
internal sealed class DialogService : IDialogService
{
    private readonly AiDbContext _databaseContext;
    private readonly IDialogSessionRepository _sessionRepository;
    private readonly IOpenAiChatService _openAiChatService;
    private readonly IDialogScoringWeightsProvider _scoringWeightsProvider;
    private readonly DialogEvaluationDelivery _evaluationDelivery;
    private readonly IScenarioValidationService _scenarioValidationService;
    private readonly IOrganizationProfileProvider _organizationProfileProvider;
    private readonly IAssignmentPracticeContextClient _assignmentPracticeContextClient;
    private readonly ILogger<DialogService> _logger;

    public DialogService(
        AiDbContext databaseContext,
        IDialogSessionRepository sessionRepository,
        IOpenAiChatService openAiChatService,
        IDialogScoringWeightsProvider scoringWeightsProvider,
        DialogEvaluationDelivery evaluationDelivery,
        IScenarioValidationService scenarioValidationService,
        IOrganizationProfileProvider organizationProfileProvider,
        IAssignmentPracticeContextClient assignmentPracticeContextClient,
        ILogger<DialogService> logger)
    {
        _databaseContext = databaseContext;
        _sessionRepository = sessionRepository;
        _openAiChatService = openAiChatService;
        _scoringWeightsProvider = scoringWeightsProvider;
        _evaluationDelivery = evaluationDelivery;
        _scenarioValidationService = scenarioValidationService;
        _organizationProfileProvider = organizationProfileProvider;
        _assignmentPracticeContextClient = assignmentPracticeContextClient;
        _logger = logger;
    }

    public bool IsOpenAiConfigured => _openAiChatService.IsConfigured;

    /// <summary>
    /// T-5 (docs/AUDIT_TENANCY.md, tenancy audit): opens the same short read scope
    /// <see cref="GetActiveModesForBundleAsync"/> already does, for the same reason — a bundle can be
    /// an organization's own copy, and without <c>SET LOCAL app.organization_id</c> in force the
    /// content policy would only ever show the global rows.
    /// </summary>
    public async Task<List<DialogBundle>> GetActiveBundlesAsync(CancellationToken cancellationToken = default)
    {
        await using var tenantScope = await AiTenantTransactionScope.BeginReadAsync(_databaseContext, cancellationToken);

        return await _databaseContext.DialogBundles
            .Where(bundle => bundle.IsActive && !bundle.IsHidden)
            .OrderBy(bundle => bundle.SortOrder)
            .ToListAsync(cancellationToken);
    }

    /// <summary>T-5 — see <see cref="GetActiveBundlesAsync"/>.</summary>
    public async Task<DialogBundle?> GetBundleByIdAsync(
        Guid bundleId,
        CancellationToken cancellationToken = default)
    {
        await using var tenantScope = await AiTenantTransactionScope.BeginReadAsync(_databaseContext, cancellationToken);

        return await _databaseContext.DialogBundles
            .FirstOrDefaultAsync(bundle => bundle.Id == bundleId, cancellationToken);
    }

    /// <summary>
    /// Phase 40.18. Resolved and inside a transaction, both for the same reason: this is the only
    /// learner-facing list of prompts. Without resolution an organization that overrode one mode would
    /// see it twice in the same bundle; without the transaction <c>SET LOCAL</c> never runs and its own
    /// override would not be visible at all.
    /// </summary>
    public async Task<List<DialogMode>> GetActiveModesForBundleAsync(
        Guid bundleId,
        CancellationToken cancellationToken = default)
    {
        await using var tenantScope = await AiTenantTransactionScope.BeginReadAsync(_databaseContext, cancellationToken);

        return await _databaseContext.DialogModes
            .ResolveOverrides(_databaseContext)
            .Where(mode => mode.BundleId == bundleId && mode.IsActive)
            .OrderBy(mode => mode.SortOrder)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// T-5 — see <see cref="GetActiveBundlesAsync"/>. Also called from
    /// <see cref="StartSessionAsync"/>, <see cref="SendMessageAsync"/> and
    /// <see cref="CompleteSessionAsync"/>; the scope is re-entrant so it is a no-op there if an
    /// outer scope is already open, and owns its own short-lived one otherwise.
    /// </summary>
    public async Task<DialogMode?> GetModeByIdAsync(
        Guid modeId,
        CancellationToken cancellationToken = default)
    {
        await using var tenantScope = await AiTenantTransactionScope.BeginReadAsync(_databaseContext, cancellationToken);

        return await _databaseContext.DialogModes
            .Include(mode => mode.Bundle)
            .FirstOrDefaultAsync(mode => mode.Id == modeId, cancellationToken);
    }

    /// <summary>T-5 — see <see cref="GetActiveBundlesAsync"/>.</summary>
    public async Task<DialogMode?> GetCompanyCallModeAsync(CancellationToken cancellationToken = default)
    {
        await using var tenantScope = await AiTenantTransactionScope.BeginReadAsync(_databaseContext, cancellationToken);

        return await _databaseContext.DialogModes
            .Include(mode => mode.Bundle)
            .FirstOrDefaultAsync(
                mode => mode.Id == CompanyCallModeSeeder.CompanyCallModeId
                    && mode.Key == DialogModeKeys.CompanyCall,
                cancellationToken);
    }

    /// <summary>T-5 — see <see cref="GetActiveBundlesAsync"/>.</summary>
    public async Task<DialogMode?> GetCustomScenarioModeAsync(CancellationToken cancellationToken = default)
    {
        await using var tenantScope = await AiTenantTransactionScope.BeginReadAsync(_databaseContext, cancellationToken);

        return await _databaseContext.DialogModes
            .Include(mode => mode.Bundle)
            .FirstOrDefaultAsync(
                mode => mode.Id == CustomScenarioModeSeeder.CustomScenarioModeId
                    && mode.Key == DialogModeKeys.CustomScenario,
                cancellationToken);
    }

    public async Task<BuyerLibraryDto?> GetBuyerLibraryAsync(CancellationToken cancellationToken = default)
    {
        if (!IsOpenAiConfigured)
        {
            return null;
        }

        var mode = await GetCustomScenarioModeAsync(cancellationToken);
        return mode is { IsActive: true, Bundle.IsActive: true }
            ? new BuyerLibraryDto(mode.BundleId, mode.Id, mode.VoiceEnabled, BuyerCatalog.PublicCases, BuyerCatalog.PublicPersonas)
            : null;
    }

    public async Task<DialogSession> StartSessionAsync(
        Guid userId,
        Guid bundleId,
        Guid modeId,
        CompanyCallContext? companyCallContext,
        CustomScenarioContext? customScenarioContext,
        CancellationToken cancellationToken = default)
    {
        var mode = await GetModeByIdAsync(modeId, cancellationToken);
        if (mode is not { IsActive: true, Bundle.IsActive: true } || mode.BundleId != bundleId)
        {
            throw new InvalidOperationException("Выбранный режим тренировки недоступен.");
        }

        if (companyCallContext != null && mode.Key != DialogModeKeys.CompanyCall)
        {
            throw new InvalidOperationException(
                "Данные компании доступны только в режиме звонка по компании (company-call).");
        }

        if (customScenarioContext != null && mode.Key != DialogModeKeys.CustomScenario)
        {
            throw new InvalidOperationException(
                "Для выбранного сценария откройте режим самостоятельной практики (custom-scenario).");
        }

        if (mode.Key == DialogModeKeys.CustomScenario && customScenarioContext == null)
        {
            throw new InvalidOperationException(DialogMessages.ScenarioDescriptionRequired);
        }

        BuyerProfile.ParseLevel(customScenarioContext?.Difficulty);
        if (customScenarioContext is { PersonaId: not null, ScenarioId: null })
        {
            throw new InvalidOperationException("Для выбора психотипа укажите сценарий из библиотеки.");
        }

        BuyerScenario? scenario = null;
        string? scenarioVoice = null;
        if (customScenarioContext?.ScenarioId is { } scenarioId)
        {
            if (mode.Id != CustomScenarioModeSeeder.CustomScenarioModeId
                || !string.IsNullOrWhiteSpace(customScenarioContext.Scenario))
            {
                throw new InvalidOperationException("Выберите либо сценарий из библиотеки, либо собственное описание.");
            }

            scenario = BuyerCatalog.Find(scenarioId);
            scenarioVoice = scenario.Voice;
            customScenarioContext.Scenario = $"{scenario.Brief}\nЦель менеджера — {scenario.Goal}";
        }
        else if (customScenarioContext != null)
        {
            if (string.IsNullOrWhiteSpace(customScenarioContext.Scenario))
            {
                throw new InvalidOperationException(DialogMessages.ScenarioDescriptionRequired);
            }

            var verdict = await _scenarioValidationService.ValidateAsync(
                userId, customScenarioContext.Scenario, cancellationToken);

            if (!verdict.IsValid)
            {
                throw new ScenarioRejectedException(
                    verdict.RejectionReason ?? DialogMessages.ScenarioNotAboutSales);
            }

            scenarioVoice = verdict.PartnerVoice;
            customScenarioContext.Scenario = customScenarioContext.Scenario.Trim();
        }

        var assignmentPracticeContext =
            await _assignmentPracticeContextClient.GetPracticeContextAsync(userId, mode.Key, cancellationToken);

        var session = new DialogSession
        {
            UserId = userId,
            BundleId = bundleId,
            ModeId = modeId,
            Status = DialogSessionStatus.Active,
            Messages = [],
            CompanyCallContext = companyCallContext,
            CustomScenarioContext = customScenarioContext,
            AssignmentPracticeContext = assignmentPracticeContext,
            BuyerProfile = BuyerProfile.Create(mode, companyCallContext, customScenarioContext, assignmentPracticeContext, scenario)
        };

        if (mode.VoiceEnabled)
        {
            session.PartnerVoice = await ResolvePartnerVoiceAsync(mode, session, scenarioVoice, cancellationToken);
        }

        await _sessionRepository.InsertAsync(session, cancellationToken);
        _logger.LogInformation("Started dialog session {SessionId} for user {UserId}", session.Id, userId);

        return session;
    }

    private async Task<string?> ResolvePartnerVoiceAsync(
        DialogMode mode, DialogSession session, string? scenarioVoice, CancellationToken cancellationToken)
    {
        var fallback = string.IsNullOrWhiteSpace(mode.VoiceId) ? "female" : mode.VoiceId;
        string brief;
        if (!string.IsNullOrWhiteSpace(session.AssignmentPracticeContext?.PersonaName))
        {
            brief = AssignmentPracticePromptBuilder.BuildChatSystemPrompt(string.Empty, session.AssignmentPracticeContext);
        }
        else if (session.CustomScenarioContext != null)
        {
            return scenarioVoice ?? fallback;
        }
        else if (session.CompanyCallContext != null)
        {
            brief = CompanyContextPromptBuilder.BuildChatSystemPrompt(string.Empty, session.CompanyCallContext);
        }
        else if (!string.IsNullOrWhiteSpace(mode.VoiceId)
            && (mode.ParentModeId == null || PartnerVoice.Parse(mode.VoiceId) == null))
        {
            return mode.VoiceId;
        }
        else
        {
            brief = mode.ChatSystemPrompt;
        }

        try
        {
            var answer = await _openAiChatService.GenerateTextAsync(
                PartnerVoice.ClassificationInstruction + " Верни одно слово: male, female или unknown.",
                brief, cancellationToken, maxTokens: 16);
            return PartnerVoice.Parse(answer) ?? fallback;
        }
        catch (Exception exception) when (exception is OpenAiException or HttpRequestException
            || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Could not determine the role voice for mode {ModeId}", mode.Id);
            return fallback;
        }
    }

    public async Task<DialogSession?> GetSessionForUserAsync(
        string sessionId,
        Guid userId,
        CancellationToken cancellationToken = default)
        => await _sessionRepository.FindForUserAsync(sessionId, userId, cancellationToken);

    public async Task<List<DialogSessionSummaryDto>> GetUserSessionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var sessions = await _sessionRepository.ListForUserAsync(userId, cancellationToken);
        if (sessions.Count == 0)
        {
            return [];
        }

        await using var tenantScope = await AiTenantTransactionScope.BeginReadAsync(_databaseContext, cancellationToken);
        var bundleIds = sessions.Select(session => session.BundleId).Distinct().ToList();
        var modeIds = sessions.Select(session => session.ModeId).Distinct().ToList();

        var bundles = await _databaseContext.DialogBundles
            .Where(bundle => bundleIds.Contains(bundle.Id))
            .ToDictionaryAsync(bundle => bundle.Id, bundle => bundle.Title, cancellationToken);

        var modes = await _databaseContext.DialogModes
            .Where(mode => modeIds.Contains(mode.Id))
            .ToDictionaryAsync(mode => mode.Id, mode => mode.Title, cancellationToken);

        return sessions.Select(session =>
            DialogSessionSummaryDto.FromEntry(
                session,
                bundles.GetValueOrDefault(session.BundleId, ""),
                modes.GetValueOrDefault(session.ModeId, "")
            )
        ).ToList();
    }

    public async Task<DialogMessage> SendMessageAsync(
        string sessionId,
        Guid userId,
        string userMessageContent,
        CancellationToken cancellationToken = default)
    {
        var session = await GetSessionForUserAsync(sessionId, userId, cancellationToken);
        if (session == null)
        {
            throw new InvalidOperationException(DialogMessages.SessionNotFound);
        }

        if (session.Status != DialogSessionStatus.Active || session.Messages.LastOrDefault()?.IsStopSignal == true)
        {
            throw new InvalidOperationException("Этот разговор завершён. Начните новый.");
        }

        var mode = await GetModeByIdAsync(session.ModeId, cancellationToken);
        if (mode == null)
        {
            throw new InvalidOperationException("Режим тренировки недоступен.");
        }

        var userMessage = new DialogMessage
        {
            Role = DialogMessageRoles.User,
            Content = userMessageContent,
            Timestamp = DateTime.UtcNow,
            IsStopSignal = false
        };

        var organizationProfile = await _organizationProfileProvider.GetCurrentAsync(cancellationToken);
        var turn = BuyerPrompt.Prepare(mode, session, userMessage, organizationProfile, _logger);
        var expectedCount = session.Messages.Count;
        List<DialogMessage> history = [.. session.Messages, userMessage];
        var chatResult = turn.DirectReply
            ?? await _openAiChatService.SendChatMessageAsync(turn.Prompt, history, cancellationToken);

        if (session.BuyerProfile != null && turn.DirectReply == null)
        {
            (chatResult.Content, chatResult.IsStopSignal) = BuyerReplyGuard.Validate(history,
                chatResult.Content, chatResult.IsStopSignal, turn.DisclosedLimit, checkEcho: true);
        }

        var aiMessage = new DialogMessage
        {
            Role = DialogMessageRoles.Assistant,
            Content = session.BuyerProfile == null
                ? chatResult.Content
                : BuyerSpeech.Agree(chatResult.Content, session.PartnerVoice ?? mode.VoiceId),
            Timestamp = DateTime.UtcNow,
            IsStopSignal = chatResult.IsStopSignal
        };

        await _sessionRepository.AppendMessagesAsync(
            sessionId, userId, [userMessage, aiMessage], expectedCount, cancellationToken);
        session.Messages.AddRange([userMessage, aiMessage]);

        _logger.LogInformation("Added message to session {SessionId}, total messages: {Count}", sessionId, session.Messages.Count);

        return aiMessage;
    }

    public async Task<DialogFeedbackResult?> CompleteSessionAsync(
        string sessionId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var session = await _sessionRepository.FindForCompletionAsync(sessionId, userId, cancellationToken);
        if (session == null)
        {
            throw new InvalidOperationException(DialogMessages.SessionNotFound);
        }

        if (session.Status == DialogSessionStatus.Completed && session.Feedback != null)
        {
            return await ApplyEvaluationAsync(session, cancellationToken);
        }

        if (session.Status != DialogSessionStatus.Active)
        {
            return null;
        }

        var managerTurns = session.Messages.Count(message => message.Role == DialogMessageRoles.User && !string.IsNullOrWhiteSpace(message.Content));
        if (managerTurns == 0)
        {
            await _sessionRepository.AbandonAsync(sessionId, userId, session.Messages.Count, cancellationToken);

            _logger.LogInformation("Abandoned empty session {SessionId} for user {UserId} — no user messages to evaluate", sessionId, userId);
            return null;
        }

        var mode = await GetModeByIdAsync(session.ModeId, cancellationToken);
        if (mode == null)
        {
            throw new InvalidOperationException("Режим тренировки недоступен.");
        }

        var scoringWeights = _scoringWeightsProvider.Current;
        var xpWeights = new DialogXpWeights(
            scoringWeights.Confidence,
            scoringWeights.Structure,
            scoringWeights.Objection,
            scoringWeights.Goal);

        var organizationProfile = await _organizationProfileProvider.GetCurrentAsync(cancellationToken);
        var modeFeedbackPrompt = BuyerPrompt.Render(mode.FeedbackSystemPrompt, organizationProfile, _logger);

        if (CustomScenarioModeSeeder.IsDefaultFeedbackPrompt(modeFeedbackPrompt)
            || CompanyCallModeSeeder.IsDefaultFeedbackPrompt(modeFeedbackPrompt))
        {
            modeFeedbackPrompt = "Ты тренер по продажам. Сопоставь слова менеджера с целью и обстоятельствами конкретного разговора. " +
                "Считай сильной стороной только действие, которое видно в стенограмме.";
        }

        var feedbackSystemPrompt = CompanyContextPromptBuilder.BuildFeedbackSystemPrompt(modeFeedbackPrompt, session.CompanyCallContext);
        feedbackSystemPrompt = CustomScenarioPromptBuilder.BuildFeedbackSystemPrompt(feedbackSystemPrompt, session.CustomScenarioContext);
        feedbackSystemPrompt = AssignmentPracticePromptBuilder.BuildFeedbackSystemPrompt(feedbackSystemPrompt, session.AssignmentPracticeContext);
        feedbackSystemPrompt += OrganizationProfilePromptBuilder.BuildContextBlock(organizationProfile);
        feedbackSystemPrompt += OrganizationProfilePromptBuilder.BuildEvaluationBannedClaimsBlock(organizationProfile);
        var feedbackResult = await _openAiChatService.GenerateFeedbackAsync(feedbackSystemPrompt, session.Messages, xpWeights, cancellationToken);

        DialogCoaching.ApplyOrganizationRules(feedbackResult, session.Messages, organizationProfile?.BannedClaims);
        var earnedXp = (int)Math.Round(feedbackResult.XpReward * scoringWeights.Multiplier);
        var maximumAward = feedbackResult.MaximumAwardedXp ?? (managerTurns <= 2 ? 20 : int.MaxValue);
        earnedXp = Math.Clamp(earnedXp, 0, maximumAward);

        var recentSkills = await _sessionRepository.RecentSkillsAsync(userId, cancellationToken);
        var feedback = new DialogFeedback
        {
            Summary = feedbackResult.Summary,
            TeamSummary = feedbackResult.TeamSummary,
            Content = feedbackResult.Content,
            Score = feedbackResult.Score,
            ScoreConfirmed = feedbackResult.ScoreConfirmed,
            ScoreNote = feedbackResult.ScoreNote,
            Evidence = feedbackResult.Evidence,
            TrainingPlan = DialogCoaching.BuildTrainingPlan(feedbackResult, recentSkills, session.BuyerProfile),
            PendingEvaluation = feedbackResult.ScoreConfirmed == false
                ? null
                : new PendingDialogEvaluation(mode.Key, feedbackResult.XpReward),
            GeneratedAt = DateTime.UtcNow
        };

        if (!await _sessionRepository.TryCompleteAsync(sessionId, userId, feedback, earnedXp, session.Messages.Count, cancellationToken))
        {
            var stored = await _sessionRepository.FindForCompletionAsync(sessionId, userId, cancellationToken);
            if (stored is { Status: DialogSessionStatus.Completed, Feedback: not null })
            {
                return await ApplyEvaluationAsync(stored, cancellationToken);
            }

            throw new InvalidOperationException("В разговоре появились новые реплики. Повторите разбор.");
        }

        session.Status = DialogSessionStatus.Completed;
        session.Feedback = feedback;
        session.XpEarned = earnedXp;
        _logger.LogInformation("Completed session {SessionId} for user {UserId}, XP earned: {ExperiencePoints}", sessionId, userId, earnedXp);
        return await ApplyEvaluationAsync(session, cancellationToken);
    }

    private async Task<DialogFeedbackResult> ApplyEvaluationAsync(DialogSession session, CancellationToken cancellationToken)
    {
        var feedback = session.Feedback!;
        if (feedback.PendingEvaluation is not null && feedback.ScoreConfirmed != false)
        {
            if (!await _evaluationDelivery.TryApplyAsync(session.Id, session.UserId, cancellationToken))
            {
                var current = await _sessionRepository.FindForCompletionAsync(session.Id, session.UserId, cancellationToken);
                if (current?.Feedback?.PendingEvaluation is not null)
                {
                    throw new DialogEvaluationPendingException();
                }
            }

            feedback.PendingEvaluation = null;
        }

        return new DialogFeedbackResult { Feedback = feedback, XpEarned = session.XpEarned };
    }

    public async Task<bool> DeleteSessionAsync(
        string sessionId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var deleted = await _sessionRepository.DeleteForUserAsync(sessionId, userId, cancellationToken);
        if (!deleted)
        {
            var session = await _sessionRepository.FindForCompletionAsync(sessionId, userId, cancellationToken);
            if (session is { Status: DialogSessionStatus.Completed, Feedback.PendingEvaluation: not null })
            {
                await ApplyEvaluationAsync(session, cancellationToken);
                deleted = await _sessionRepository.DeleteForUserAsync(sessionId, userId, cancellationToken);
            }
        }

        if (deleted)
        {
            _logger.LogInformation("Deleted session {SessionId} for user {UserId}", sessionId, userId);
        }

        return deleted;
    }
}
