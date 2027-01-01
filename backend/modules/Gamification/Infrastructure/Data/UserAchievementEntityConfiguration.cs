using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sellevate.Gamification.Features.Achievements.Models;
using Sellevate.Gamification.Features.Gamification.Models;

namespace Sellevate.Gamification.Infrastructure.Data;

public sealed class UserAchievementEntityConfiguration : IEntityTypeConfiguration<UserAchievement>
{
    public void Configure(EntityTypeBuilder<UserAchievement> builder)
    {
        builder.ToTable("UserAchievements");
        builder.HasKey(userAchievement => userAchievement.Id);
        builder.HasIndex(userAchievement =>
            new { userAchievement.OrganizationId, userAchievement.UserId, userAchievement.AchievementId })
            .IsUnique();
        builder.HasIndex(row => row.ActivityId).HasFilter("\"ActivityId\" IS NOT NULL");
        builder.HasOne<CompletedActivity>().WithMany()
            .HasForeignKey(row => row.ActivityId).OnDelete(DeleteBehavior.Restrict);
    }
}
