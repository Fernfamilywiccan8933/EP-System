namespace EProcurement.Domain.Rbac;

/// <summary>
/// Where a role may be attached. Committee assignments remain catalog-only.
/// </summary>
[Flags]
public enum RoleAssignmentKind
{
    None = 0,
    PlatformUserRole = 1,
    EntityMembershipRole = 2,
    SupplierMembershipRole = 4,
    TenderRoleAssignment = 8,
    CommitteeMembership = 16,
}
