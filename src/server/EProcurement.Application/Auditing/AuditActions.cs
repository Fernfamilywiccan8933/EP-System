namespace EProcurement.Application.Auditing;

/// <summary>
/// Stable audit action codes. The RLS INSERT policy allowlists must contain every value.
/// </summary>
public static class AuditActions
{
    public static class Auth
    {
        public const string LoginSuccess = "auth.login.success";
        public const string LoginFailure = "auth.login.failure";
        public const string RefreshSuccess = "auth.refresh.success";
        public const string RefreshFailure = "auth.refresh.failure";
        public const string Logout = "auth.logout";
        public const string TokenReuseDetected = "auth.token_reuse_detected";
    }

    public static class Entity
    {
        public const string MembershipCreated = "entity.membership.created";
        public const string MembershipDeleted = "entity.membership.deleted";
        public const string MembershipRolesUpdated = "entity.membership.roles_updated";
        public const string MembershipReactivated = "entity.membership.reactivated";
        public const string SettingsUpdated = "entity.settings.updated";
        public const string UserRevoked = "entity.user.revoked";
        public const string TenderCreated = "entity.tender.created";
        public const string TenderUpdated = "entity.tender.updated";
        public const string TechnicalEvaluationRecorded = "entity.bid.technical_evaluated";
        public const string FinancialOpeningReleased = "entity.bid.financial_opened";
        public const string FinancialDocumentDownloaded = "entity.bid.financial_document_downloaded";
        public const string OfficialScoringCompleted = "entity.tender.official_scoring_completed";
        public const string TenderAwarded = "entity.tender.awarded";
        public const string FinancialEvaluationRecorded = "entity.bid.financial_evaluated";
        public const string CommitteeMemberAssigned = "entity.committee.member_assigned";
        public const string CommitteeMemberRemoved = "entity.committee.member_removed";
        public const string TechnicalOpeningReleased = "entity.bid.technical_opened";
        public const string TechnicalDocumentDownloaded = "entity.bid.technical_document_downloaded";
        public const string TenderPublished = "entity.tender.published";
    }

    public static class Platform
    {
        public const string AccountInvited = "platform.account.invited";
        public const string SupplierUserManagementChanged = "platform.supplier.user_management_changed";
        public const string SupplierCreated = "platform.supplier.created";
        public const string EntityCreated = "platform.entity.created";
        public const string EntitySuspended = "platform.entity.suspended";
        public const string EntityReactivated = "platform.entity.reactivated";
        public const string EntityUpdated = "platform.entity.updated";
        public const string CrossEntityGrantCreated = "platform.cross_entity_grant.created";
        public const string CrossEntityGrantRevoked = "platform.cross_entity_grant.revoked";
    }

    public static class Supplier
    {
        public const string MembershipCreated = "supplier.membership.created";
        public const string MembershipRevoked = "supplier.membership.revoked";
        public const string AccountInvited = "supplier.account.invited";
        public const string BidDocumentUploaded = "supplier.bid_document.uploaded";
        public const string BidDocumentDownloaded = "supplier.bid_document.downloaded";
    }

    public static IReadOnlyList<string> Authentication { get; } =
    [
        Auth.LoginSuccess,
        Auth.LoginFailure,
        Auth.RefreshSuccess,
        Auth.RefreshFailure,
        Auth.Logout,
        Auth.TokenReuseDetected,
    ];

    public static IReadOnlyList<string> EntityMutations { get; } =
    [
        Entity.MembershipCreated,
        Entity.MembershipDeleted,
        Entity.MembershipRolesUpdated,
        Entity.MembershipReactivated,
        Entity.SettingsUpdated,
        Entity.UserRevoked,
        Entity.TenderCreated,
        Entity.TenderUpdated,
        Entity.TenderPublished,
        Entity.TechnicalEvaluationRecorded,
        Entity.FinancialOpeningReleased,
        Entity.FinancialDocumentDownloaded,
        Entity.FinancialEvaluationRecorded,
        Entity.OfficialScoringCompleted,
        Entity.TenderAwarded,
        Entity.CommitteeMemberAssigned,
        Entity.CommitteeMemberRemoved,
        Entity.TechnicalOpeningReleased,
        Entity.TechnicalDocumentDownloaded,
    ];

    public static IReadOnlyList<string> PlatformMutations { get; } =
    [
        Platform.EntityCreated,
        Platform.AccountInvited,
        Platform.SupplierCreated,
        Platform.SupplierUserManagementChanged,
        Platform.EntitySuspended,
        Platform.EntityReactivated,
        Platform.EntityUpdated,
        Platform.CrossEntityGrantCreated,
        Platform.CrossEntityGrantRevoked,
    ];

    public static IReadOnlyList<string> SupplierMutations { get; } =
    [
        Supplier.MembershipCreated,
        Supplier.MembershipRevoked,
        Supplier.AccountInvited,
        Supplier.BidDocumentUploaded,
        Supplier.BidDocumentDownloaded,
    ];

    public static IReadOnlyList<string> All { get; } =
        Authentication.Concat(EntityMutations).Concat(PlatformMutations).Concat(SupplierMutations).ToArray();
}
