using EProcurement.Domain.Membership;
using EProcurement.Domain.Rbac;
using EProcurement.Domain.Tenancy;
using EProcurement.Domain.Tenders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EProcurement.Infrastructure.Persistence.Configurations;

public sealed class TenderConfiguration : IEntityTypeConfiguration<Tender>
{
    public void Configure(EntityTypeBuilder<Tender> builder)
    {
        builder.ToTable("Tenders", table =>
        {
            table.HasCheckConstraint("CK_Tenders_SubmissionDeadline", "\"SubmissionDeadlineUtc\" > \"CreatedAtUtc\"");
            table.HasCheckConstraint("CK_Tenders_PublicationState", """
                ("Status" = 'Draft' AND "PublishedAtUtc" IS NULL)
                OR ("Status" = 'Published' AND "PublishedAtUtc" IS NOT NULL
                    AND "PublishedAtUtc" >= "CreatedAtUtc" AND "PublishedAtUtc" < "SubmissionDeadlineUtc")
                """);
        });
        builder.HasKey(tender => tender.Id);
        builder.Property(tender => tender.Id).ValueGeneratedNever();
        builder.Property(tender => tender.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(tender => tender.TechnicalWeight).HasPrecision(5, 2);

        builder.HasOne<GovernmentEntity>()
            .WithMany()
            .HasForeignKey(tender => tender.GovernmentEntityId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(tender => tender.Translations)
            .WithOne()
            .HasForeignKey(translation => new { translation.GovernmentEntityId, translation.TenderId })
            .HasPrincipalKey(tender => new { tender.GovernmentEntityId, tender.Id })
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(tender => tender.Translations).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class TenderTranslationConfiguration : IEntityTypeConfiguration<TenderTranslation>
{
    public void Configure(EntityTypeBuilder<TenderTranslation> builder)
    {
        builder.ToTable("TenderTranslations", table =>
            table.HasCheckConstraint("CK_TenderTranslations_Language", "\"Language\" IN ('ar', 'en')"));
        builder.HasKey(translation => new { translation.GovernmentEntityId, translation.TenderId, translation.Language });
        builder.Property(translation => translation.Language).HasMaxLength(2);
        builder.Property(translation => translation.Title).HasMaxLength(TenderTranslation.MaxTitleLength).IsRequired();
        builder.Property(translation => translation.Description).HasColumnType("text").IsRequired();
    }
}

public sealed class TenderRoleAssignmentConfiguration : IEntityTypeConfiguration<TenderRoleAssignment>
{
    public void Configure(EntityTypeBuilder<TenderRoleAssignment> builder)
    {
        builder.ToTable("TenderRoleAssignments");
        builder.HasKey(assignment => new
        {
            assignment.GovernmentEntityId,
            assignment.TenderId,
            assignment.EntityMembershipId,
            assignment.RoleDefinitionId,
        });

        builder.HasOne<Tender>().WithMany()
            .HasForeignKey(assignment => new { assignment.GovernmentEntityId, assignment.TenderId })
            .HasPrincipalKey(tender => new { tender.GovernmentEntityId, tender.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<EntityMembership>().WithMany()
            .HasForeignKey(assignment => new { assignment.EntityMembershipId, assignment.GovernmentEntityId })
            .HasPrincipalKey(membership => new { membership.Id, membership.GovernmentEntityId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<RoleDefinition>().WithMany()
            .HasForeignKey(assignment => assignment.RoleDefinitionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
