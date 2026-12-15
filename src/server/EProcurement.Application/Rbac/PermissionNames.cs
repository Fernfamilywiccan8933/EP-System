namespace EProcurement.Application.Rbac;

public static class PermissionNames
{
    public const string PlatformEntitiesCreate = "platform.entities.create";
    public const string PlatformEntitiesSuspend = "platform.entities.suspend";
    public const string PlatformEntitiesConfigure = "platform.entities.configure";
    public const string PlatformCrossEntityGrantManage = "platform.cross_entity_grant.manage";
    public const string PlatformAuditRead = "platform.audit.read";
    public const string PlatformReportsCrossEntity = "platform.reports.cross_entity";
    public const string PlatformUsersInvite = "platform.users.invite";
    public const string PlatformUsersBreakGlass = "platform.users.break_glass";

    public const string EntityUsersManage = "entity.users.manage";
    public const string EntitySettingsManage = "entity.settings.manage";
    public const string EntitySupplierEligibilityManage = "entity.supplier.eligibility.manage";
    public const string EntityTendersCreate = "entity.tenders.create";
    public const string EntityTendersPublish = "entity.tenders.publish";
    public const string EntityTendersManageCommittee = "entity.tenders.manage_committee";
    public const string EntityBidsOpen = "entity.bids.open";
    public const string EntityEvaluationSubmit = "entity.evaluation.submit";
    public const string EntityScoringRunOfficial = "entity.scoring.run_official";
    public const string EntityAwardsDecide = "entity.awards.decide";
    public const string EntityAuditRead = "entity.audit.read";

    public const string TenderUpdate = "tender.update";
    public const string TenderViewInternal = "tender.view_internal";
    public const string TenderDocumentsManage = "tender.documents.manage";

    public const string CommitteeBidsViewOpened = "committee.bids.view_opened";
    public const string CommitteeBidsViewTechnical = "committee.bids.view_technical";
    public const string CommitteeBidsViewFinancial = "committee.bids.view_financial";
    public const string CommitteeEvaluationRecord = "committee.evaluation.record";

    public const string SupplierOrgManage = "supplier.org.manage";
    public const string SupplierUsersManage = "supplier.users.manage";
    public const string SupplierTendersViewPublished = "supplier.tenders.view_published";
    public const string SupplierBidsSubmit = "supplier.bids.submit";
    public const string SupplierBidsViewOwn = "supplier.bids.view_own";
    public const string SupplierBidsWithdraw = "supplier.bids.withdraw";

    public static IReadOnlyList<string> All { get; } =
    [
        PlatformEntitiesCreate,
        PlatformEntitiesSuspend,
        PlatformEntitiesConfigure,
        PlatformCrossEntityGrantManage,
        PlatformAuditRead,
        PlatformReportsCrossEntity,
        PlatformUsersBreakGlass,
        PlatformUsersInvite,
        EntityUsersManage,
        EntitySettingsManage,
        EntitySupplierEligibilityManage,
        EntityTendersCreate,
        EntityTendersPublish,
        EntityTendersManageCommittee,
        EntityBidsOpen,
        EntityEvaluationSubmit,
        EntityScoringRunOfficial,
        EntityAwardsDecide,
        EntityAuditRead,
        TenderUpdate,
        TenderViewInternal,
        TenderDocumentsManage,
        CommitteeBidsViewOpened,
        CommitteeBidsViewTechnical,
        CommitteeBidsViewFinancial,
        CommitteeEvaluationRecord,
        SupplierOrgManage,
        SupplierUsersManage,
        SupplierTendersViewPublished,
        SupplierBidsSubmit,
        SupplierBidsViewOwn,
        SupplierBidsWithdraw,
    ];
}
