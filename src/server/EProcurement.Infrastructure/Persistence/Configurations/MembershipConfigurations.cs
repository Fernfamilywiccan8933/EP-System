using EProcurement.Domain.Membership;
using EProcurement.Domain.Rbac;
using EProcurement.Domain.Suppliers;
using EProcurement.Domain.Tenancy;
using EProcurement.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EProcurement.Infrastructure.Persistence.Configurations;

public sealed class EntityMembershipConfiguration : IEntityTypeConfiguration<EntityMembership>
{
    public void Configure(EntityTypeBuilder<EntityMembership> builder)
    {
        builder.ToTable("EntityMemberships");
        builder.HasKey(membership => membership.Id);
        builder.Property(membership => membership.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.HasIndex(membership => new { membership.Id, membership.GovernmentEntityId }).IsUnique();
        builder.HasIndex(membership => new { membership.UserId, membership.GovernmentEntityId })
            .IsUnique()
            .HasFilter("\"Status\" = 'Active'")
            .HasDatabaseName("IX_EntityMemberships_ActiveUserEntity");
        builder.HasIndex(membership => membership.GovernmentEntityId);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(membership => membership.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<GovernmentEntity>()
            .WithMany()
            .HasForeignKey(membership => membership.GovernmentEntityId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class EntityMembershipRoleConfiguration : IEntityTypeConfiguration<EntityMembershipRole>
{
    public void Configure(EntityTypeBuilder<EntityMembershipRole> builder)
    {
        builder.ToTable("EntityMembershipRoles");
        builder.HasKey(assignment => assignment.Id);
        builder.HasIndex(assignment => new { assignment.EntityMembershipId, assignment.RoleDefinitionId }).IsUnique();
        builder.HasIndex(assignment => assignment.GovernmentEntityId);

        builder.HasOne<EntityMembership>()
            .WithMany()
            .HasForeignKey(assignment => new { assignment.EntityMembershipId, assignment.GovernmentEntityId })
            .HasPrincipalKey(membership => new { membership.Id, membership.GovernmentEntityId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<RoleDefinition>()
            .WithMany()
            .HasForeignKey(assignment => assignment.RoleDefinitionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SupplierMembershipConfiguration : IEntityTypeConfiguration<SupplierMembership>
{
    public void Configure(EntityTypeBuilder<SupplierMembership> builder)
    {
        builder.ToTable("SupplierMemberships");
        builder.HasKey(membership => membership.Id);
        builder.Property(membership => membership.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.HasIndex(membership => new { membership.UserId, membership.SupplierId })
            .IsUnique()
            .HasFilter("\"Status\" = 'Active'")
            .HasDatabaseName("IX_SupplierMemberships_ActiveUserSupplier");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(membership => membership.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Supplier>()
            .WithMany()
            .HasForeignKey(membership => membership.SupplierId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SupplierMembershipRoleConfiguration : IEntityTypeConfiguration<SupplierMembershipRole>
{
    public void Configure(EntityTypeBuilder<SupplierMembershipRole> builder)
    {
        builder.ToTable("SupplierMembershipRoles");
        builder.HasKey(assignment => assignment.Id);
        builder.HasIndex(assignment => new { assignment.SupplierMembershipId, assignment.RoleDefinitionId }).IsUnique();

        builder.HasOne<SupplierMembership>()
            .WithMany()
            .HasForeignKey(assignment => assignment.SupplierMembershipId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<RoleDefinition>()
            .WithMany()
            .HasForeignKey(assignment => assignment.RoleDefinitionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PlatformUserRoleConfiguration : IEntityTypeConfiguration<PlatformUserRole>
{
    public void Configure(EntityTypeBuilder<PlatformUserRole> builder)
    {
        builder.ToTable("PlatformUserRoles");
        builder.HasKey(assignment => assignment.Id);
        builder.HasIndex(assignment => new { assignment.UserId, assignment.RoleDefinitionId }).IsUnique();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(assignment => assignment.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<RoleDefinition>()
            .WithMany()
            .HasForeignKey(assignment => assignment.RoleDefinitionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
