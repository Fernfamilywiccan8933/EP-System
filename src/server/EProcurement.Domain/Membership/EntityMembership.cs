using EProcurement.Domain.Tenancy;

namespace EProcurement.Domain.Membership;

public sealed class EntityMembership : ITenantEntity
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid GovernmentEntityId { get; set; }

    public MembershipStatus Status { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
}
