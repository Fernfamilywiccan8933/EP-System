using EProcurement.Application.Auditing;
using EProcurement.Application.Auth;
using EProcurement.Application.Common;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenancy;
using EProcurement.Domain.Membership;
using EProcurement.Domain.Tenancy;
using EProcurement.Infrastructure.Data;
using EProcurement.Infrastructure.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace EProcurement.Infrastructure.Auth;

public sealed class DiscoveryService(
    ApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IRequestContext request,
    IAccessTokenFactory tokens,
    IPermissionEvaluator permissions,
    IEntityAccessGuard accessGuard,
    IValidator<SelectEntityContextRequest> entityValidator,
    IValidator<SelectSupplierContextRequest> supplierValidator) : IDiscoveryService
{
    public async Task<IReadOnlyList<EntityMembershipSummaryResponse>> ListOwnEntityMembershipsAsync(
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUser();
        await unitOfWork.BeginBootstrapTransactionAsync(userId, cancellationToken).ConfigureAwait(false);
        try
        {
            var rows = await (
                    from membership in db.EntityMemberships.IgnoreQueryFilters().AsNoTracking()
                    join entity in db.GovernmentEntities.AsNoTracking() on membership.GovernmentEntityId equals entity.Id
                    where membership.UserId == userId
                    orderby entity.Code
                    select new EntityMembershipSummaryResponse(
                        membership.Id,
                        entity.Id,
                        entity.Code,
                        entity.NameEn,
                        entity.NameAr,
                        membership.Status.ToString()))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            return rows;
        }
        catch
        {
            await unitOfWork.RollbackAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    public async Task<IReadOnlyList<SupplierMembershipSummaryResponse>> ListOwnSupplierMembershipsAsync(
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUser();
        var rows = await (
                from membership in db.SupplierMemberships.AsNoTracking()
                join supplier in db.Suppliers.AsNoTracking() on membership.SupplierId equals supplier.Id
                where membership.UserId == userId
                orderby supplier.Code
                select new SupplierMembershipSummaryResponse(
                    membership.Id,
                    supplier.Id,
                    supplier.Code,
                    supplier.LegalName,
                    supplier.LegalNameAr,
                    membership.Status.ToString()))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return rows;
    }

    public async Task<ContextTokenResult> SwitchEntityAsync(
        SelectEntityContextRequest requestModel,
        string? refreshToken,
        CancellationToken cancellationToken = default)
    {
        await AuthService.EnsureValidAsync(entityValidator, requestModel, cancellationToken).ConfigureAwait(false);
        var userId = RequireUser();
        await unitOfWork.BeginBootstrapTransactionAsync(userId, cancellationToken).ConfigureAwait(false);
        EntityMembership? membership;
        GovernmentEntity? entity;
        try
        {
            membership = await db.EntityMemberships
                .IgnoreQueryFilters()
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    item => item.UserId == userId
                        && item.GovernmentEntityId == requestModel.GovernmentEntityId
                        && item.Status == MembershipStatus.Active,
                    cancellationToken)
                .ConfigureAwait(false);
            entity = await db.GovernmentEntities
                .AsNoTracking()
                .SingleOrDefaultAsync(item => item.Id == requestModel.GovernmentEntityId, cancellationToken)
                .ConfigureAwait(false);
            await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await unitOfWork.RollbackAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }

        if (membership is null || entity is null || entity.Status != GovernmentEntityStatus.Active)
        {
            throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
        }

        await unitOfWork.BeginEntityTransactionAsync(entity.Id, cancellationToken).ConfigureAwait(false);
        try
        {
            if (!await accessGuard.CanAccessAsync(userId, entity.Id, cancellationToken).ConfigureAwait(false))
            {
                throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
            }

            var effective = await permissions
                .GetEffectivePermissionsAsync(new PermissionQuery(userId, entity.Id, null), cancellationToken)
                .ConfigureAwait(false);
            await RememberContextAsync(refreshToken, entity.Id, null, cancellationToken).ConfigureAwait(false);
            await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            var user = await db.Users.AsNoTracking().SingleAsync(item => item.Id == userId, cancellationToken).ConfigureAwait(false);
            var issued = tokens.Issue(userId, user.Email ?? string.Empty, entity.Id, null, effective);
            return new ContextTokenResult(issued.Token, issued.ExpiresAtUtc);
        }
        catch
        {
            await unitOfWork.RollbackAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    public async Task<ContextTokenResult> SwitchSupplierAsync(
        SelectSupplierContextRequest requestModel,
        string? refreshToken,
        CancellationToken cancellationToken = default)
    {
        await AuthService.EnsureValidAsync(supplierValidator, requestModel, cancellationToken).ConfigureAwait(false);
        var userId = RequireUser();
        var membership = await db.SupplierMemberships
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.UserId == userId
                    && item.SupplierId == requestModel.SupplierId
                    && item.Status == MembershipStatus.Active,
                cancellationToken)
            .ConfigureAwait(false);
        if (membership is null)
        {
            throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
        }

        var effective = await permissions
            .GetEffectivePermissionsAsync(new PermissionQuery(userId, null, requestModel.SupplierId), cancellationToken)
            .ConfigureAwait(false);
        await RememberContextAsync(refreshToken, null, requestModel.SupplierId, cancellationToken).ConfigureAwait(false);
        var user = await db.Users.AsNoTracking().SingleAsync(item => item.Id == userId, cancellationToken).ConfigureAwait(false);
        var issued = tokens.Issue(userId, user.Email ?? string.Empty, null, requestModel.SupplierId, effective);
        return new ContextTokenResult(issued.Token, issued.ExpiresAtUtc);
    }

    public async Task<CapabilitiesResponse> GetCapabilitiesAsync(CancellationToken cancellationToken = default)
    {
        var userId = RequireUser();
        if (request.ActiveGovernmentEntityId is Guid entityId)
        {
            await unitOfWork.BeginEntityTransactionAsync(entityId, cancellationToken).ConfigureAwait(false);
            try
            {
                if (!await accessGuard.CanAccessAsync(userId, entityId, cancellationToken).ConfigureAwait(false))
                {
                    throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
                }

                var effective = await permissions
                    .GetEffectivePermissionsAsync(new PermissionQuery(userId, entityId, null), cancellationToken)
                    .ConfigureAwait(false);
                await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
                return new CapabilitiesResponse(effective.OrderBy(item => item, StringComparer.Ordinal).ToArray(), entityId, null);
            }
            catch
            {
                await unitOfWork.RollbackAsync(cancellationToken).ConfigureAwait(false);
                throw;
            }
        }

        if (request.SupplierOrganizationId is Guid supplierId)
        {
            var active = await db.SupplierMemberships.AsNoTracking().AnyAsync(
                item => item.UserId == userId && item.SupplierId == supplierId && item.Status == MembershipStatus.Active,
                cancellationToken).ConfigureAwait(false);
            if (!active)
            {
                throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
            }

            var effective = await permissions
                .GetEffectivePermissionsAsync(new PermissionQuery(userId, null, supplierId), cancellationToken)
                .ConfigureAwait(false);
            return new CapabilitiesResponse(effective.OrderBy(item => item, StringComparer.Ordinal).ToArray(), null, supplierId);
        }

        var platformOnly = await permissions
            .GetEffectivePermissionsAsync(new PermissionQuery(userId, null, null), cancellationToken)
            .ConfigureAwait(false);
        return new CapabilitiesResponse(platformOnly.OrderBy(item => item, StringComparer.Ordinal).ToArray(), null, null);
    }

    private async Task RememberContextAsync(
        string? refreshToken,
        Guid? governmentEntityId,
        Guid? supplierOrganizationId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        var hash = SecretHasher.Sha256(refreshToken);
        await db.RefreshTokens
            .Where(token => token.TokenHash == hash && token.RevokedAtUtc == null && token.UserId == request.UserId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(token => token.ActiveGovernmentEntityId, governmentEntityId)
                    .SetProperty(token => token.ActiveSupplierOrganizationId, supplierOrganizationId),
                cancellationToken)
            .ConfigureAwait(false);
    }

    private Guid RequireUser() =>
        request.UserId ?? throw new AppException(401, ErrorCodes.Unauthorized, "Unauthorized.");
}
