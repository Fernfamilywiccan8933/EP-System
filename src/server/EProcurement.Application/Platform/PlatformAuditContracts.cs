namespace EProcurement.Application.Platform;

public sealed record PlatformAuditLogResponse(
    Guid Id,
    DateTimeOffset OccurredAtUtc,
    Guid? ActorUserId,
    string Action,
    string ResourceType,
    string? ResourceId,
    string? CorrelationId);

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
