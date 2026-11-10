namespace EProcurement.Application.Rbac;

public interface IPermissionEvaluator
{
    Task<bool> HasPermissionAsync(
        Guid userId,
        string permission,
        Guid? governmentEntityId,
        Guid? supplierOrganizationId,
        Guid? tenderId,
        Guid? committeeId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlySet<string>> GetEffectivePermissionsAsync(
        PermissionQuery query,
        CancellationToken cancellationToken = default);
}
