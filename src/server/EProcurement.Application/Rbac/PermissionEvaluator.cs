using EProcurement.Domain.Rbac;

namespace EProcurement.Application.Rbac;

/// <summary>
/// Evaluates permissions through assignments for the requested scope.
/// </summary>
public sealed class PermissionEvaluator(IPermissionAssignmentSource source) : IPermissionEvaluator
{
    public async Task<bool> HasPermissionAsync(
        Guid userId,
        string permission,
        Guid? governmentEntityId,
        Guid? supplierOrganizationId,
        Guid? tenderId,
        Guid? committeeId,
        CancellationToken cancellationToken = default)
    {
        var defined = RbacCatalog.FindPermission(permission);
        if (defined is null)
        {
            return false;
        }

        switch (defined.RequiredScope)
        {
            case PermissionScope.Platform:
            {
                var assigned = await source.GetPlatformAssignmentsAsync(userId, cancellationToken).ConfigureAwait(false);
                return assigned.Any(item => item.Name == permission && item.RequiredScope == PermissionScope.Platform);
            }
            case PermissionScope.Entity:
            {
                if (governmentEntityId is null)
                {
                    return false;
                }

                var assigned = await source
                    .GetEntityRoleAssignmentsAsync(userId, governmentEntityId.Value, cancellationToken)
                    .ConfigureAwait(false);
                return assigned.Any(item => item.Name == permission && item.RequiredScope == PermissionScope.Entity);
            }
            case PermissionScope.Tender:
            {
                if (governmentEntityId is null || tenderId is null)
                {
                    return false;
                }

                var assigned = await source
                    .GetTenderRoleAssignmentsAsync(userId, governmentEntityId.Value, tenderId.Value, cancellationToken)
                    .ConfigureAwait(false);
                return assigned.Any(item => item.Name == permission && item.RequiredScope == PermissionScope.Tender);
            }
            case PermissionScope.Committee:
                _ = committeeId;
                return false;
            case PermissionScope.SupplierOrganization:
            {
                if (supplierOrganizationId is null)
                {
                    return false;
                }

                var assigned = await source
                    .GetSupplierRoleAssignmentsAsync(userId, supplierOrganizationId.Value, cancellationToken)
                    .ConfigureAwait(false);
                return assigned.Any(item =>
                    item.Name == permission && item.RequiredScope == PermissionScope.SupplierOrganization);
            }
            default:
                return false;
        }
    }

    public async Task<IReadOnlySet<string>> GetEffectivePermissionsAsync(
        PermissionQuery query,
        CancellationToken cancellationToken = default)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);

        var platform = await source.GetPlatformAssignmentsAsync(query.UserId, cancellationToken).ConfigureAwait(false);
        foreach (var permission in platform.Where(item => item.RequiredScope == PermissionScope.Platform))
        {
            result.Add(permission.Name);
        }

        if (query.GovernmentEntityId is Guid entityId)
        {
            var entityPermissions = await source
                .GetEntityRoleAssignmentsAsync(query.UserId, entityId, cancellationToken)
                .ConfigureAwait(false);
            foreach (var permission in entityPermissions.Where(item => item.RequiredScope == PermissionScope.Entity))
            {
                result.Add(permission.Name);
            }
        }

        if (query.SupplierOrganizationId is Guid supplierId)
        {
            var supplierPermissions = await source
                .GetSupplierRoleAssignmentsAsync(query.UserId, supplierId, cancellationToken)
                .ConfigureAwait(false);
            foreach (var permission in supplierPermissions.Where(item => item.RequiredScope == PermissionScope.SupplierOrganization))
            {
                result.Add(permission.Name);
            }
        }

        return result;
    }
}
