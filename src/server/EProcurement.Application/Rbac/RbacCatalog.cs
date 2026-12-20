using EProcurement.Domain.Rbac;

namespace EProcurement.Application.Rbac;

public sealed record PermissionSeed(Guid Id, string Name, PermissionScope RequiredScope);

public sealed record RoleSeed(Guid Id, string Name, RoleAssignmentKind AllowedAssignmentKinds, IReadOnlyList<string> PermissionNames);

public static class RbacCatalog
{
    private static readonly string[] CommitteePermissions =
    [
        PermissionNames.CommitteeBidsViewOpened,
        PermissionNames.CommitteeBidsViewTechnical,
        PermissionNames.CommitteeBidsViewFinancial,
        PermissionNames.CommitteeEvaluationRecord,
    ];

    private static readonly string[] SupplierUserPermissions =
    [
        PermissionNames.SupplierTendersViewPublished,
        PermissionNames.SupplierBidsSubmit,
        PermissionNames.SupplierBidsViewOwn,
        PermissionNames.SupplierBidsWithdraw,
    ];

    public static IReadOnlyList<PermissionSeed> Permissions { get; } = BuildPermissions();

    public static IReadOnlyList<RoleSeed> Roles { get; } =
    [
        Role(RoleNames.PlatformAdministrator, RoleAssignmentKind.PlatformUserRole,
        [
            PermissionNames.PlatformEntitiesCreate,
            PermissionNames.PlatformEntitiesSuspend,
            PermissionNames.PlatformEntitiesConfigure,
            PermissionNames.PlatformCrossEntityGrantManage,
            PermissionNames.PlatformAuditRead,
            PermissionNames.PlatformReportsCrossEntity,
            PermissionNames.PlatformUsersBreakGlass,
            PermissionNames.PlatformUsersInvite,
        ]),
        Role(RoleNames.EntityAdministrator, RoleAssignmentKind.EntityMembershipRole,
        [
            PermissionNames.EntityUsersManage,
            PermissionNames.EntitySettingsManage,
            PermissionNames.EntitySupplierEligibilityManage,
            PermissionNames.EntityTendersCreate,
            PermissionNames.EntityTendersPublish,
            PermissionNames.EntityTendersManageCommittee,
            PermissionNames.EntityAuditRead,
        ]),
        Role(RoleNames.ProcurementOfficer, RoleAssignmentKind.EntityMembershipRole,
        [
            PermissionNames.EntitySupplierEligibilityManage,
            PermissionNames.EntityTendersCreate,
            PermissionNames.EntityTendersPublish,
            PermissionNames.EntityTendersManageCommittee,
            PermissionNames.EntityBidsOpen,
            PermissionNames.EntityAuditRead,
        ]),
        Role(RoleNames.TenderCreator,
            RoleAssignmentKind.EntityMembershipRole | RoleAssignmentKind.TenderRoleAssignment,
        [
            PermissionNames.EntityTendersCreate,
            PermissionNames.TenderUpdate,
            PermissionNames.TenderViewInternal,
            PermissionNames.TenderDocumentsManage,
        ]),
        Role(RoleNames.BidOpeningOfficer,
            RoleAssignmentKind.EntityMembershipRole | RoleAssignmentKind.TenderRoleAssignment,
        [
            PermissionNames.EntityBidsOpen,
        ]),
        Role(RoleNames.FinancialReviewer,
            RoleAssignmentKind.EntityMembershipRole | RoleAssignmentKind.TenderRoleAssignment,
        [
            PermissionNames.EntityEvaluationSubmit,
        ]),
        Role(RoleNames.ScoringOfficer, RoleAssignmentKind.EntityMembershipRole,
        [
            PermissionNames.EntityScoringRunOfficial,
        ]),
        Role(RoleNames.AwardApprover,
            RoleAssignmentKind.EntityMembershipRole | RoleAssignmentKind.TenderRoleAssignment,
        [
            PermissionNames.EntityAwardsDecide,
        ]),
        Role(RoleNames.CommitteeMember, RoleAssignmentKind.CommitteeMembership, CommitteePermissions),
        Role(RoleNames.CommitteeChair, RoleAssignmentKind.CommitteeMembership, CommitteePermissions),
        Role(RoleNames.SupplierOrgAdmin, RoleAssignmentKind.SupplierMembershipRole,
        [
            PermissionNames.SupplierOrgManage,
            PermissionNames.SupplierUsersManage,
            ..SupplierUserPermissions,
        ]),
        Role(RoleNames.SupplierUser, RoleAssignmentKind.SupplierMembershipRole, SupplierUserPermissions),
        Role(RoleNames.AuthorizedAuditor,
            RoleAssignmentKind.PlatformUserRole | RoleAssignmentKind.EntityMembershipRole,
            []),
    ];

