using AwakenFit.Api.Infrastructure;
using AwakenFit.Application.Common;
using AwakenFit.Application.Diagnostics;
using AwakenFit.Domain;

namespace AwakenFit.Api.Middleware;

/// <summary>
/// Maps application exceptions to HTTP codes with a uniform <see cref="ApiError"/> body.
/// Unexpected exceptions are logged (Serilog) and stored in the error list (O4) without leaking details to clients.
/// </summary>
public sealed class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context, IErrorLogService errors, ICurrentUser currentUser)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex) when (!context.Response.HasStarted)
        {
            var traceId = context.TraceIdentifier;
            var (status, error) = ex switch
            {
                AppException app => (StatusFor(app), new ApiError(app.Code, app.Message, traceId, app.Details)),
                DomainException d => (StatusCodes.Status400BadRequest, new ApiError(d.Code, d.Message, traceId)),
                OperationCanceledException when context.RequestAborted.IsCancellationRequested =>
                    (499, new ApiError("CANCELLED", "Request cancelled", traceId)),
                _ => (StatusCodes.Status500InternalServerError, new ApiError("INTERNAL_ERROR", "An unexpected error occurred", traceId)),
            };

            if (status == StatusCodes.Status500InternalServerError)
            {
                logger.LogError(ex, "Unhandled exception on {Method} {Path} ({TraceId})", context.Request.Method, context.Request.Path, traceId);
                try
                {
                    await errors.RecordBackendAsync(ex, context.Request.Path, traceId, currentUser.UserId);
                }
                catch (Exception logEx)
                {
                    logger.LogWarning(logEx, "Could not persist error log");
                }
            }

            context.Response.StatusCode = status;
            await context.Response.WriteAsJsonAsync(error);
        }
    }

    private static int StatusFor(AppException ex) => ex switch
    {
        NotFoundException => StatusCodes.Status404NotFound,
        FeatureDisabledException => StatusCodes.Status404NotFound,
        ConflictException => StatusCodes.Status409Conflict,
        UnauthorizedAppException => StatusCodes.Status401Unauthorized,
        ForbiddenAppException => StatusCodes.Status403Forbidden,
        _ => StatusCodes.Status400BadRequest,
    };
}
