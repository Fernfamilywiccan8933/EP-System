using EProcurement.Domain.Tenancy;

namespace EProcurement.Domain.Membership;

public sealed class EntityMembershipRole : ITenantEntity
{
    public Guid Id { get; set; }

    public Guid EntityMembershipId { get; set; }

    public Guid RoleDefinitionId { get; set; }

    /// <summary>Denormalized so PostgreSQL RLS can filter this table without a join.</summary>
    public Guid GovernmentEntityId { get; set; }
}
