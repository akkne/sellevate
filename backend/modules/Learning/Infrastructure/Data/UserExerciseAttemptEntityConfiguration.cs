using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sellevate.Learning.Features.Lessons.Models;

namespace Sellevate.Learning.Infrastructure.Data;

/// <summary>
/// Maps one graded exercise attempt. Organization first, per docs/operations/tenancy.md §3.
///
/// <para>
/// The accuracy series groups an organization's attempts by the snapshot used for grading.
/// The Learning ModuleSchema migration builds this index on new and imported installations.
/// </para>
/// </summary>
public sealed class UserExerciseAttemptEntityConfiguration : IEntityTypeConfiguration<UserExerciseAttempt>
{
    public void Configure(EntityTypeBuilder<UserExerciseAttempt> builder)
    {
        builder.Property(attempt => attempt.SerializedAnswer)
            .HasColumnType("jsonb");

        builder.Property(attempt => attempt.SerializedAiFeedback)
            .HasColumnType("jsonb");

        builder.Property(attempt => attempt.OrganizationId)
            .IsRequired();

        builder.HasIndex(attempt => new { attempt.OrganizationId, attempt.UserId, attempt.ExerciseId });

        builder.HasIndex(attempt => new { attempt.OrganizationId, attempt.LessonVersionId, attempt.ExerciseId });
    }
}
