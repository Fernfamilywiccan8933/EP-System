using EProcurement.Domain.Suppliers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EProcurement.Infrastructure.Persistence.Configurations;

public sealed class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        builder.ToTable("Suppliers");
        builder.HasKey(supplier => supplier.Id);
        builder.Property(supplier => supplier.Code).HasMaxLength(64).IsRequired();
        builder.Property(supplier => supplier.LegalName).HasMaxLength(256).IsRequired();
        builder.Property(supplier => supplier.LegalNameAr).HasMaxLength(256);
        builder.HasIndex(supplier => supplier.Code).IsUnique();
    }
}
