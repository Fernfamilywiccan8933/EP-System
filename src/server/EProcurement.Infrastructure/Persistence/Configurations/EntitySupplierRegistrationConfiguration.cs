using EProcurement.Domain.Suppliers;
using EProcurement.Domain.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EProcurement.Infrastructure.Persistence.Configurations;

public sealed class EntitySupplierRegistrationConfiguration : IEntityTypeConfiguration<EntitySupplierRegistration>
{
    public void Configure(EntityTypeBuilder<EntitySupplierRegistration> builder)
    {
        builder.ToTable("EntitySupplierRegistrations");
        builder.HasKey(registration => new { registration.GovernmentEntityId, registration.SupplierId });
        builder.HasOne<GovernmentEntity>().WithMany()
            .HasForeignKey(registration => registration.GovernmentEntityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Supplier>().WithMany()
            .HasForeignKey(registration => registration.SupplierId).OnDelete(DeleteBehavior.Restrict);
    }
}
