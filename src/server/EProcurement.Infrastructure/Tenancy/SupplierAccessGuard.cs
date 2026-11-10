using EProcurement.Application.Tenancy;
using EProcurement.Domain.Membership;
using EProcurement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EProcurement.Infrastructure.Tenancy;

public sealed class SupplierAccessGuard(ApplicationDbContext db) : ISupplierAccessGuard
{
    public Task<bool> CanAccessAsync(Guid userId, Guid supplierOrganizationId, CancellationToken cancellationToken = default) =>
        db.SupplierMemberships
            .AsNoTracking()
            .AnyAsync(
                membership => membership.UserId == userId
                    && membership.SupplierId == supplierOrganizationId
                    && membership.Status == MembershipStatus.Active,
                cancellationToken);
}
