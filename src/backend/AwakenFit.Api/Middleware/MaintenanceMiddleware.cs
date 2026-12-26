using AwakenFit.Application.Operations;
using AwakenFit.Domain.Users;

namespace AwakenFit.Api.Middleware;

/// <summary>
/// O5 — while maintenance is on, every API call from a non-admin gets 503 MAINTENANCE.
/// Version check, status, auth (so admins can sign in), feature flags, error reports, docs and
/// the static frontend stay reachable so the client can show the "[Sistem Bakımda]" screen.
/// </summary>
public sealed class MaintenanceMiddleware(RequestDelegate next)
{
    private static readonly string[] AlwaysAllowed =
    {
        "/api/version", "/api/system", "/api/auth", "/api/features", "/api/client-errors", "/health", "/swagger",
    };

    public async Task InvokeAsync(HttpContext context, IMaintenanceService maintenance)
    {
        var path = context.Request.Path;
        if (!path.StartsWithSegments("/api") || AlwaysAllowed.Any(p => path.StartsWithSegments(p)))
        {
            await next(context);
            return;
        }

        var state = await maintenance.GetAsync(context.RequestAborted);
        if (state.Enabled && !context.User.IsInRole(Roles.Admin))
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            if (state.EstimatedEndAt is { } end)
            {
                var seconds = Math.Max(30, (int)(end - DateTimeOffset.UtcNow).TotalSeconds);
                context.Response.Headers.RetryAfter = seconds.ToString();
            }
            await context.Response.WriteAsJsonAsync(new
            {
                code = "MAINTENANCE",
                message = state.Message ?? "Maintenance in progress",
                estimatedEndAt = state.EstimatedEndAt,
            });
            return;
        }

        await next(context);
    }
}
