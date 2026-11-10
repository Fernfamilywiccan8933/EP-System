namespace EProcurement.Domain.Rbac;

public sealed class RoleDefinition
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public RoleAssignmentKind AllowedAssignmentKinds { get; set; }
}
