using System.Text.Json;
using EProcurement.Application.Auditing;
using EProcurement.Application.Common;
using EProcurement.Application.Platform;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenancy;
using EProcurement.Domain.Auditing;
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

            var items = await DescribeAsync(rows, cancellationToken).ConfigureAwait(false);
            await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            return new PlatformAuditLogPageResponse(
                items,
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

    private async Task<PlatformAuditLogResponse[]> DescribeAsync(IReadOnlyList<AuditLog> rows, CancellationToken cancellationToken)
    {
        // Retired grants are loaded only to label historical audit entries.
        var grantIds = ResourceIds(rows, "CrossEntityGrant");
        var grants = await db.CrossEntityGrants.AsNoTracking().Where(grant => grantIds.Contains(grant.Id))
            .Select(grant => new { grant.Id, grant.SourceGovernmentEntityId, grant.TargetGovernmentEntityId, grant.Scope })
            .ToDictionaryAsync(grant => grant.Id, cancellationToken);
        var entityIds = ResourceIds(rows, "GovernmentEntity")
            .Concat(grants.Values.SelectMany(grant => new[] { grant.SourceGovernmentEntityId, grant.TargetGovernmentEntityId }))
            .Distinct().ToArray();
        var entities = await db.GovernmentEntities.AsNoTracking().Where(entity => entityIds.Contains(entity.Id))
            .ToDictionaryAsync(entity => entity.Id, entity => new AuditResourceName(entity.NameEn, entity.NameAr, entity.Code), cancellationToken);
        var supplierIds = ResourceIds(rows, "Supplier");
        var suppliers = await db.Suppliers.AsNoTracking().Where(supplier => supplierIds.Contains(supplier.Id))
            .ToDictionaryAsync(supplier => supplier.Id,
                supplier => new AuditResourceName(supplier.LegalName, supplier.LegalNameAr, supplier.Code), cancellationToken);

        AuditResourceSummary? Describe(AuditLog log)
        {
            if (log.Action == AuditActions.Platform.AccountInvited && log.ResourceType == "AccountInvitation")
                return ReadInvitation(log.MetadataJson);
            if (!Guid.TryParse(log.ResourceId, out var id)) return null;

            return log.ResourceType switch
            {
                "GovernmentEntity" when entities.TryGetValue(id, out var entity) => new(entity),
                "Supplier" when suppliers.TryGetValue(id, out var supplier) => new(supplier),
                "CrossEntityGrant" when grants.TryGetValue(id, out var grant)
                    && entities.TryGetValue(grant.SourceGovernmentEntityId, out var source)
                    && entities.TryGetValue(grant.TargetGovernmentEntityId, out var target)
                    => new(source, target, grant.Scope.ToString()),
                _ => null,
            };
        }

        return rows.Select(row => Map(row, Describe(row))).ToArray();
    }

    private static Guid[] ResourceIds(IEnumerable<AuditLog> rows, string type) =>
        rows.Where(row => row.ResourceType == type && Guid.TryParse(row.ResourceId, out _))
            .Select(row => Guid.Parse(row.ResourceId!)).Distinct().ToArray();

    private static AuditResourceSummary? ReadInvitation(string? metadata)
    {
        if (string.IsNullOrWhiteSpace(metadata)) return null;
        try
        {
            using var document = JsonDocument.Parse(metadata);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("invitedEmail", out var property)
                && property.ValueKind == JsonValueKind.String
                && property.GetString() is { Length: > 0 } email ? new(new(email)) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static PlatformAuditLogResponse Map(AuditLog log, AuditResourceSummary? resource) =>
        new(
            log.Id,
            log.OccurredAtUtc,
            log.ActorUserId,
            log.Action,
            log.ResourceType,
            log.ResourceId,
            log.CorrelationId,
            resource);

    private static (int Page, int PageSize) Normalize(int page, int pageSize) =>
        (page < 1 ? 1 : page, pageSize < 1 ? 50 : Math.Min(pageSize, 100));
}
