using EProcurement.Domain.Rbac;

namespace EProcurement.Application.Rbac;

public sealed record AssignedPermission(string Name, PermissionScope RequiredScope);
