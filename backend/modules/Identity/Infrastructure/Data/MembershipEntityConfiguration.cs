using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sellevate.Identity.Features.Auth.Models;
using Sellevate.Identity.Features.Membership.Models;

namespace Sellevate.Identity.Infrastructure.Data;

/// <summary>
/// Identity owns the membership and the cascading user foreign key. Organization identifiers
/// reference the registry in a separate schema and do not have a cross-module foreign key.
/// </summary>
public sealed class MembershipEntityConfiguration : IEntityTypeConfiguration<Membership>
{
    public void Configure(EntityTypeBuilder<Membership> builder)
    {
        builder.ToTable("Memberships");
        builder.HasKey(membership => new { membership.UserId, membership.OrganizationId });

        builder.Property(membership => membership.OrganizationId);

        builder.Property(membership => membership.Role)
            .HasConversion<int>();
        builder.Property(membership => membership.Status)
            .HasConversion<int>()
            .HasDefaultValue(MembershipStatus.Active);
        builder.Property(membership => membership.JoinedAt)
            .IsRequired();

        builder.HasIndex(membership => membership.OrganizationId);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(membership => membership.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
