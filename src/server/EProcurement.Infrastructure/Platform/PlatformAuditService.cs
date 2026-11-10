using EProcurement.Application.Auditing;
using EProcurement.Application.Common;
using EProcurement.Application.Platform;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenancy;
using EProcurement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EProcurement.Infrastructure.Platform;

public sealed class PlatformAuditService(
    ApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IRequestContext request,
    IPermissionEvaluator permissions) : IPlatformAuditService
{
    private static readonly string[] PlatformActions = AuditActions.PlatformMutations.ToArray();

    public async Task<PlatformAuditLogPageResponse> ListPlatformSliceAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var actorId = request.UserId ?? throw new AppException(401, ErrorCodes.Unauthorized, "Unauthorized.");
        await unitOfWork.BeginPlatformTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!await permissions.HasPermissionAsync(actorId, PermissionNames.PlatformAuditRead, null, null, null, null, cancellationToken)
                .ConfigureAwait(false))
            {
                throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
            }

            var (normalizedPage, normalizedSize) = Normalize(page, pageSize);
            var query = db.AuditLogs
                .AsNoTracking()
                .Where(log => log.GovernmentEntityId == null && PlatformActions.Contains(log.Action));

            var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
            var rows = await query
                .OrderByDescending(log => log.OccurredAtUtc)
                .ThenByDescending(log => log.Id)
                .Skip((normalizedPage - 1) * normalizedSize)
                .Take(normalizedSize)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            return new PlatformAuditLogPageResponse(
                rows.Select(Map).ToArray(),
                normalizedPage,
                normalizedSize,
                total);
        }
        catch
        {
            await unitOfWork.RollbackAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    private static PlatformAuditLogResponse Map(Domain.Auditing.AuditLog log) =>
        new(
            log.Id,
            log.OccurredAtUtc,
            log.ActorUserId,
            log.Action,
            log.ResourceType,
            log.ResourceId,
            log.CorrelationId);

    private static (int Page, int PageSize) Normalize(int page, int pageSize) =>
        (page < 1 ? 1 : page, pageSize < 1 ? 50 : Math.Min(pageSize, 100));
}
