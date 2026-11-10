using EProcurement.Api.Errors;
using EProcurement.Application.Common;
using EProcurement.Application.Tenancy;

namespace EProcurement.Api.Tenancy;

public sealed class SupplierOrganizationMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (!TryParseSupplierRoute(context.Request.Path, out var routeSupplierId))
        {
            await next(context);
            return;
        }

        if (context.User.Identity?.IsAuthenticated != true)
        {
            await next(context);
            return;
        }

        if (!Guid.TryParse(context.User.FindFirst("supplier_org_id")?.Value, out var activeSupplierId)
            || activeSupplierId != routeSupplierId
            || !Guid.TryParse(context.User.FindFirst("sub")?.Value, out var userId))
        {
            await WriteDeniedAsync(context);
            return;
        }

        var unitOfWork = context.RequestServices.GetRequiredService<IUnitOfWork>();
        var guard = context.RequestServices.GetRequiredService<ISupplierAccessGuard>();
        await unitOfWork.BeginSupplierTransactionAsync(routeSupplierId, context.RequestAborted);
        try
        {
            if (!await guard.CanAccessAsync(userId, routeSupplierId, context.RequestAborted))
            {
                await unitOfWork.RollbackAsync(context.RequestAborted);
                await WriteDeniedAsync(context);
                return;
            }

            await next(context);
            if (context.Response.StatusCode >= 400)
            {
                await unitOfWork.RollbackAsync(context.RequestAborted);
            }
            else
            {
                await unitOfWork.CommitAsync(context.RequestAborted);
            }
        }
        catch
        {
            await unitOfWork.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public static bool TryParseSupplierRoute(PathString path, out Guid supplierOrganizationId)
    {
        supplierOrganizationId = Guid.Empty;
        var value = path.Value;
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        const string prefix = "/api/supplier/organizations/";
        if (!value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var rest = value[prefix.Length..];
        var slash = rest.IndexOf('/');
        var token = slash >= 0 ? rest[..slash] : rest;
        return Guid.TryParse(token, out supplierOrganizationId) && supplierOrganizationId != Guid.Empty;
    }

    private static Task WriteDeniedAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        var detail = ErrorLocalizer.Localize(context.Request.Headers.AcceptLanguage.ToString(), ErrorCodes.AccessDenied, null);
        return Results.Problem(title: detail, statusCode: StatusCodes.Status403Forbidden).ExecuteAsync(context);
    }
}
