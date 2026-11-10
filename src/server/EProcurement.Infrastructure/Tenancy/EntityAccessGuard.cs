using EProcurement.Application.Tenancy;
using EProcurement.Domain.Membership;
using EProcurement.Domain.Tenancy;
using EProcurement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EProcurement.Infrastructure.Tenancy;

public sealed class EntityAccessGuard(ApplicationDbContext db) : IEntityAccessGuard
{
    public async Task<bool> CanAccessAsync(Guid userId, Guid governmentEntityId, CancellationToken cancellationToken = default)
    {
        var entity = await db.GovernmentEntities
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == governmentEntityId, cancellationToken)
            .ConfigureAwait(false);
        if (entity is null || entity.Status != GovernmentEntityStatus.Active)
        {
            return false;
        }

        return await db.EntityMemberships
            .AsNoTracking()
            .AnyAsync(
                membership => membership.UserId == userId
                    && membership.GovernmentEntityId == governmentEntityId
                    && membership.Status == MembershipStatus.Active,
                cancellationToken)
            .ConfigureAwait(false);
    }
}
