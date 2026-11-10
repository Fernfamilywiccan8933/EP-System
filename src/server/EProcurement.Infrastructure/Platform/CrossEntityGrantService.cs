using EProcurement.Application.Auditing;
using EProcurement.Application.Common;
using EProcurement.Application.Platform;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenancy;
using EProcurement.Domain.Grants;
using EProcurement.Infrastructure.Auth;
using EProcurement.Infrastructure.Data;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace EProcurement.Infrastructure.Platform;

public sealed class CrossEntityGrantService(
    ApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IAuditService audit,
    IRequestContext request,
    IPermissionEvaluator permissions,
    IValidator<CreateCrossEntityGrantRequest> validator) : ICrossEntityGrantService
{
    public async Task<IReadOnlyList<CrossEntityGrantResponse>> ListAsync(CancellationToken cancellationToken = default)
    {
        await unitOfWork.BeginPlatformTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await RequireManageAsync(cancellationToken).ConfigureAwait(false);
            var now = DateTimeOffset.UtcNow;
            var rows = await db.CrossEntityGrants
                .AsNoTracking()
                .Where(grant => grant.RevokedAtUtc == null && (grant.ExpiresAtUtc == null || grant.ExpiresAtUtc > now))
                .OrderByDescending(grant => grant.CreatedAtUtc)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            return rows.Select(Map).ToArray();
        }
        catch
        {
            await unitOfWork.RollbackAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    public async Task<CrossEntityGrantResponse> CreateAsync(
        CreateCrossEntityGrantRequest requestModel,
        CancellationToken cancellationToken = default)
    {
        await AuthService.EnsureValidAsync(validator, requestModel, cancellationToken).ConfigureAwait(false);
        if (requestModel.ExpiresAtUtc is DateTimeOffset expiry && expiry <= DateTimeOffset.UtcNow)
        {
            throw new AppException(400, ErrorCodes.Validation, "Expiry must be in the future.");
        }

        var actorId = RequireActor();
        await unitOfWork.BeginPlatformTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await RequireManageAsync(cancellationToken).ConfigureAwait(false);
            var sourceExists = await db.GovernmentEntities.AnyAsync(entity => entity.Id == requestModel.SourceGovernmentEntityId, cancellationToken)
                .ConfigureAwait(false);
            var targetExists = await db.GovernmentEntities.AnyAsync(entity => entity.Id == requestModel.TargetGovernmentEntityId, cancellationToken)
                .ConfigureAwait(false);
            if (!sourceExists || !targetExists)
            {
                throw new AppException(404, ErrorCodes.NotFound, "Resource was not found.");
            }

            if (!Enum.TryParse<CrossEntityGrantScope>(requestModel.Scope, out var scope))
            {
                throw new AppException(400, ErrorCodes.Validation, "Scope is not recognized.");
            }

            var grant = new CrossEntityGrant
            {
                Id = Guid.NewGuid(),
                SourceGovernmentEntityId = requestModel.SourceGovernmentEntityId,
                TargetGovernmentEntityId = requestModel.TargetGovernmentEntityId,
                Scope = scope,
                ExpiresAtUtc = requestModel.ExpiresAtUtc,
                CreatedByUserId = actorId,
                CreatedAtUtc = DateTimeOffset.UtcNow,
            };
            db.CrossEntityGrants.Add(grant);
            audit.Stage(new AuditEntry(
                AuditActions.Platform.CrossEntityGrantCreated,
                "CrossEntityGrant",
                grant.Id.ToString("D"),
                actorId,
                null,
                null,
                request.IpAddress,
                request.CorrelationId));
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Map(grant);
        }
        catch
        {
            await unitOfWork.RollbackAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    public async Task RevokeAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var actorId = RequireActor();
        await unitOfWork.BeginPlatformTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await RequireManageAsync(cancellationToken).ConfigureAwait(false);
            var grant = await db.CrossEntityGrants.SingleOrDefaultAsync(item => item.Id == id && item.RevokedAtUtc == null, cancellationToken)
                .ConfigureAwait(false);
            if (grant is null)
            {
                throw new AppException(404, ErrorCodes.NotFound, "Resource was not found.");
            }

            grant.RevokedAtUtc = DateTimeOffset.UtcNow;
            audit.Stage(new AuditEntry(
                AuditActions.Platform.CrossEntityGrantRevoked,
                "CrossEntityGrant",
                grant.Id.ToString("D"),
                actorId,
                null,
                null,
                request.IpAddress,
                request.CorrelationId));
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await unitOfWork.RollbackAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    private async Task RequireManageAsync(CancellationToken cancellationToken)
    {
        var actorId = RequireActor();
        if (!await permissions.HasPermissionAsync(
                actorId,
                PermissionNames.PlatformCrossEntityGrantManage,
                null,
                null,
                null,
                null,
                cancellationToken).ConfigureAwait(false))
        {
            throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
        }
    }

    private Guid RequireActor() =>
        request.UserId ?? throw new AppException(401, ErrorCodes.Unauthorized, "Unauthorized.");

    private static CrossEntityGrantResponse Map(CrossEntityGrant grant) =>
        new(
            grant.Id,
            grant.SourceGovernmentEntityId,
            grant.TargetGovernmentEntityId,
            grant.Scope.ToString(),
            grant.ExpiresAtUtc,
            grant.CreatedByUserId,
            grant.CreatedAtUtc);
}
