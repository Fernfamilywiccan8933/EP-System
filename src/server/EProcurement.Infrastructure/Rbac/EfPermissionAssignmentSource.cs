using EProcurement.Application.Rbac;
using EProcurement.Domain.Membership;
using EProcurement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EProcurement.Infrastructure.Rbac;

public sealed class EfPermissionAssignmentSource(ApplicationDbContext db) : IPermissionAssignmentSource
{
    public async Task<IReadOnlyList<AssignedPermission>> GetPlatformAssignmentsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await (
                from assignment in db.PlatformUserRoles.AsNoTracking()
                join link in db.RolePermissions.AsNoTracking() on assignment.RoleDefinitionId equals link.RoleDefinitionId
                join permission in db.PermissionDefinitions.AsNoTracking() on link.PermissionDefinitionId equals permission.Id
                where assignment.UserId == userId
                select new AssignedPermission(permission.Name, permission.RequiredScope))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<AssignedPermission>> GetEntityRoleAssignmentsAsync(
        Guid userId,
        Guid governmentEntityId,
        CancellationToken cancellationToken = default)
    {
        return await (
                from membership in db.EntityMemberships.AsNoTracking()
                join assignment in db.EntityMembershipRoles.AsNoTracking() on membership.Id equals assignment.EntityMembershipId
                join link in db.RolePermissions.AsNoTracking() on assignment.RoleDefinitionId equals link.RoleDefinitionId
                join permission in db.PermissionDefinitions.AsNoTracking() on link.PermissionDefinitionId equals permission.Id
                where membership.UserId == userId
                    && membership.GovernmentEntityId == governmentEntityId
                    && membership.Status == MembershipStatus.Active
                select new AssignedPermission(permission.Name, permission.RequiredScope))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<AssignedPermission>> GetSupplierRoleAssignmentsAsync(
        Guid userId,
        Guid supplierId,
        CancellationToken cancellationToken = default)
    {
        return await (
                from membership in db.SupplierMemberships.AsNoTracking()
                join assignment in db.SupplierMembershipRoles.AsNoTracking() on membership.Id equals assignment.SupplierMembershipId
                join link in db.RolePermissions.AsNoTracking() on assignment.RoleDefinitionId equals link.RoleDefinitionId
                join permission in db.PermissionDefinitions.AsNoTracking() on link.PermissionDefinitionId equals permission.Id
                where membership.UserId == userId
                    && membership.SupplierId == supplierId
                    && membership.Status == MembershipStatus.Active
                select new AssignedPermission(permission.Name, permission.RequiredScope))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
