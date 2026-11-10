using EProcurement.Domain.Grants;
using EProcurement.Domain.Tenancy;
using EProcurement.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EProcurement.Infrastructure.Persistence.Configurations;

public sealed class CrossEntityGrantConfiguration : IEntityTypeConfiguration<CrossEntityGrant>
{
    public void Configure(EntityTypeBuilder<CrossEntityGrant> builder)
    {
        builder.ToTable("CrossEntityGrants");
        builder.HasKey(grant => grant.Id);
        builder.Property(grant => grant.Scope).HasConversion<string>().HasMaxLength(64).IsRequired();
        builder.HasIndex(grant => grant.SourceGovernmentEntityId);
        builder.HasIndex(grant => grant.TargetGovernmentEntityId);

        builder.HasOne<GovernmentEntity>()
            .WithMany()
            .HasForeignKey(grant => grant.SourceGovernmentEntityId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<GovernmentEntity>()
            .WithMany()
            .HasForeignKey(grant => grant.TargetGovernmentEntityId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(grant => grant.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
