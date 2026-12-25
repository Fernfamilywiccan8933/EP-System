using EProcurement.Application.Auditing;
using EProcurement.Application.Common;
using EProcurement.Application.Entities;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenancy;
using EProcurement.Domain.Membership;
using EProcurement.Domain.Rbac;
using EProcurement.Infrastructure.Auth;
using EProcurement.Infrastructure.Data;
using EProcurement.Infrastructure.Identity;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EProcurement.Infrastructure.Entities;

public sealed class EntityMembershipService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> users,
    IUnitOfWork unitOfWork,
    IAuditService audit,
    IRequestContext request,
    IPermissionEvaluator permissions,
    IValidator<CreateEntityMembershipRequest> createValidator,
    IValidator<UpdateEntityMembershipRolesRequest> updateValidator) : IEntityMembershipService
{
    public async Task<IReadOnlyList<EntityMembershipResponse>> ListAsync(
        Guid governmentEntityId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        unitOfWork.EnsureEntityTransaction();
        var (normalizedPage, normalizedSize) = Normalize(page, pageSize);
        var memberships = await db.EntityMemberships
            .AsNoTracking()
            .Where(membership => membership.GovernmentEntityId == governmentEntityId)
            .OrderByDescending(membership => membership.CreatedAtUtc)
            .Skip((normalizedPage - 1) * normalizedSize)
            .Take(normalizedSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return await MapManyAsync(memberships, cancellationToken).ConfigureAwait(false);
    }

    public async Task<EntityMembershipResponse> CreateAsync(
        Guid governmentEntityId,
        CreateEntityMembershipRequest requestModel,
        CancellationToken cancellationToken = default)
    {
        await AuthService.EnsureValidAsync(createValidator, requestModel, cancellationToken).ConfigureAwait(false);
        unitOfWork.EnsureEntityTransaction();
        var actorId = RequireActor();
        var user = await users.FindByEmailAsync(requestModel.Email.Trim()).ConfigureAwait(false);
        if (user is null || user.IsDisabled)
        {
            throw new AppException(404, ErrorCodes.NotFound, "Resource was not found.");
        }

        var existing = await db.EntityMemberships
            .AnyAsync(
                membership => membership.UserId == user.Id
                    && membership.GovernmentEntityId == governmentEntityId
                    && membership.Status == MembershipStatus.Active,
                cancellationToken)
            .ConfigureAwait(false);
        if (existing)
        {
            throw new AppException(409, ErrorCodes.Conflict, "A conflicting record already exists.");
        }

        var roles = await ResolveRolesAsync(governmentEntityId, requestModel.Roles, cancellationToken).ConfigureAwait(false);
        var membership = new EntityMembership
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            GovernmentEntityId = governmentEntityId,
            Status = MembershipStatus.Active,
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };
        db.EntityMemberships.Add(membership);
        AddRoles(membership, roles);
        audit.Stage(new AuditEntry(
            AuditActions.Entity.MembershipCreated,
            "EntityMembership",
            membership.Id.ToString("D"),
            actorId,
            governmentEntityId,
            null,
            request.IpAddress,
            request.CorrelationId));
        await SaveAsync(cancellationToken).ConfigureAwait(false);
        return await MapOneAsync(membership, cancellationToken).ConfigureAwait(false);
    }

    public async Task RevokeAsync(Guid governmentEntityId, Guid membershipId, CancellationToken cancellationToken = default)
    {
        unitOfWork.EnsureEntityTransaction();
        var actorId = RequireActor();
        var membership = await db.EntityMemberships
            .SingleOrDefaultAsync(
                item => item.Id == membershipId && item.GovernmentEntityId == governmentEntityId && item.Status == MembershipStatus.Active,
                cancellationToken)
            .ConfigureAwait(false);
        if (membership is null)
        {
            throw new AppException(404, ErrorCodes.NotFound, "Resource was not found.");
        }

        membership.Status = MembershipStatus.Revoked;
        var roles = await db.EntityMembershipRoles
            .Where(role => role.EntityMembershipId == membership.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        db.EntityMembershipRoles.RemoveRange(roles);
        audit.Stage(new AuditEntry(
            AuditActions.Entity.UserRevoked,
            "EntityMembership",
            membership.Id.ToString("D"),
            actorId,
            governmentEntityId,
            null,
            request.IpAddress,
            request.CorrelationId));
        await SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<EntityMembershipResponse> ReplaceRolesAsync(
        Guid governmentEntityId,
        Guid membershipId,
        UpdateEntityMembershipRolesRequest requestModel,
        CancellationToken cancellationToken = default)
    {
        await AuthService.EnsureValidAsync(updateValidator, requestModel, cancellationToken).ConfigureAwait(false);
        unitOfWork.EnsureEntityTransaction();
        var actorId = RequireActor();
        var membership = await db.EntityMemberships
            .SingleOrDefaultAsync(
                item => item.Id == membershipId && item.GovernmentEntityId == governmentEntityId && item.Status == MembershipStatus.Active,
                cancellationToken)
            .ConfigureAwait(false);
        if (membership is null)
        {
            throw new AppException(404, ErrorCodes.NotFound, "Resource was not found.");
        }

        var roles = await ResolveRolesAsync(governmentEntityId, requestModel.Roles, cancellationToken).ConfigureAwait(false);
        var current = await db.EntityMembershipRoles
            .Where(role => role.EntityMembershipId == membership.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        db.EntityMembershipRoles.RemoveRange(current);
        AddRoles(membership, roles);
        audit.Stage(new AuditEntry(
            AuditActions.Entity.MembershipRolesUpdated,
            "EntityMembership",
            membership.Id.ToString("D"),
            actorId,
            governmentEntityId,
            null,
            request.IpAddress,
            request.CorrelationId));
        await SaveAsync(cancellationToken).ConfigureAwait(false);
        return await MapOneAsync(membership, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<RoleDefinition>> ResolveRolesAsync(
        Guid governmentEntityId,
        IReadOnlyList<string>? names,
        CancellationToken cancellationToken)
    {
        var distinct = (names ?? [])
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (distinct.Length == 0)
        {
            return [];
        }

        var roles = await db.RoleDefinitions
            .Where(role => distinct.Contains(role.Name))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        if (roles.Count != distinct.Length)
        {
            throw new AppException(400, ErrorCodes.Validation, "One or more roles are unknown.");
        }

        var actorId = RequireActor();
        var actorPermissions = await permissions
            .GetEffectivePermissionsAsync(new PermissionQuery(actorId, governmentEntityId, null), cancellationToken)
            .ConfigureAwait(false);
        var platformExempt = await permissions
            .HasPermissionAsync(actorId, PermissionNames.PlatformEntitiesCreate, null, null, null, null, cancellationToken)
            .ConfigureAwait(false);

        foreach (var role in roles)
        {
            if (!RoleAssignmentRules.Allows(role.AllowedAssignmentKinds, RoleAssignmentKind.EntityMembershipRole))
            {
                throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
            }

            if (platformExempt || (actorPermissions.Contains(PermissionNames.EntityUsersManage)
                && role.Name is RoleNames.ProcurementOfficer or RoleNames.BidOpeningOfficer or RoleNames.AwardOfficer))
            {
                continue;
            }

            var rolePermissions = await (
                    from link in db.RolePermissions.AsNoTracking()
                    join permission in db.PermissionDefinitions.AsNoTracking() on link.PermissionDefinitionId equals permission.Id
                    where link.RoleDefinitionId == role.Id
                    select new AssignedPermission(permission.Name, permission.RequiredScope))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            if (!RoleAssignmentRules.EntityActorMayAssign(actorPermissions, rolePermissions))
            {
                throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
            }
        }

        return roles;
    }

    private void AddRoles(EntityMembership membership, IReadOnlyList<RoleDefinition> roles)
    {
        foreach (var role in roles)
        {
            db.EntityMembershipRoles.Add(new EntityMembershipRole
            {
                Id = Guid.NewGuid(),
                EntityMembershipId = membership.Id,
                RoleDefinitionId = role.Id,
                GovernmentEntityId = membership.GovernmentEntityId,
            });
        }
    }

    private async Task<EntityMembershipResponse> MapOneAsync(EntityMembership membership, CancellationToken cancellationToken)
    {
        var mapped = await MapManyAsync([membership], cancellationToken).ConfigureAwait(false);
        return mapped[0];
    }

    private async Task<IReadOnlyList<EntityMembershipResponse>> MapManyAsync(
        IReadOnlyList<EntityMembership> memberships,
        CancellationToken cancellationToken)
    {
        if (memberships.Count == 0)
        {
            return [];
        }

        var membershipIds = memberships.Select(membership => membership.Id).ToArray();
        var userIds = memberships.Select(membership => membership.UserId).Distinct().ToArray();
        var roleRows = await (
                from assignment in db.EntityMembershipRoles.AsNoTracking()
                join role in db.RoleDefinitions.AsNoTracking() on assignment.RoleDefinitionId equals role.Id
                where membershipIds.Contains(assignment.EntityMembershipId)
                select new { assignment.EntityMembershipId, role.Name })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var emails = await db.Users
            .AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .Select(user => new { user.Id, user.Email })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var emailById = emails.ToDictionary(user => user.Id, user => user.Email ?? string.Empty);
        var rolesByMembership = roleRows
            .GroupBy(row => row.EntityMembershipId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<string>)group.Select(row => row.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray());

        return memberships.Select(membership => new EntityMembershipResponse(
            membership.Id,
            membership.UserId,
            emailById.GetValueOrDefault(membership.UserId, string.Empty),
            membership.Status.ToString(),
            rolesByMembership.GetValueOrDefault(membership.Id) ?? [],
            membership.CreatedAtUtc)).ToArray();
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
               { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ActiveOrganizationMemberships_pkey" })
        {
            throw new AppException(409, ErrorCodes.OrganizationMembershipExists, "This account already belongs to an organization.");
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException postgres && postgres.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new AppException(409, ErrorCodes.Conflict, "A conflicting record already exists.");
        }
    }

    private Guid RequireActor() =>
        request.UserId ?? throw new AppException(401, ErrorCodes.Unauthorized, "Unauthorized.");

    private static (int Page, int PageSize) Normalize(int page, int pageSize) =>
        (page < 1 ? 1 : page, pageSize < 1 ? 50 : Math.Min(pageSize, 100));
}
