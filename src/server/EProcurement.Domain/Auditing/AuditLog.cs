namespace EProcurement.Domain.Auditing;

/// <summary>
/// Append-only audit record. Passwords, refresh tokens, and JWTs must never be stored here.
/// </summary>
public sealed class AuditLog
{
    public Guid Id { get; set; }

    public DateTimeOffset OccurredAtUtc { get; set; }

    public Guid? ActorUserId { get; set; }

    public string Action { get; set; } = string.Empty;

    public string ResourceType { get; set; } = string.Empty;

    public string? ResourceId { get; set; }

    public Guid? GovernmentEntityId { get; set; }

    public string? MetadataJson { get; set; }

    public string? IpAddress { get; set; }

    public string? CorrelationId { get; set; }

    public static AuditLog Create(
        string action,
        string resourceType,
        string? resourceId,
        Guid? actorUserId,
        Guid? governmentEntityId,
        string? metadataJson,
        string? ipAddress,
        string? correlationId,
        DateTimeOffset occurredAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);

        return new AuditLog
        {
            Id = Guid.NewGuid(),
            OccurredAtUtc = occurredAtUtc,
            ActorUserId = actorUserId,
            Action = action,
            ResourceType = resourceType,
            ResourceId = resourceId,
            GovernmentEntityId = governmentEntityId,
            MetadataJson = metadataJson,
            IpAddress = ipAddress,
            CorrelationId = correlationId,
        };
    }
}
