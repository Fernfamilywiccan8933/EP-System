namespace EProcurement.Application.Rbac;

/// <summary>
/// Used when the API starts without a database so authorization can be constructed and health checks stay independent of PostgreSQL.
/// </summary>
public sealed class DenyAllPermissionAssignmentSource : IPermissionAssignmentSource
{
    public Task<IReadOnlyList<AssignedPermission>> GetPlatformAssignmentsAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Empty();

    public Task<IReadOnlyList<AssignedPermission>> GetEntityRoleAssignmentsAsync(
        Guid userId,
        Guid governmentEntityId,
        CancellationToken cancellationToken = default) =>
        Empty();

    public Task<IReadOnlyList<AssignedPermission>> GetSupplierRoleAssignmentsAsync(
        Guid userId,
        Guid supplierId,
        CancellationToken cancellationToken = default) =>
        Empty();

    public Task<IReadOnlyList<AssignedPermission>> GetTenderRoleAssignmentsAsync(
        Guid userId,
        Guid governmentEntityId,
        Guid tenderId,
        CancellationToken cancellationToken = default) =>
        Empty();

    private static Task<IReadOnlyList<AssignedPermission>> Empty() =>
        Task.FromResult<IReadOnlyList<AssignedPermission>>([]);
}
