using EProcurement.Application.Rbac;
using EProcurement.Domain.Rbac;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EProcurement.Infrastructure.Persistence.Configurations;

public sealed class PermissionDefinitionConfiguration : IEntityTypeConfiguration<PermissionDefinition>
{
    public void Configure(EntityTypeBuilder<PermissionDefinition> builder)
    {
        builder.ToTable("PermissionDefinitions");
        builder.HasKey(permission => permission.Id);
        builder.Property(permission => permission.Name).HasMaxLength(128).IsRequired();
        builder.Property(permission => permission.RequiredScope).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.HasIndex(permission => permission.Name).IsUnique();
        builder.HasData(RbacCatalog.Permissions.Select(permission => new PermissionDefinition
        {
            Id = permission.Id,
            Name = permission.Name,
            RequiredScope = permission.RequiredScope,
        }).ToArray());
    }
}

public sealed class RoleDefinitionConfiguration : IEntityTypeConfiguration<RoleDefinition>
{
    public void Configure(EntityTypeBuilder<RoleDefinition> builder)
    {
        builder.ToTable("RoleDefinitions");
        builder.HasKey(role => role.Id);
        builder.Property(role => role.Name).HasMaxLength(64).IsRequired();
        builder.Property(role => role.AllowedAssignmentKinds).HasConversion<int>().IsRequired();
        builder.HasIndex(role => role.Name).IsUnique();
        builder.HasData(RbacCatalog.Roles.Select(role => new RoleDefinition
        {
            Id = role.Id,
            Name = role.Name,
            AllowedAssignmentKinds = role.AllowedAssignmentKinds,
        }).ToArray());
    }
}

public sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("RolePermissions");
        builder.HasKey(link => new { link.RoleDefinitionId, link.PermissionDefinitionId });

        builder.HasOne<RoleDefinition>()
            .WithMany()
            .HasForeignKey(link => link.RoleDefinitionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<PermissionDefinition>()
            .WithMany()
            .HasForeignKey(link => link.PermissionDefinitionId)
            .OnDelete(DeleteBehavior.Cascade);

        var permissions = RbacCatalog.Permissions.ToDictionary(permission => permission.Name, permission => permission.Id);
        var links = RbacCatalog.Roles
            .SelectMany(role => role.PermissionNames.Select(name => new RolePermission
            {
                RoleDefinitionId = role.Id,
                PermissionDefinitionId = permissions[name],
            }))
            .ToArray();
        builder.HasData(links);
    }
}
