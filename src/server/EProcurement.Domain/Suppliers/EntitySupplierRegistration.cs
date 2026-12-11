using EProcurement.Domain.Tenancy;

namespace EProcurement.Domain.Suppliers;

public sealed class EntitySupplierRegistration : ITenantEntity
{
    public Guid GovernmentEntityId { get; init; }
    public Guid SupplierId { get; init; }
    public bool IsActive { get; set; }
    public DateTimeOffset? ValidUntilUtc { get; set; }
}
