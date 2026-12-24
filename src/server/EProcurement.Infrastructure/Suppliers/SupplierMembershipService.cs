using System.Text.Json;
using EProcurement.Application.Auditing;
using EProcurement.Application.Common;
using EProcurement.Application.Rbac;
using EProcurement.Application.Suppliers;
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

namespace EProcurement.Infrastructure.Suppliers;

public sealed class SupplierMembershipService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> users,
    IUnitOfWork unitOfWork,
    IAuditService audit,
    IRequestContext request,
    IValidator<CreateSupplierMembershipRequest> createValidator) : ISupplierMembershipService
{
    public async Task<IReadOnlyList<SupplierMembershipResponse>> ListAsync(
        Guid supplierOrganizationId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        unitOfWork.EnsureSupplierTransaction();
        var (normalizedPage, normalizedSize) = Normalize(page, pageSize);
        var memberships = await db.SupplierMemberships
            .AsNoTracking()
            .Where(membership => membership.SupplierId == supplierOrganizationId)
            .OrderByDescending(membership => membership.CreatedAtUtc)
            .Skip((normalizedPage - 1) * normalizedSize)
            .Take(normalizedSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return await MapManyAsync(memberships, cancellationToken).ConfigureAwait(false);
    }

    public async Task<SupplierMembershipResponse> CreateAsync(
        Guid supplierOrganizationId,
        CreateSupplierMembershipRequest requestModel,
        CancellationToken cancellationToken = default)
    {
        await AuthService.EnsureValidAsync(createValidator, requestModel, cancellationToken).ConfigureAwait(false);
        unitOfWork.EnsureSupplierTransaction();
        var actorId = RequireActor();
        var user = await users.FindByEmailAsync(requestModel.Email.Trim()).ConfigureAwait(false);
        if (user is null || user.IsDisabled)
        {
            throw new AppException(404, ErrorCodes.NotFound, "Resource was not found.");
        }

        var existing = await db.SupplierMemberships
            .AnyAsync(
                membership => membership.UserId == user.Id
                    && membership.SupplierId == supplierOrganizationId
                    && membership.Status == MembershipStatus.Active,
                cancellationToken)
            .ConfigureAwait(false);
        if (existing)
        {
            throw new AppException(409, ErrorCodes.Conflict, "A conflicting record already exists.");
        }

        var roles = await ResolveRolesAsync(requestModel.Roles, cancellationToken).ConfigureAwait(false);
        var membership = new SupplierMembership
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            SupplierId = supplierOrganizationId,
            Status = MembershipStatus.Active,
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };
        db.SupplierMemberships.Add(membership);
        foreach (var role in roles)
        {
            db.SupplierMembershipRoles.Add(new SupplierMembershipRole
            {
                Id = Guid.NewGuid(),
                SupplierMembershipId = membership.Id,
                RoleDefinitionId = role.Id,
            });
        }

        var metadata = JsonSerializer.Serialize(new { supplierId = supplierOrganizationId.ToString("D") });
        audit.Stage(new AuditEntry(
            AuditActions.Supplier.MembershipCreated,
            "SupplierMembership",
            membership.Id.ToString("D"),
            actorId,
            null,
            metadata,
            request.IpAddress,
            request.CorrelationId));
        await SaveAsync(cancellationToken).ConfigureAwait(false);
        return await MapOneAsync(membership, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<RoleDefinition>> ResolveRolesAsync(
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

        foreach (var role in roles)
        {
            if (!RoleAssignmentRules.Allows(role.AllowedAssignmentKinds, RoleAssignmentKind.SupplierMembershipRole))
            {
                throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
            }

            var rolePermissions = await (
                    from link in db.RolePermissions.AsNoTracking()
                    join permission in db.PermissionDefinitions.AsNoTracking() on link.PermissionDefinitionId equals permission.Id
                    where link.RoleDefinitionId == role.Id
                    select new AssignedPermission(permission.Name, permission.RequiredScope))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            if (!RoleAssignmentRules.SupplierActorMayAssign(rolePermissions))
            {
                throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
            }
        }

        return roles;
    }

    private async Task<SupplierMembershipResponse> MapOneAsync(SupplierMembership membership, CancellationToken cancellationToken)
    {
        var mapped = await MapManyAsync([membership], cancellationToken).ConfigureAwait(false);
        return mapped[0];
    }

    private async Task<IReadOnlyList<SupplierMembershipResponse>> MapManyAsync(
        IReadOnlyList<SupplierMembership> memberships,
        CancellationToken cancellationToken)
    {
        if (memberships.Count == 0)
        {
            return [];
        }

        var membershipIds = memberships.Select(membership => membership.Id).ToArray();
        var userIds = memberships.Select(membership => membership.UserId).Distinct().ToArray();
        var roleRows = await (
                from assignment in db.SupplierMembershipRoles.AsNoTracking()
                join role in db.RoleDefinitions.AsNoTracking() on assignment.RoleDefinitionId equals role.Id
                where membershipIds.Contains(assignment.SupplierMembershipId)
                select new { assignment.SupplierMembershipId, role.Name })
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
            .GroupBy(row => row.SupplierMembershipId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<string>)group.Select(row => row.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray());

        return memberships.Select(membership => new SupplierMembershipResponse(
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
