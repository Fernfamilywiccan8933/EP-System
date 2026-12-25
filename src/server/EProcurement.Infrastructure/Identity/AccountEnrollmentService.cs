using System.Text.Json;
using EProcurement.Application.Auditing;
using EProcurement.Application.Auth;
using EProcurement.Application.Common;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenancy;
using EProcurement.Domain.Membership;
using EProcurement.Domain.Rbac;
using EProcurement.Domain.Suppliers;
using EProcurement.Domain.Tenancy;
using EProcurement.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EProcurement.Infrastructure.Identity;

public sealed class AccountEnrollmentService(
    ApplicationDbContext db, UserManager<ApplicationUser> users, IPermissionEvaluator permissions,
    IRequestContext context, IUnitOfWork unitOfWork, IAuditService audit, TimeProvider clock) : IAccountEnrollment
{
    public async Task<EnrollmentOptions> GetOptionsAsync(CancellationToken cancellationToken)
    {
        var entities = await db.GovernmentEntities.Where(entity => entity.Status == GovernmentEntityStatus.Active)
            .OrderBy(entity => entity.Code)
            .Select(entity => new EnrollmentOrganization(entity.Id, entity.Code, entity.NameEn, entity.NameAr))
            .ToListAsync(cancellationToken);
        var suppliers = await db.Suppliers.OrderBy(supplier => supplier.Code)
            .Select(supplier => new EnrollmentOrganization(supplier.Id, supplier.Code, supplier.LegalName, supplier.LegalNameAr))
            .ToListAsync(cancellationToken);
        return new EnrollmentOptions(entities, suppliers);
    }

    public async Task<EnrollmentOrganization> CreateSupplierAsync(CreateSupplierOrganizationRequest request, CancellationToken cancellationToken)
    {
        var actor = RequireActor();
        var code = request.Code.Trim().ToUpperInvariant();
        var name = request.NameEn.Trim();
        if (code.Length == 0 || name.Length == 0) throw new AppException(400, ErrorCodes.Validation, "Code and name are required.");

        var supplier = new Supplier
        {
            Id = Guid.NewGuid(), Code = code, LegalName = name,
            LegalNameAr = string.IsNullOrWhiteSpace(request.NameAr) ? null : request.NameAr.Trim(),
            CreatedAtUtc = clock.GetUtcNow(),
        };
        await unitOfWork.BeginPlatformTransactionAsync(cancellationToken);
        try
        {
            db.Suppliers.Add(supplier);
            StageAudit(AuditActions.Platform.SupplierCreated, nameof(Supplier), supplier.Id, actor);
            await db.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
               { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_Suppliers_Code" })
        {
            await unitOfWork.RollbackAsync(CancellationToken.None);
            throw new AppException(409, ErrorCodes.Conflict, "A supplier with this code already exists.");
        }
        catch
        {
            await unitOfWork.RollbackAsync(CancellationToken.None);
            throw;
        }

        return new EnrollmentOrganization(supplier.Id, supplier.Code, supplier.LegalName, supplier.LegalNameAr);
    }

    public async Task<AccountInvitation> IssueAsync(InviteAccountRequest request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(request.Role) && !RbacCatalog.Roles.Any(role => role.Name == request.Role))
            throw new AppException(400, ErrorCodes.Validation, "Select a current role.");

        var invitation = new AccountInvitation(Guid.NewGuid(), RequireActor(), request.Email.Trim(),
            request.Kind, request.OrganizationId, request.Role, request.CanManageSupplierUsers);
        _ = await ResolveRoleAsync(invitation, cancellationToken);
        if (await users.FindByEmailAsync(invitation.Email) is not null) throw AccountExists();

        await unitOfWork.BeginPlatformTransactionAsync(cancellationToken);
        try
        {
            StageAudit(AuditActions.Platform.AccountInvited, nameof(AccountInvitation), invitation.Id, invitation.IssuerId,
                JsonSerializer.Serialize(new { invitedEmail = invitation.Email }));
            await db.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitAsync(cancellationToken);
        }
        catch
        {
            await unitOfWork.RollbackAsync(CancellationToken.None);
            throw;
        }

        return invitation;
    }

    public async Task<AccountInvitation> IssueSupplierInvitationAsync(Guid supplierId, string email, CancellationToken cancellationToken)
    {
        unitOfWork.EnsureSupplierTransaction();
        var invitation = new AccountInvitation(Guid.NewGuid(), RequireActor(), email.Trim(), "supplier", supplierId,
            RoleNames.SupplierRepresentative, IssuedBySupplier: true);
        _ = await ResolveRoleAsync(invitation, cancellationToken);
        if (await users.FindByEmailAsync(invitation.Email) is not null) throw AccountExists();

        StageAudit(AuditActions.Supplier.AccountInvited, nameof(AccountInvitation), invitation.Id, invitation.IssuerId,
            JsonSerializer.Serialize(new { invitedEmail = invitation.Email, supplierId }));
        await db.SaveChangesAsync(cancellationToken);
        return invitation;
    }

    public async Task EnrollAsync(AccountInvitation invitation, string password, CancellationToken cancellationToken)
    {
        var issuer = await users.FindByIdAsync(invitation.IssuerId.ToString("D"));
        var permission = invitation.IssuedBySupplier ? PermissionNames.SupplierUsersManage : PermissionNames.PlatformUsersInvite;
        var supplierScope = invitation.IssuedBySupplier ? (Guid?)invitation.OrganizationId : null;
        if (issuer is null || issuer.IsDisabled
            || !await permissions.HasPermissionAsync(issuer.Id, permission, null, supplierScope, null, null, cancellationToken))
        {
            throw new AppException(400, ErrorCodes.InvitationInvalid, "This invitation is invalid or expired.");
        }

        if (invitation.Kind == "entity")
            await unitOfWork.BeginEntityTransactionAsync(invitation.OrganizationId, cancellationToken);
        else
            await unitOfWork.BeginSupplierTransactionAsync(invitation.OrganizationId, cancellationToken);

        try
        {
            var role = await ResolveRoleAsync(invitation, cancellationToken);
            if (await users.FindByEmailAsync(invitation.Email) is not null) throw AccountExists();
            var newUser = new ApplicationUser
            {
                Id = Guid.NewGuid(), UserName = invitation.Email, Email = invitation.Email, EmailConfirmed = true,
            };
            var created = await users.CreateAsync(newUser, password);
            if (!created.Succeeded)
            {
                if (created.Errors.Any(error => error.Code is "DuplicateEmail" or "DuplicateUserName")) throw AccountExists();
                throw new AppException(400, ErrorCodes.InvitationPassword, "Use at least eight characters, with an uppercase letter, a lowercase letter, and a digit.");
            }

            AssignMembership(invitation, role?.Id, newUser.Id);
            await db.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
               { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "UserNameIndex" })
        {
            await unitOfWork.RollbackAsync(CancellationToken.None);
            throw AccountExists();
        }
        catch
        {
            await unitOfWork.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task SetSupplierUserManagementAsync(Guid supplierId, SetSupplierUserManagementRequest request,
        CancellationToken cancellationToken)
    {
        var actor = RequireActor();
        await unitOfWork.BeginPlatformTransactionAsync(cancellationToken);
        try
        {
            var user = await users.FindByEmailAsync(request.Email.Trim());
            if (user is null || user.IsDisabled)
                throw new AppException(404, ErrorCodes.NotFound, "No active supplier member has that email.");

            var changed = await db.SupplierMemberships
                .Where(member => member.SupplierId == supplierId && member.UserId == user.Id && member.Status == MembershipStatus.Active)
                .ExecuteUpdateAsync(setters => setters.SetProperty(member => member.CanManageUsers, request.Enabled), cancellationToken);
            if (changed == 0)
                throw new AppException(404, ErrorCodes.NotFound, "No active supplier member has that email.");

            StageAudit(AuditActions.Platform.SupplierUserManagementChanged, nameof(Supplier), supplierId, actor,
                JsonSerializer.Serialize(new { userId = user.Id, request.Enabled }));
            await db.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitAsync(cancellationToken);
        }
        catch
        {
            await unitOfWork.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private void AssignMembership(AccountInvitation invitation, Guid? roleId, Guid userId)
    {
        var membershipId = Guid.NewGuid();
        if (invitation.Kind == "entity")
        {
            db.EntityMemberships.Add(new EntityMembership
            {
                Id = membershipId, GovernmentEntityId = invitation.OrganizationId, UserId = userId,
                Status = MembershipStatus.Active, CreatedAtUtc = clock.GetUtcNow(),
            });
            if (roleId is { } entityRoleId)
                db.EntityMembershipRoles.Add(new EntityMembershipRole
                {
                    Id = Guid.NewGuid(), EntityMembershipId = membershipId,
                    GovernmentEntityId = invitation.OrganizationId, RoleDefinitionId = entityRoleId,
                });
            return;
        }

        db.SupplierMemberships.Add(new SupplierMembership
        {
            Id = membershipId, SupplierId = invitation.OrganizationId, UserId = userId,
            Status = MembershipStatus.Active, CreatedAtUtc = clock.GetUtcNow(),
            CanManageUsers = invitation.CanManageSupplierUsers || invitation.Role == "SupplierOrgAdmin",
        });
        db.SupplierMembershipRoles.Add(new SupplierMembershipRole
        {
            Id = Guid.NewGuid(), SupplierMembershipId = membershipId, RoleDefinitionId = roleId!.Value,
        });
    }

    private async Task<RoleDefinition?> ResolveRoleAsync(AccountInvitation invitation, CancellationToken cancellationToken)
    {
        var assignmentKind = invitation.Kind switch
        {
            "entity" => RoleAssignmentKind.EntityMembershipRole,
            "supplier" => RoleAssignmentKind.SupplierMembershipRole,
            _ => throw new AppException(400, ErrorCodes.Validation, "Select a government entity or supplier."),
        };
        if (invitation.CanManageSupplierUsers && invitation.Kind != "supplier")
            throw new AppException(400, ErrorCodes.Validation, "User management applies only to supplier memberships.");

        // Outstanding signed invitations retain their equivalent role during the deployment.
        var roleName = invitation.Role switch
        {
            "SupplierOrgAdmin" or "SupplierUser" => RoleNames.SupplierRepresentative,
            "TenderCreator" => RoleNames.ProcurementOfficer,
            "ScoringOfficer" or "AwardApprover" => RoleNames.AwardOfficer,
            _ => invitation.Role,
        };
        RoleDefinition? role = null;
        if (invitation.Kind == "supplier" || !string.IsNullOrEmpty(roleName))
        {
            role = await db.RoleDefinitions.SingleOrDefaultAsync(item => item.Name == roleName, cancellationToken);
            if (role is null || !RoleAssignmentRules.Allows(role.AllowedAssignmentKinds, assignmentKind))
                throw new AppException(400, ErrorCodes.Validation, "Select a role for the chosen organization type.");
        }

        var exists = invitation.Kind == "entity"
            ? await db.GovernmentEntities.AnyAsync(entity => entity.Id == invitation.OrganizationId
                && entity.Status == GovernmentEntityStatus.Active, cancellationToken)
            : await db.Suppliers.AnyAsync(supplier => supplier.Id == invitation.OrganizationId, cancellationToken);
        if (!exists) throw new AppException(404, ErrorCodes.NotFound, "Resource was not found.");
        return role;
    }

    private Guid RequireActor() => context.UserId ??
        throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");

    private void StageAudit(string action, string resource, Guid id, Guid actor, string? metadata = null) =>
        audit.Stage(new AuditEntry(action, resource, id.ToString("D"), actor, null, metadata, context.IpAddress, context.CorrelationId));

    private static AppException AccountExists() => new(409, ErrorCodes.InvitationAccountExists,
        "An account for this email already exists. Add its membership from the organization workspace.");
}
