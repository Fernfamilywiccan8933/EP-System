namespace EProcurement.Domain.Rbac;

public sealed class RolePermission
{
    public Guid RoleDefinitionId { get; set; }

    public Guid PermissionDefinitionId { get; set; }
}
