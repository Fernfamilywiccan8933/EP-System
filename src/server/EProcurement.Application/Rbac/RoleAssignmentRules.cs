using EProcurement.Domain.Rbac;

namespace EProcurement.Application.Rbac;

public static class RoleAssignmentRules
{
    public static bool Allows(RoleAssignmentKind allowed, RoleAssignmentKind requested) =>
        requested != RoleAssignmentKind.None && allowed.HasFlag(requested);

    /// <summary>
    /// Entity administrators may assign a role only when every entity-scoped permission on that role
    /// is already held by the actor. Platform-scoped permissions cannot be granted through an entity membership.
    /// Tender-scoped permissions stay ineffective until a tender assignment exists, so they do not block the entity attachment.
    /// </summary>
    public static bool EntityActorMayAssign(IReadOnlySet<string> actorEntityPermissions, IReadOnlyList<AssignedPermission> rolePermissions)
    {
        if (rolePermissions.Any(permission => permission.RequiredScope == PermissionScope.Platform))
        {
            return false;
        }

        return rolePermissions
            .Where(permission => permission.RequiredScope == PermissionScope.Entity)
            .All(permission => actorEntityPermissions.Contains(permission.Name));
    }

    /// <summary>
    /// Supplier administrators may attach only supplier-organization-scoped roles through supplier membership APIs.
    /// </summary>
    public static bool SupplierActorMayAssign(IReadOnlyList<AssignedPermission> rolePermissions) =>
        rolePermissions.All(permission => permission.RequiredScope == PermissionScope.SupplierOrganization);
}
