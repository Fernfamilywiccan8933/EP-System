namespace EProcurement.Application.Platform;

public sealed record AuditResourceName(string NameEn, string? NameAr = null, string? Code = null);

public sealed record AuditResourceSummary(AuditResourceName Subject, AuditResourceName? Target = null, string? Scope = null);

public sealed record PlatformAuditLogResponse(
    Guid Id,
    DateTimeOffset OccurredAtUtc,
    Guid? ActorUserId,
    string Action,
    string ResourceType,
    string? ResourceId,
    string? CorrelationId,
    AuditResourceSummary? Resource = null);

public sealed record PlatformAuditLogPageResponse(
    IReadOnlyList<PlatformAuditLogResponse> Items,
    int Page,
    int PageSize,
    int TotalCount);

public interface IPlatformAuditService
{
    Task<PlatformAuditLogPageResponse> ListPlatformSliceAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
