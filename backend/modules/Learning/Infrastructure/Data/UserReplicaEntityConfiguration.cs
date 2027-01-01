using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sellevate.Learning.Identity;

namespace Sellevate.Learning.Infrastructure.Data;

/// <summary>
/// Learning's <c>UserReplicaHandler</c> updates this projection in Identity's
/// transaction. The user ID identifies one platform account across memberships,
/// so the primary key prevents duplicate rows on repeated registration events.
/// </summary>
public sealed class UserReplicaEntityConfiguration : IEntityTypeConfiguration<UserReplica>
{
    public void Configure(EntityTypeBuilder<UserReplica> builder)
    {
        builder.ToTable("UserReplicas");
        builder.HasKey(userReplica => userReplica.UserId);
        builder.Property(userReplica => userReplica.Email)
            .IsRequired()
            .HasMaxLength(320);
        builder.Property(userReplica => userReplica.DisplayName)
            .IsRequired()
            .HasMaxLength(200);
    }
}
