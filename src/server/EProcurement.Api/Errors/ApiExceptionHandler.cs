using EProcurement.Application.Common;
using Microsoft.AspNetCore.Diagnostics;

namespace EProcurement.Api.Errors;

public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var language = httpContext.Request.Headers.AcceptLanguage.ToString();
        if (exception is AppException appException)
        {
            var detail = ErrorLocalizer.Localize(language, appException.ErrorCode, appException.Title);
            httpContext.Response.StatusCode = appException.StatusCode;
            await Results.Problem(title: detail, statusCode: appException.StatusCode).ExecuteAsync(httpContext);
            return true;
        }

        if (exception is RequestValidationException validation)
        {
            var title = ErrorLocalizer.Localize(language, ErrorCodes.Validation, "Validation failed.");
            httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
            await Results.ValidationProblem(validation.Errors, title: title, statusCode: StatusCodes.Status400BadRequest)
                .ExecuteAsync(httpContext);
            return true;
        }

        logger.LogError(exception, "Unhandled exception. CorrelationId={CorrelationId}", httpContext.TraceIdentifier);
        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await Results.Problem(title: "An unexpected error occurred.", statusCode: StatusCodes.Status500InternalServerError)
            .ExecuteAsync(httpContext);
        return true;
    }
}
