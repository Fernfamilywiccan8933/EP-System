namespace EProcurement.Application.Rbac;

/// <summary>
/// Returns permissions linked through an assignment path without applying scope filtering.
/// The evaluator decides which scopes are effective.
/// </summary>
public interface IPermissionAssignmentSource
{
    Task<IReadOnlyList<AssignedPermission>> GetPlatformAssignmentsAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AssignedPermission>> GetEntityRoleAssignmentsAsync(
        Guid userId,
        Guid governmentEntityId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AssignedPermission>> GetTenderRoleAssignmentsAsync(
        Guid userId,
        Guid governmentEntityId,
        Guid tenderId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AssignedPermission>> GetSupplierRoleAssignmentsAsync(
        Guid userId,
        Guid supplierId,
        CancellationToken cancellationToken = default);
}
