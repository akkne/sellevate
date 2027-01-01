using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sellevate.Learning.Features.Lessons.Models;

namespace Sellevate.Learning.Infrastructure.Data;

/// <summary>
/// Maps one learner's standing on one lesson. Organization first, per docs/operations/tenancy.md §3, with
/// the same no-unique-constraint reasoning as <see cref="UserSkillProgressEntityConfiguration"/>.
///
/// <para>
/// The organization and lesson version index supports team completion counts.
/// The Learning ModuleSchema migration builds it on new and imported installations.
/// </para>
/// </summary>
public sealed class UserLessonProgressEntityConfiguration : IEntityTypeConfiguration<UserLessonProgress>
{
    public void Configure(EntityTypeBuilder<UserLessonProgress> builder)
    {
        builder.Property(progress => progress.OrganizationId)
            .IsRequired();

        builder.HasIndex(progress => new { progress.OrganizationId, progress.UserId, progress.LessonId });

        builder.HasIndex(progress => new { progress.OrganizationId, progress.LessonVersionId });
    }
}
