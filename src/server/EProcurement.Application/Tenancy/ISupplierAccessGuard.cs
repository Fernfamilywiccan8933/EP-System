namespace EProcurement.Application.Tenancy;

public interface ISupplierAccessGuard
{
    Task<bool> CanAccessAsync(Guid userId, Guid supplierOrganizationId, CancellationToken cancellationToken = default);
}
