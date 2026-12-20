namespace EProcurement.Application.Rbac;

public static class RoleNames
{
    public const string PlatformAdministrator = "PlatformAdministrator";
    public const string EntityAdministrator = "EntityAdministrator";
    public const string ProcurementOfficer = "ProcurementOfficer";
    public const string TenderCreator = "TenderCreator";
    public const string BidOpeningOfficer = "BidOpeningOfficer";
    public const string FinancialReviewer = "FinancialReviewer";
    public const string ScoringOfficer = "ScoringOfficer";
    public const string AwardApprover = "AwardApprover";
    public const string CommitteeMember = "CommitteeMember";
    public const string CommitteeChair = "CommitteeChair";
    public const string SupplierOrgAdmin = "SupplierOrgAdmin";
    public const string SupplierUser = "SupplierUser";
    public const string AuthorizedAuditor = "AuthorizedAuditor";

    public static IReadOnlyList<string> All { get; } =
    [
        PlatformAdministrator,
        EntityAdministrator,
        ProcurementOfficer,
        TenderCreator,
        BidOpeningOfficer,
        FinancialReviewer,
        ScoringOfficer,
        AwardApprover,
        CommitteeMember,
        CommitteeChair,
        SupplierOrgAdmin,
        SupplierUser,
        AuthorizedAuditor,
    ];
}
