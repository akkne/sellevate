using System.Text.Json;
using Sellevate.Learning.Common.Constants;
using Sellevate.Learning.Features.Techniques.Models;

namespace Sellevate.Learning.Features.Techniques.Services.Implementation;

/// <summary>Projects learner-facing technique notes from a frozen lesson. Grading fields stay in the snapshot.</summary>
internal static class LessonTechniqueText
{
    public static IEnumerable<GuidebookEntry> Read(Guid versionId, string snapshot, Guid skillId)
    {
        using var document = JsonDocument.Parse(snapshot);
        var root = document.RootElement;
        if (!TryField(root, "exercises", JsonValueKind.Array, out var exercises))
        {
            yield break;
        }

        var lessonTitle = Text(root, "title");
        foreach (var exercise in exercises.EnumerateArray())
        {
            if (!Guid.TryParse(Text(exercise, "exerciseId"), out var id)
                || !TryField(exercise, "content", JsonValueKind.Object, out var content))
            {
                continue;
            }

            var note = ReadNote(content, Text(exercise, "type"), lessonTitle);
            if (note is null)
            {
                continue;
            }

            var article = new Technique
            {
                Id = id,
                Slug = $"{ReceivedTechniqueReader.SlugPrefix}exercise-{versionId:N}-{id:N}",
                PrimarySkillId = skillId,
                Name = note.Value.Title,
                Summary = note.Value.Summary,
                Body = note.Value.Body,
            };
            yield return new GuidebookEntry(article, lessonTitle);
        }
    }

    private static (string Title, string Summary, string Body)? ReadNote(JsonElement content, string type, string lessonTitle)
    {
        if (TryField(content, "guidebook", JsonValueKind.Object, out var note))
        {
            var title = Text(note, "title");
            var summary = Text(note, "summary");
            var body = Text(note, "body");
            if (title.Length > 0 && summary.Length > 0 && body.Length > 0)
            {
                return (title, summary, body);
            }
        }

        if (type != ExerciseTypes.TheoryCard)
        {
            return null;
        }

        var theory = Text(content, "layout") switch
        {
            "text" => Text(content, "body"),
            "quote" => Text(content, "text"),
            "bullets" when TryField(content, "items", JsonValueKind.Array, out var items) =>
                string.Join("\n", items.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String)
                    .Select(item => item.GetString()).Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => $"- {value}")),
            "dialogue" when TryField(content, "turns", JsonValueKind.Array, out var turns) =>
                string.Join("\n\n", turns.EnumerateArray().Select(turn => Text(turn, "text")).Where(value => value.Length > 0)),
            _ => string.Empty,
        };
        var theoryTitle = Text(content, "title");
        return theory.Length == 0 ? null : (theoryTitle.Length > 0 ? theoryTitle : lessonTitle, Excerpt(theory), theory);
    }

    public static string Excerpt(string body)
    {
        const int maximumLength = 200;
        var firstParagraph = body.Trim().Split('\n', 2)[0].TrimStart('#', '>', '-', ' ').TrimEnd();
        if (firstParagraph.Length <= maximumLength)
        {
            return firstParagraph;
        }

        var lastSpace = firstParagraph.LastIndexOf(' ', maximumLength);
        return firstParagraph[..(lastSpace > 0 ? lastSpace : maximumLength)] + "…";
    }

    private static string Text(JsonElement element, string key) =>
        TryField(element, key, JsonValueKind.String, out var field) ? field.GetString()!.Trim() : string.Empty;

    private static bool TryField(JsonElement element, string key, JsonValueKind kind, out JsonElement field)
    {
        field = default;
        return element.ValueKind == JsonValueKind.Object && element.TryGetProperty(key, out field) && field.ValueKind == kind;
    }
}
