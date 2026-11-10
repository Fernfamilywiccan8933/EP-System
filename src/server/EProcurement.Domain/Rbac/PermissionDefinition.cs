namespace EProcurement.Domain.Rbac;

public sealed class PermissionDefinition
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public PermissionScope RequiredScope { get; set; }
}
