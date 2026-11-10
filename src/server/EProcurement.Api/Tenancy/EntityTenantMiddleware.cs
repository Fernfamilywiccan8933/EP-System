using EProcurement.Api.Errors;
using EProcurement.Application.Common;
using EProcurement.Application.Tenancy;

namespace EProcurement.Api.Tenancy;

public sealed class EntityTenantMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (!TryParseEntityRoute(context.Request.Path, out var routeEntityId))
        {
            await next(context);
            return;
        }

        if (context.User.Identity?.IsAuthenticated != true)
        {
            await next(context);
            return;
        }

        if (!Guid.TryParse(context.User.FindFirst("active_entity_id")?.Value, out var activeEntityId)
            || activeEntityId != routeEntityId
            || !Guid.TryParse(context.User.FindFirst("sub")?.Value, out var userId))
        {
            await WriteDeniedAsync(context);
            return;
        }

        var unitOfWork = context.RequestServices.GetRequiredService<IUnitOfWork>();
        var guard = context.RequestServices.GetRequiredService<IEntityAccessGuard>();
        await unitOfWork.BeginEntityTransactionAsync(routeEntityId, context.RequestAborted);
        try
        {
            if (!await guard.CanAccessAsync(userId, routeEntityId, context.RequestAborted))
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

    public static bool TryParseEntityRoute(PathString path, out Guid governmentEntityId)
    {
        governmentEntityId = Guid.Empty;
        var value = path.Value;
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        const string prefix = "/api/entities/";
        if (!value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var rest = value[prefix.Length..];
        var slash = rest.IndexOf('/');
        var token = slash >= 0 ? rest[..slash] : rest;
        return Guid.TryParse(token, out governmentEntityId) && governmentEntityId != Guid.Empty;
    }

    private static Task WriteDeniedAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        var detail = ErrorLocalizer.Localize(context.Request.Headers.AcceptLanguage.ToString(), ErrorCodes.AccessDenied, null);
        return Results.Problem(title: detail, statusCode: StatusCodes.Status403Forbidden).ExecuteAsync(context);
    }
}
