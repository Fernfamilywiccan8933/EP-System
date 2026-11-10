namespace EProcurement.Application.Tenancy;

public interface ITenantContext
{
    Guid? GovernmentEntityId { get; }

    Guid? SupplierOrganizationId { get; }

    Guid? UserId { get; }

    bool PlatformAccess { get; }

    void SetEntity(Guid governmentEntityId);

    void SetSupplier(Guid supplierOrganizationId);

    void SetUser(Guid userId);

    void SetPlatformAccess(bool enabled);

    void Clear();
}
