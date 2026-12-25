using EProcurement.Application.Rbac;
using EProcurement.Domain.Membership;
using EProcurement.Domain.Rbac;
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
        var memberships = db.SupplierMemberships.AsNoTracking().Where(membership => membership.UserId == userId
            && membership.SupplierId == supplierId && membership.Status == MembershipStatus.Active);
        var assigned = await (
                from membership in memberships
                join assignment in db.SupplierMembershipRoles.AsNoTracking() on membership.Id equals assignment.SupplierMembershipId
                join link in db.RolePermissions.AsNoTracking() on assignment.RoleDefinitionId equals link.RoleDefinitionId
                join permission in db.PermissionDefinitions.AsNoTracking() on link.PermissionDefinitionId equals permission.Id
                select new AssignedPermission(permission.Name, permission.RequiredScope))
            .ToListAsync(cancellationToken);

        if (await memberships.AnyAsync(membership => membership.CanManageUsers, cancellationToken))
            assigned.Add(new AssignedPermission(PermissionNames.SupplierUsersManage, PermissionScope.SupplierOrganization));

        return assigned;
    }

    public async Task<IReadOnlyList<AssignedPermission>> GetTenderRoleAssignmentsAsync(
        Guid userId,
        Guid governmentEntityId,
        Guid tenderId,
        CancellationToken cancellationToken = default)
    {
        return await QueryTenderPermissions(db, userId, governmentEntityId)
            .Where(permission => permission.TenderId == tenderId)
            .Select(permission => new AssignedPermission(permission.Name, permission.Scope))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    internal static IQueryable<TenderPermission> QueryTenderPermissions(ApplicationDbContext db, Guid userId, Guid governmentEntityId) =>
        from assignment in db.TenderRoleAssignments.AsNoTracking()
        join membership in db.EntityMemberships.AsNoTracking() on assignment.EntityMembershipId equals membership.Id
        join role in db.RoleDefinitions.AsNoTracking() on assignment.RoleDefinitionId equals role.Id
        join link in db.RolePermissions.AsNoTracking() on role.Id equals link.RoleDefinitionId
        join permission in db.PermissionDefinitions.AsNoTracking() on link.PermissionDefinitionId equals permission.Id
        where assignment.GovernmentEntityId == governmentEntityId
            && membership.UserId == userId
            && membership.Status == MembershipStatus.Active
            && (role.AllowedAssignmentKinds & RoleAssignmentKind.TenderRoleAssignment) != RoleAssignmentKind.None
        select new TenderPermission { TenderId = assignment.TenderId, Name = permission.Name, Scope = permission.RequiredScope };

    internal sealed class TenderPermission
    {
        public Guid TenderId { get; init; }
        public required string Name { get; init; }
        public PermissionScope Scope { get; init; }
    }
}