    public static IReadOnlyList<string> PermissionNamesForRole(string roleName) =>
        Roles.Single(role => role.Name == roleName).PermissionNames;

    public static RoleSeed GetRole(string roleName) =>
        Roles.Single(role => role.Name == roleName);

    public static PermissionSeed? FindPermission(string name) =>
        Permissions.FirstOrDefault(permission => permission.Name == name);

    private static IReadOnlyList<PermissionSeed> BuildPermissions()
    {
        (string Name, PermissionScope Scope)[] rows =
        [
            (PermissionNames.PlatformEntitiesCreate, PermissionScope.Platform),
            (PermissionNames.PlatformEntitiesSuspend, PermissionScope.Platform),
            (PermissionNames.PlatformEntitiesConfigure, PermissionScope.Platform),
            (PermissionNames.PlatformCrossEntityGrantManage, PermissionScope.Platform),
            (PermissionNames.PlatformAuditRead, PermissionScope.Platform),
            (PermissionNames.PlatformReportsCrossEntity, PermissionScope.Platform),
            (PermissionNames.PlatformUsersBreakGlass, PermissionScope.Platform),
            (PermissionNames.PlatformUsersInvite, PermissionScope.Platform),
            (PermissionNames.EntityUsersManage, PermissionScope.Entity),
            (PermissionNames.EntitySettingsManage, PermissionScope.Entity),
            (PermissionNames.EntitySupplierEligibilityManage, PermissionScope.Entity),
            (PermissionNames.EntityTendersCreate, PermissionScope.Entity),
            (PermissionNames.EntityTendersPublish, PermissionScope.Entity),
            (PermissionNames.EntityTendersManageCommittee, PermissionScope.Entity),
            (PermissionNames.EntityBidsOpen, PermissionScope.Entity),
            (PermissionNames.EntityEvaluationSubmit, PermissionScope.Entity),
            (PermissionNames.EntityScoringRunOfficial, PermissionScope.Entity),
            (PermissionNames.EntityAwardsDecide, PermissionScope.Entity),
            (PermissionNames.EntityAuditRead, PermissionScope.Entity),
            (PermissionNames.TenderUpdate, PermissionScope.Tender),
            (PermissionNames.TenderViewInternal, PermissionScope.Tender),
            (PermissionNames.TenderDocumentsManage, PermissionScope.Tender),
            (PermissionNames.CommitteeBidsViewOpened, PermissionScope.Committee),
            (PermissionNames.CommitteeBidsViewTechnical, PermissionScope.Committee),
            (PermissionNames.CommitteeBidsViewFinancial, PermissionScope.Committee),
            (PermissionNames.CommitteeEvaluationRecord, PermissionScope.Committee),
            (PermissionNames.SupplierOrgManage, PermissionScope.SupplierOrganization),
            (PermissionNames.SupplierUsersManage, PermissionScope.SupplierOrganization),
            (PermissionNames.SupplierTendersViewPublished, PermissionScope.SupplierOrganization),
            (PermissionNames.SupplierBidsSubmit, PermissionScope.SupplierOrganization),
            (PermissionNames.SupplierBidsViewOwn, PermissionScope.SupplierOrganization),
            (PermissionNames.SupplierBidsWithdraw, PermissionScope.SupplierOrganization),
        ];

        return rows.Select(row => new PermissionSeed(RbacIds.For("permission:" + row.Name), row.Name, row.Scope)).ToArray();
    }

    private static RoleSeed Role(string name, RoleAssignmentKind kinds, IReadOnlyList<string> permissions) =>
        new(RbacIds.For("role:" + name), name, kinds, permissions);
}
