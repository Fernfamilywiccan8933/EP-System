using EProcurement.Api.Tenancy;
using EProcurement.Application.Rbac;
using EProcurement.Domain.Rbac;
using Microsoft.AspNetCore.Authorization;

namespace EProcurement.Api.Authorization;

public sealed class PermissionRequirement(string permission) : IAuthorizationRequirement
{
    public string Permission { get; } = permission;
}

public sealed class AnyPermissionRequirement(params string[] permissions) : IAuthorizationRequirement
{
    public IReadOnlyList<string> Permissions { get; } = permissions;
}

public static class AuthorizationPolicies
{
    public const string PlatformEntitiesRead = "platform.entities.read";
}

public sealed class PermissionAuthorizationHandler(IPermissionEvaluator evaluator)
    : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        if (!TryGetUserId(context, out var userId))
        {
            return;
        }

        var defined = RbacCatalog.FindPermission(requirement.Permission);
        if (defined is null)
        {
            return;
        }

        var http = context.Resource as HttpContext;
        var cancellationToken = http?.RequestAborted ?? CancellationToken.None;
        switch (defined.RequiredScope)
        {
            case PermissionScope.Platform:
                if (await evaluator.HasPermissionAsync(userId, requirement.Permission, null, null, null, null, cancellationToken))
                {
                    context.Succeed(requirement);
                }

                break;
            case PermissionScope.Tender:
            case PermissionScope.Entity:
                if (http is null
                    || !EntityTenantMiddleware.TryParseEntityRoute(http.Request.Path, out var routeEntity)
                    || !Guid.TryParse(context.User.FindFirst("active_entity_id")?.Value, out var activeEntity)
                    || activeEntity != routeEntity)
                {
                    break;
                }

                Guid? tenderId = null;
                if (defined.RequiredScope == PermissionScope.Tender)
                {
                    if (!Guid.TryParse(http.Request.RouteValues["tenderId"]?.ToString(), out var routeTender))
                    {
                        break;
                    }

                    tenderId = routeTender;
                }

                if (await evaluator.HasPermissionAsync(userId, requirement.Permission, routeEntity, null, tenderId, null, cancellationToken))
                {
                    context.Succeed(requirement);
                }

                break;
            case PermissionScope.SupplierOrganization:
                if (http is not null
                    && SupplierOrganizationMiddleware.TryParseSupplierRoute(http.Request.Path, out var routeSupplier)
                    && Guid.TryParse(context.User.FindFirst("supplier_org_id")?.Value, out var activeSupplier)
                    && activeSupplier == routeSupplier
                    && await evaluator.HasPermissionAsync(userId, requirement.Permission, null, routeSupplier, null, null, cancellationToken))
                {
                    context.Succeed(requirement);
                }

                break;
        }
    }

    internal static bool TryGetUserId(AuthorizationHandlerContext context, out Guid userId)
    {
        var value = context.User.FindFirst("sub")?.Value;
        return Guid.TryParse(value, out userId) && userId != Guid.Empty;
    }
}

public sealed class AnyPermissionAuthorizationHandler(IPermissionEvaluator evaluator)
    : AuthorizationHandler<AnyPermissionRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        AnyPermissionRequirement requirement)
    {
        if (!PermissionAuthorizationHandler.TryGetUserId(context, out var userId))
        {
            return;
        }

        var cancellationToken = (context.Resource as HttpContext)?.RequestAborted ?? CancellationToken.None;
        foreach (var permission in requirement.Permissions)
        {
            if (await evaluator.HasPermissionAsync(userId, permission, null, null, null, null, cancellationToken))
            {
                context.Succeed(requirement);
                return;
            }
        }
    }
}
