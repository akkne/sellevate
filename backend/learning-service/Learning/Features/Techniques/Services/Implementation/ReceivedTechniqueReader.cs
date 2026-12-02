using Microsoft.EntityFrameworkCore;
using Sellevate.Learning.Common.Constants;
using Sellevate.Learning.Features.Assignments.Services.Implementation;
using Sellevate.Learning.Features.Content;
using Sellevate.Learning.Features.Techniques.Models;
using Sellevate.Learning.Infrastructure.Data;

namespace Sellevate.Learning.Features.Techniques.Services.Implementation;

internal sealed record GuidebookEntry(Technique Article, string? TeamSource = null);

/// <summary>Reads the published materials issued to the learner, including completed assignments.</summary>
internal sealed class ReceivedTechniqueReader(LearningDbContext databaseContext)
{
    internal const string SlugPrefix = "received-";

    public async Task<IReadOnlyList<GuidebookEntry>> ReadAsync(Guid? userId, CancellationToken cancellationToken, Guid? versionId = null, Guid? materialId = null)
    {
        if (userId is null || databaseContext.TenantContext.OrganizationId is not { } organizationId)
        {
            return [];
        }

        var now = DateTime.UtcNow;
        var assignments = await (
            from progress in databaseContext.AssignmentProgressRecords.AsNoTracking()
            join assignment in databaseContext.Assignments on progress.AssignmentId equals assignment.Id
            where progress.UserId == userId && progress.OrganizationId == organizationId
                  && assignment.OrganizationId == organizationId && assignment.Status != AssignmentStatuses.Draft
                  && (assignment.OpensAt == null || assignment.OpensAt <= now)
            orderby assignment.ActivatedAt descending, assignment.Id
            select new { assignment.Content, assignment.Title }).ToListAsync(cancellationToken);

        var enrollment = await databaseContext.ProgramEnrollments.AsNoTracking()
            .Where(record => record.UserId == userId && record.OrganizationId == organizationId)
            .Select(record => new { record.ProgramVersionId, record.GuidebookProgramVersionIds })
            .SingleOrDefaultAsync(cancellationToken);
        var versionIds = new HashSet<Guid>();
        if (enrollment is not null && materialId is null)
        {
            var programIds = enrollment.GuidebookProgramVersionIds.Append(enrollment.ProgramVersionId).ToArray();
            versionIds.UnionWith(await databaseContext.ProgramItems.AsNoTracking()
                .Where(item => programIds.Contains(item.ProgramVersionId) && item.OrganizationId == organizationId
                    && item.ProgramVersion!.Status != ProgramVersionStatuses.Draft)
                .Select(item => item.LessonVersionId).ToListAsync(cancellationToken));
        }

        var referenceSources = new Dictionary<Guid, string>();
        foreach (var assignment in assignments)
        {
            foreach (var item in AssignmentDocumentSerializer.DeserializeContent(assignment.Content))
            {
                if (!Guid.TryParse(item.Reference, out var id))
                {
                    continue;
                }

                if (item.Kind == AssignmentContentItemKinds.LessonVersion)
                {
                    versionIds.Add(id);
                }
                else if (item.Kind == AssignmentContentItemKinds.ReferenceMaterial)
                {
                    referenceSources.TryAdd(id, assignment.Title);
                }
            }
        }

        var entries = new List<GuidebookEntry>();
        if (materialId is null)
        {
            var studiedVersions = databaseContext.UserExerciseAttempts
                .Where(attempt => attempt.UserId == userId && attempt.OrganizationId == organizationId)
                .Select(attempt => attempt.LessonVersionId);
            var versions = await (
                from version in databaseContext.LessonVersions.AsNoTracking()
                join lesson in databaseContext.Lessons on version.LessonId equals lesson.Id
                join topic in databaseContext.Topics on lesson.TopicId equals topic.Id
                where (versionId == null || version.Id == versionId) && version.Status != LessonVersionStatuses.Draft
                      && (versionIds.Contains(version.Id) || (version.OrganizationId == organizationId && studiedVersions.Contains(version.Id)))
                      && (version.OrganizationId == null || version.OrganizationId == organizationId)
                orderby version.VersionNumber descending, version.Id
                select new { version.Id, version.Content, topic.SkillId }).ToListAsync(cancellationToken);

            foreach (var version in versions)
            {
                entries.AddRange(LessonTechniqueText.Read(version.Id, version.Content, version.SkillId));
            }
        }

        if (referenceSources.Count > 0 && versionId is null)
        {
            var ids = referenceSources.Keys.ToArray();
            var materials = await databaseContext.ReferenceMaterials.AsNoTracking().ResolveOverrides(databaseContext)
                .Where(material => (materialId == null || material.Id == materialId)
                    && (material.OrganizationId == null || material.OrganizationId == organizationId)
                    && (ids.Contains(material.Id) || (material.ParentMaterialId.HasValue && ids.Contains(material.ParentMaterialId.Value))))
                .ToListAsync(cancellationToken);

            foreach (var material in materials.Where(material => !string.IsNullOrWhiteSpace(material.MarkdownContent)))
            {
                var article = new Technique
                {
                    Id = material.Id,
                    Slug = $"{SlugPrefix}reference-{material.Id:N}",
                    PrimarySkillId = material.SkillId,
                    Name = material.Title,
                    Summary = LessonTechniqueText.Excerpt(material.MarkdownContent),
                    Body = material.MarkdownContent,
                    Tags = material.Tags?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [],
                };
                var source = referenceSources.GetValueOrDefault(material.Id) ?? referenceSources[material.ParentMaterialId!.Value];
                entries.Add(new GuidebookEntry(article, source));
            }
        }

        return entries.DistinctBy(entry => entry.Article.Id).ToArray();
    }
}
