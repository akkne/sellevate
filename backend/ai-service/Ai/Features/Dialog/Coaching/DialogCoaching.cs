using System.Net;
using System.Text;
using Sellevate.Ai.Features.Dialog.Buyer;
using Sellevate.Ai.Features.Dialog.Constants;
using Sellevate.Ai.Features.Dialog.Models;

namespace Sellevate.Ai.Features.Dialog.Coaching;

internal static class DialogCoaching
{
    private const string Unconfirmed = "Оценку подтвердить не удалось. Баллы за попытку не начислены.";

    internal static FeedbackResult Evaluate(IReadOnlyList<DialogMessage> messages, string providerResponse, DialogXpWeights weights)
    {
        var turns = CoachingEvidence.Read(messages);
        if (turns.Count == 0)
        {
            return new FeedbackResult { Summary = "", Content = "", TeamSummary = "", ScoreConfirmed = false };
        }

        var grade = CoachingGrade.Read(providerResponse, turns, weights);
        var shortCall = turns.Count <= 2;
        var last = turns[^1];
        var failed = messages[^1] is { Role: DialogMessageRoles.Assistant, IsStopSignal: true } &&
            (last.Actions & (ManagerAction.Pressure | ManagerAction.Insult)) != 0;

        var points = SelectEvidence(turns, grade, failed ? last : null);
        var scoreLimit = failed ? 2 : shortCall ? 4 : DialogScoreScale.Maximum;
        var xpLimit = failed ? 10 : shortCall ? 20 : weights.Total;
        var note = grade is null
            ? Unconfirmed
            : failed ? "После резкой реплики собеседник завершил разговор."
            : turns.Count == 1 ? "В разговоре одна ваша реплика. Максимум за такую попытку — 4 из 10."
            : turns.Count == 2 ? "В разговоре две ваши реплики. Максимум за такую попытку — 4 из 10."
            : "";

        var result = new FeedbackResult
        {
            Score = Math.Clamp(grade?.Score ?? 0, DialogScoreScale.Minimum, scoreLimit),
            ScoreConfirmed = grade is not null,
            MaximumAwardedXp = failed || shortCall ? xpLimit : null,
            XpReward = Math.Clamp(grade?.Xp ?? 0, 0, Math.Min(weights.Total, xpLimit))
        };
        Describe(result, points, note);
        return result;
    }

    /// <summary>A prohibited promise overrides the model's selection. Repeating the check does not accumulate deductions.</summary>
    internal static void ApplyOrganizationRules(FeedbackResult result, IReadOnlyList<DialogMessage> messages, IEnumerable<string>? bannedClaims)
    {
        if (bannedClaims is null)
        {
            return;
        }

        var violations = OrganizationClaimReview.Find(messages, bannedClaims);
        if (violations.Count == 0)
        {
            return;
        }

        var affected = violations.Select(point => point.MessageIndex).ToHashSet();
        var remaining = result.Evidence.Where(point => !affected.Contains(point.MessageIndex)).Take(2);
        result.Score = Math.Min(4, result.Score);
        result.MaximumAwardedXp = Math.Min(20, result.MaximumAwardedXp ?? 20);
        result.XpReward = messages.Count(message => message.Role == DialogMessageRoles.User && !string.IsNullOrWhiteSpace(message.Content))
            == affected.Count ? 0 : Math.Min(20, result.XpReward);
        Describe(result, [violations[0], .. remaining], result.ScoreConfirmed == false ? Unconfirmed : "");
    }

    private static void Describe(FeedbackResult result, CoachingPoint[] points, string note)
    {
        var focus = points[0];
        result.Evidence = points;
        result.ScoreNote = note.Length > 0 ? note : null;
        result.Summary = $"<p>{Quote(focus)} {focus.Finding}</p>" + (note.Length > 0 ? $"<p>{note}</p>" : "");
        var topic = focus.Skill == CoachingCatalog.Claims.Code
            ? "Нарушение правил организации. Обсудите допустимые обещания."
            : $"Тема для разбора — {focus.Title.ToLowerInvariant()}.";
        result.TeamSummary = $"Реплика менеджера №{focus.MessageIndex + 1} {Quote(focus)}. {topic}";
        result.Content = RenderDetails(points, note);
        result.TrainingPlan = BuildTrainingPlan(result, []);
    }

    /// <summary>History contains only one focus code per recent session, newest first. Prior quotes never cross sessions.</summary>
    internal static TrainingPlanStep[] BuildTrainingPlan(FeedbackResult current, IReadOnlyList<string> recentSkills,
        BuyerProfile? profile = null)
    {
        var priority = current.Evidence
            .OrderByDescending(point => point.Skill == CoachingCatalog.Claims.Code)
            .ThenBy(point => point.IsStrength)
            .ThenByDescending(point => point.Skill == CoachingCatalog.Choice.Code)
            .ThenByDescending(point => recentSkills.Count(skill => skill == point.Skill))
            .Select(point => CoachingCatalog.Find(point.Skill))
            .FirstOrDefault(task => task != null);
        return priority?.Plan(recentSkills.Count(skill => skill == priority.Code), profile) ?? [];
    }

    private static CoachingPoint[] SelectEvidence(IReadOnlyList<CoachingEvidence.Turn> turns, CoachingGrade? grade,
        CoachingEvidence.Turn? failedTurn)
    {
        var hasSpecific = turns.Any(turn => turn.Point.Skill != CoachingCatalog.Discovery.Code);
        var ordered = turns
            .Where(turn => turn.Priority || !hasSpecific || turn.Point.Skill != CoachingCatalog.Discovery.Code)
            .OrderByDescending(turn => turn == failedTurn)
            .ThenByDescending(turn => turn.Priority)
            .ThenBy(turn => grade?.Rank(turn.Point.MessageIndex))
            .ThenByDescending(turn => turn.Point.MessageIndex)
            .Select(turn => turn.Point)
            .DistinctBy(point => point.Skill)
            .ToList();

        var improvements = ordered.Where(point => !point.IsStrength).Take(2);
        var strengths = ordered.Where(point => point.IsStrength).Take(2);
        return improvements.Concat(strengths).Take(3).ToArray();
    }

    private static string Quote(CoachingPoint point) => $"<em>«{WebUtility.HtmlEncode(point.Quote)}»</em>";

    private static string RenderDetails(IEnumerable<CoachingPoint> points, string note)
    {
        var content = new StringBuilder();
        if (note.Length > 0)
        {
            content.Append($"<p>{note}</p>");
        }

        foreach (var group in points.OrderByDescending(point => point.IsStrength).GroupBy(point => point.IsStrength))
        {
            content.Append(group.Key ? "<h3>Что сохранить</h3>" : "<h3>Что попробовать иначе</h3>");
            foreach (var point in group)
            {
                var drill = CoachingCatalog.Find(point.Skill)!;
                content.Append($"<p><strong>{point.Title}</strong> · реплика №{point.MessageIndex + 1}</p>");
                content.Append($"<p>{Quote(point)} {point.Finding}</p>");
                content.Append($"<p>{drill.Exercise}</p><p><strong>Пример для следующей попытки</strong> {drill.Example}</p>");
            }
        }

        return content.ToString();
    }
}
