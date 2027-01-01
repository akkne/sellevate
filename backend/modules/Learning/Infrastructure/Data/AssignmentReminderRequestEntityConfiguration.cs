using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sellevate.Learning.Features.Assignments.Models;

namespace Sellevate.Learning.Infrastructure.Data;

public sealed class AssignmentReminderRequestEntityConfiguration : IEntityTypeConfiguration<AssignmentReminderRequest>
{
    public void Configure(EntityTypeBuilder<AssignmentReminderRequest> builder)
    {
        builder.ToTable("AssignmentReminderRequests");
        builder.HasKey(request => new { request.OrganizationId, request.RequestId });
        builder.Property(request => request.Scope).HasMaxLength(32);
        builder.HasOne<Assignment>()
            .WithMany()
            .HasForeignKey(request => request.AssignmentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(request => new { request.OrganizationId, request.RequestedAt })
            .HasFilter("\"ProcessedAt\" IS NULL");
    }
}
