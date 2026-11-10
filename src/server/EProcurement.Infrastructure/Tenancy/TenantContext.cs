using EProcurement.Application.Tenancy;

namespace EProcurement.Infrastructure.Tenancy;

public sealed class TenantContext : ITenantContext
{
    public Guid? GovernmentEntityId { get; private set; }

    public Guid? SupplierOrganizationId { get; private set; }

    public Guid? UserId { get; private set; }

    public bool PlatformAccess { get; private set; }

    public void SetEntity(Guid governmentEntityId)
    {
        GovernmentEntityId = governmentEntityId;
        SupplierOrganizationId = null;
    }

    public void SetSupplier(Guid supplierOrganizationId)
    {
        SupplierOrganizationId = supplierOrganizationId;
        GovernmentEntityId = null;
    }

    public void SetUser(Guid userId) => UserId = userId;

    public void SetPlatformAccess(bool enabled) => PlatformAccess = enabled;

    public void Clear()
    {
        GovernmentEntityId = null;
        SupplierOrganizationId = null;
        UserId = null;
        PlatformAccess = false;
    }
}
