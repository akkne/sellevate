using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sellevate.Learning.Features.Assignments.Models;

namespace Sellevate.Learning.Infrastructure.Data;

/// <summary>
/// Maps one graded practice conversation mirrored in from AI.
///
/// <para>
/// The unique index protects one score per organization, learner and session, even on a replay.
/// </para>
///
/// <para>
/// The second index serves the evaluator's query: one person's conversations on one scenario since an
/// assignment was issued. Tenant-leading, per the convention every table since 40.10 follows.
/// </para>
/// </summary>
public sealed class UserDialogScoreEntityConfiguration : IEntityTypeConfiguration<UserDialogScore>
{
    public void Configure(EntityTypeBuilder<UserDialogScore> builder)
    {
        builder.ToTable("UserDialogScores");

        builder.HasKey(score => score.Id);

        builder.Property(score => score.OrganizationId).IsRequired();
        builder.Property(score => score.UserId).IsRequired();

        builder.Property(score => score.SessionId)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(score => score.DialogModeKey)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(score => score.DialogModeId).IsRequired();
        builder.Property(score => score.Score).IsRequired();
        builder.Property(score => score.EvaluatedAt).IsRequired();

        builder.HasIndex(score => new { score.OrganizationId, score.UserId, score.SessionId })
            .IsUnique();

        builder.HasIndex(score => new
        {
            score.OrganizationId,
            score.UserId,
            score.DialogModeKey,
            score.EvaluatedAt,
        });
    }
}
