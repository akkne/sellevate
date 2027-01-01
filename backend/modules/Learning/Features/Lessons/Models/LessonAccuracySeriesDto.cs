namespace Sellevate.Learning.Features.Lessons.Models;

/// <summary>
/// Phase 40.16. The accuracy of one lesson for the calling organization, split into the segments a
/// dashboard may draw as one continuous line.
/// </summary>
/// <param name="Segments">
/// Ordered by version number, oldest first. Empty for a lesson nobody has published yet.
/// </param>
/// <param name="UnversionedAttempts">
/// Attempts with no recorded <c>LessonVersionId</c>. A separate bucket preserves the
/// distinction between historical answers and answers scored against version 1.
/// </param>
public sealed record LessonAccuracySeriesDto(
    Guid LessonId,
    IReadOnlyList<LessonAccuracySegmentDto> Segments,
    LessonAttemptStatisticsDto UnversionedAttempts);
