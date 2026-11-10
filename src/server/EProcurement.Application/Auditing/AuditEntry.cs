namespace EProcurement.Application.Auditing;

public sealed record AuditEntry(
    string Action,
    string ResourceType,
    string? ResourceId,
    Guid? ActorUserId,
    Guid? GovernmentEntityId,
    string? MetadataJson,
    string? IpAddress,
    string? CorrelationId);
