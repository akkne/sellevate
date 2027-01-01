using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sellevate.Company.Common.Constants;
using Sellevate.Company.Features.Companies.Models;
using CompanyEntity = Sellevate.Company.Features.Companies.Models.Company;

namespace Sellevate.Company.Features.Companies.Configurations;

/// <summary>
/// Both indexes begin with the organization. The filtered index limits the reminder scan
/// to companies with a scheduled follow-up.
/// </summary>
internal sealed class CompanyEntityConfiguration : IEntityTypeConfiguration<CompanyEntity>
{
    public void Configure(EntityTypeBuilder<CompanyEntity> builder)
    {
        builder.ToTable("Companies");

        builder.HasKey(company => company.Id);

        builder.Property(company => company.OrganizationId)
            .IsRequired();

        builder.Property(company => company.Name)
            .IsRequired()
            .HasMaxLength(CompanyFieldLengths.Name);

        builder.Property(company => company.Description)
            .IsRequired()
            .HasMaxLength(CompanyFieldLengths.CompanyDescription)
            .HasDefaultValue(string.Empty);

        builder.Property(company => company.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(CompanyFieldLengths.CompanyStatusColumn)
            .HasDefaultValue(CompanyStatus.Lead);

        builder.Property(company => company.NextActionAt)
            .IsRequired(false);

        builder.Property(company => company.NextActionNote)
            .IsRequired(false)
            .HasMaxLength(CompanyFieldLengths.NextActionNote);

        builder.Property(company => company.FollowUpNotifiedAt)
            .IsRequired(false);

        builder.Property(company => company.BriefingContent)
            .IsRequired(false);

        builder.Property(company => company.BriefingGeneratedAt)
            .IsRequired(false);

        builder.Property(company => company.ReadinessJson)
            .IsRequired(false);

        builder.Property(company => company.ReadinessGeneratedAt)
            .IsRequired(false);

        builder.Property(company => company.ReadinessNoFeedbackUntil)
            .IsRequired(false);

        builder.Property(company => company.CreatedAt)
            .IsRequired();

        builder.Property(company => company.UpdatedAt)
            .IsRequired();

        builder.HasIndex(company => new { company.OrganizationId, company.UserId })
            .HasDatabaseName("IX_Companies_OrganizationId_UserId");

        builder.HasIndex(company => new { company.OrganizationId, company.NextActionAt })
            .HasDatabaseName("IX_Companies_OrganizationId_NextActionAt")
            .HasFilter("\"NextActionAt\" IS NOT NULL");

        builder.HasMany(company => company.CallLogEntries)
            .WithOne(entry => entry.Company)
            .HasForeignKey(entry => entry.CompanyId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(company => company.PracticeCalls)
            .WithOne(practiceCall => practiceCall.Company)
            .HasForeignKey(practiceCall => practiceCall.CompanyId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(company => company.Contacts)
            .WithOne(contact => contact.Company)
            .HasForeignKey(contact => contact.CompanyId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(company => company.Personas)
            .WithOne(persona => persona.Company)
            .HasForeignKey(persona => persona.CompanyId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
