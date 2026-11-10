namespace EProcurement.Domain.Membership;

public sealed class PlatformUserRole
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid RoleDefinitionId { get; set; }
}
