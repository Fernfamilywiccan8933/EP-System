using EProcurement.Domain.Tenancy;

namespace EProcurement.Domain.Tenders;

public sealed class TenderRoleAssignment : ITenantEntity
{
    public Guid GovernmentEntityId { get; init; }
    public Guid TenderId { get; init; }
    public Guid EntityMembershipId { get; init; }
    public Guid RoleDefinitionId { get; init; }
}
