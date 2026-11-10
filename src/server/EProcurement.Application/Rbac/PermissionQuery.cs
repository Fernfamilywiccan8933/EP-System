namespace EProcurement.Application.Rbac;

public sealed record PermissionQuery(
    Guid UserId,
    Guid? GovernmentEntityId,
    Guid? SupplierOrganizationId);
