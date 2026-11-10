namespace EProcurement.Domain.Grants;

public sealed class CrossEntityGrant
{
    public Guid Id { get; set; }

    public Guid SourceGovernmentEntityId { get; set; }

    public Guid TargetGovernmentEntityId { get; set; }

    public CrossEntityGrantScope Scope { get; set; }

    public DateTimeOffset? ExpiresAtUtc { get; set; }

    public Guid CreatedByUserId { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset? RevokedAtUtc { get; set; }
}
