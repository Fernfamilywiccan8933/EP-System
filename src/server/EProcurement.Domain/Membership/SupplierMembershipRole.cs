namespace EProcurement.Domain.Membership;

public sealed class SupplierMembershipRole
{
    public Guid Id { get; set; }

    public Guid SupplierMembershipId { get; set; }

    public Guid RoleDefinitionId { get; set; }
}
