using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sellevate.Gamification.Features.Gamification.Models;

namespace Sellevate.Gamification.Infrastructure.Data;

internal sealed class CompletedActivityEntityConfiguration : IEntityTypeConfiguration<CompletedActivity>
{
    public void Configure(EntityTypeBuilder<CompletedActivity> builder)
    {
        builder.ToTable("CompletedActivities");
        builder.HasKey(activity => activity.Id);
        builder.Property(activity => activity.Kind).HasMaxLength(32);
        builder.Property(activity => activity.SubjectId).HasMaxLength(128);
        builder.HasIndex(activity => new { activity.CompletedAt, activity.Id });
        builder.HasIndex(activity => new { activity.OrganizationId, activity.UserId, activity.Kind, activity.SubjectId })
            .IsUnique();
    }
}
