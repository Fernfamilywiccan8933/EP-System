using EProcurement.Domain.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EProcurement.Infrastructure.Persistence.Configurations;

public sealed class GovernmentEntityConfiguration : IEntityTypeConfiguration<GovernmentEntity>
{
    public void Configure(EntityTypeBuilder<GovernmentEntity> builder)
    {
        builder.ToTable("GovernmentEntities");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Code).HasMaxLength(64).IsRequired();
        builder.Property(entity => entity.NameEn).HasMaxLength(256).IsRequired();
        builder.Property(entity => entity.NameAr).HasMaxLength(256).IsRequired();
        builder.Property(entity => entity.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.HasIndex(entity => entity.Code).IsUnique();
    }
}
