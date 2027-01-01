using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sellevate.Gamification.Features.Gamification.Models;

namespace Sellevate.Gamification.Infrastructure.Data;

/// <summary>Activity IDs and legacy grant IDs are globally unique, including across organizations.</summary>
public sealed class UserExperiencePointsRecordEntityConfiguration : IEntityTypeConfiguration<UserExperiencePointsRecord>
{
    public void Configure(EntityTypeBuilder<UserExperiencePointsRecord> builder)
    {
        builder.ToTable("UserXpRecords");
        builder.HasKey(record => record.Id);
        builder.Property(record => record.Source).IsRequired();
        builder.Property(record => record.SourceEventId).IsRequired(false);
        builder.HasIndex(record => new { record.OrganizationId, record.UserId });

        builder.HasIndex(record => record.SourceEventId)
            .IsUnique()
            .HasFilter("\"SourceEventId\" IS NOT NULL");
        builder.HasIndex(row => row.ActivityId).HasFilter("\"ActivityId\" IS NOT NULL");
        builder.HasOne<CompletedActivity>().WithMany()
            .HasForeignKey(row => row.ActivityId).OnDelete(DeleteBehavior.Restrict);
    }
}
