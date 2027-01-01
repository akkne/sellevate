using Sellevate.Learning.Features.Content;
using Sellevate.Learning.Features.Lessons.Models;

namespace Sellevate.Learning.Infrastructure.Data;

internal static class LearningPathQueries
{
    internal const string CourseSlug = "sales-basics";

    /// <summary>
    /// A team's adaptation occupies its source lesson's place. Standalone homework can share
    /// the same topic without acquiring a position in the published course.
    /// </summary>
    internal static IQueryable<Lesson> LearningPathLessons(this LearningDbContext database) =>
        database.Lessons.ResolveOverrides(database).Where(lesson =>
            ((lesson.CoursePosition != null || lesson.ParentLesson!.CoursePosition != null)
                && database.Exercises.Any(exercise => exercise.LessonId == lesson.Id))
            || lesson.Topic!.Skill!.OrganizationId != null || lesson.Topic.Skill.IconicName != CourseSlug);

    internal static IQueryable<Lesson> PublishedCourseLessons(this LearningDbContext database) =>
        database.Lessons.ResolveOverrides(database).Where(lesson =>
            lesson.CoursePosition != null || lesson.ParentLesson!.CoursePosition != null);
}
