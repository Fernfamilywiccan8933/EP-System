namespace EProcurement.Domain.Rbac;

/// <summary>
/// The five permission enforcement scopes from PROJECT_PLAN §4.1.
/// </summary>
public enum PermissionScope
{
    Platform = 1,
    Entity = 2,
    Tender = 3,
    Committee = 4,
    SupplierOrganization = 5,
}
