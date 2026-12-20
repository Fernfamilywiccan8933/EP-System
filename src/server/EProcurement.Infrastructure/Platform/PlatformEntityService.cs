using EProcurement.Application.Auditing;
using EProcurement.Application.Common;
using EProcurement.Application.Platform;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenancy;
using EProcurement.Domain.Tenancy;
using EProcurement.Infrastructure.Auth;
using EProcurement.Infrastructure.Data;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EProcurement.Infrastructure.Platform;

public sealed class PlatformEntityService(
    ApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IAuditService audit,
    IRequestContext request,
    IPermissionEvaluator permissions,
    IValidator<CreateGovernmentEntityRequest> createValidator,
    IValidator<UpdateGovernmentEntityRequest> updateValidator) : IPlatformEntityService
{
    public async Task<GovernmentEntityPage> ListAsync(
        int page,
        int pageSize,
        string? search,
        CancellationToken cancellationToken = default)
    {
        await RequireAnyAsync(
            [PermissionNames.PlatformEntitiesCreate, PermissionNames.PlatformEntitiesSuspend, PermissionNames.PlatformEntitiesConfigure],
            cancellationToken).ConfigureAwait(false);
        var (normalizedPage, normalizedSize) = Normalize(page, pageSize);
        var query = db.GovernmentEntities.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = "%" + search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            query = query.Where(entity => EF.Functions.ILike(entity.Code, pattern, "\\")
                || EF.Functions.ILike(entity.NameEn, pattern, "\\")
                || EF.Functions.ILike(entity.NameAr, pattern, "\\"));
        }

        var offset = (int)Math.Min((long)(normalizedPage - 1) * normalizedSize, int.MaxValue);
        var rows = await query
            .OrderBy(entity => entity.Code)
            .Skip(offset)
            .Take(normalizedSize + 1)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return new GovernmentEntityPage(rows.Take(normalizedSize).Select(Map).ToArray(), rows.Count > normalizedSize);
    }

    public async Task<GovernmentEntityResponse> CreateAsync(
        CreateGovernmentEntityRequest requestModel,
        CancellationToken cancellationToken = default)
    {
        await AuthService.EnsureValidAsync(createValidator, requestModel, cancellationToken).ConfigureAwait(false);
        var actorId = RequireActor();
        await unitOfWork.BeginPlatformTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await RequireAsync(PermissionNames.PlatformEntitiesCreate, cancellationToken).ConfigureAwait(false);
            var entity = new GovernmentEntity
            {
                Id = Guid.NewGuid(),
                Code = requestModel.Code.Trim(),
                NameEn = requestModel.NameEn.Trim(),
                NameAr = requestModel.NameAr.Trim(),
                Status = GovernmentEntityStatus.Active,
                CreatedAtUtc = DateTimeOffset.UtcNow,
            };
            db.GovernmentEntities.Add(entity);
            audit.Stage(new AuditEntry(
                AuditActions.Platform.EntityCreated,
                "GovernmentEntity",
                entity.Id.ToString("D"),
                actorId,
                null,
                null,
                request.IpAddress,
                request.CorrelationId));
            await SaveAsync(cancellationToken).ConfigureAwait(false);
            await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Map(entity);
        }
        catch
        {
            await unitOfWork.RollbackAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    public async Task<GovernmentEntityResponse> UpdateAsync(
        Guid id,
        UpdateGovernmentEntityRequest requestModel,
        CancellationToken cancellationToken = default)
    {
        await AuthService.EnsureValidAsync(updateValidator, requestModel, cancellationToken).ConfigureAwait(false);
        var actorId = RequireActor();
        await unitOfWork.BeginPlatformTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entity = await db.GovernmentEntities.FromSql($"""
                SELECT * FROM "GovernmentEntities" WHERE "Id" = {id} FOR UPDATE
                """).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            if (entity is null)
            {
                throw new AppException(404, ErrorCodes.NotFound, "Resource was not found.");
            }

            var changesName = requestModel.NameEn is not null || requestModel.NameAr is not null;
            var changesStatus = requestModel.Status is not null && requestModel.Status != entity.Status.ToString();
            if (!changesName && !changesStatus)
            {
                await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
                return Map(entity);
            }

            if (changesName)
            {
                await RequireAsync(PermissionNames.PlatformEntitiesConfigure, cancellationToken).ConfigureAwait(false);
                if (requestModel.NameEn is not null)
                {
                    entity.NameEn = requestModel.NameEn.Trim();
                }

                if (requestModel.NameAr is not null)
                {
                    entity.NameAr = requestModel.NameAr.Trim();
                }
            }

            if (changesStatus)
            {
                await RequireAsync(PermissionNames.PlatformEntitiesSuspend, cancellationToken).ConfigureAwait(false);
                entity.Status = requestModel.Status switch
                {
                    nameof(GovernmentEntityStatus.Suspended) => GovernmentEntityStatus.Suspended,
                    nameof(GovernmentEntityStatus.Active) => GovernmentEntityStatus.Active,
                    _ => throw new AppException(400, ErrorCodes.Validation, "Status must be Active or Suspended."),
                };
            }

            entity.UpdatedAtUtc = DateTimeOffset.UtcNow;
            if (changesName)
            {
                audit.Stage(Audit(AuditActions.Platform.EntityUpdated, entity.Id, actorId));
            }

            if (changesStatus)
            {
                var entry = entity.Status == GovernmentEntityStatus.Suspended
                    ? Audit(AuditActions.Platform.EntitySuspended, entity.Id, actorId)
                    : Audit(AuditActions.Platform.EntityReactivated, entity.Id, actorId) with { GovernmentEntityId = null };
                audit.Stage(entry);
            }

            await SaveAsync(cancellationToken).ConfigureAwait(false);
            await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Map(entity);
        }
        catch
        {
            await unitOfWork.RollbackAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    private AuditEntry Audit(string action, Guid entityId, Guid actorId) =>
        new(action, "GovernmentEntity", entityId.ToString("D"), actorId, entityId, null, request.IpAddress, request.CorrelationId);

    private async Task RequireAnyAsync(IReadOnlyList<string> permissionNames, CancellationToken cancellationToken)
    {
        var actorId = RequireActor();
        foreach (var permission in permissionNames)
        {
            if (await permissions.HasPermissionAsync(actorId, permission, null, null, null, null, cancellationToken).ConfigureAwait(false))
            {
                return;
            }
        }

        throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
    }

    private async Task RequireAsync(string permission, CancellationToken cancellationToken)
    {
        var actorId = RequireActor();
        if (!await permissions.HasPermissionAsync(actorId, permission, null, null, null, null, cancellationToken).ConfigureAwait(false))
        {
            throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
        }
    }

    private Guid RequireActor() =>
        request.UserId ?? throw new AppException(401, ErrorCodes.Unauthorized, "Unauthorized.");

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException exception) when (IsUnique(exception))
        {
            throw new AppException(409, ErrorCodes.Conflict, "A conflicting record already exists.");
        }
    }

    private static bool IsUnique(DbUpdateException exception) =>
        exception.InnerException is PostgresException postgres && postgres.SqlState == PostgresErrorCodes.UniqueViolation;

    private static GovernmentEntityResponse Map(GovernmentEntity entity) =>
        new(entity.Id, entity.Code, entity.NameEn, entity.NameAr, entity.Status.ToString(), entity.CreatedAtUtc, entity.UpdatedAtUtc);

    private static (int Page, int PageSize) Normalize(int page, int pageSize) =>
        (page < 1 ? 1 : page, pageSize < 1 ? 50 : Math.Min(pageSize, 100));
}
