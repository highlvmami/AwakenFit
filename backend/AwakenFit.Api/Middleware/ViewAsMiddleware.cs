using AwakenFit.Api.Infrastructure;
using AwakenFit.Infrastructure.Auth;

namespace AwakenFit.Api.Middleware;

/// <summary>
/// P2 — a "view as user" token (claim <c>vas</c>) is strictly read-only: only GET/HEAD work, and private areas stay closed even
/// for reading: progress photos (F2), private chat, sessions, the realtime hub and the admin API. Every request is logged with the
/// staff member's id; starting the view is audited (with a reason) by the admin endpoint.
/// </summary>
public sealed class ViewAsMiddleware(RequestDelegate next, ILogger<ViewAsMiddleware> log)
{
    private static readonly string[] Closed =
    {
        "/hubs", "/api/admin", "/api/body/photos", "/api/chat", "/api/sessions", "/api/me/password", "/api/me/export", "/api/me/deletion",
        "/api/me/google",
    };

    public async Task InvokeAsync(HttpContext context)
    {
        var viewer = context.User.FindFirst(AwakenClaims.ViewAs)?.Value;
        if (viewer is null)
        {
            await next(context);
            return;
        }

        var path = context.Request.Path;
        var method = context.Request.Method;
        log.LogInformation("View-as request {Method} {Path} by staff {ViewerId}", method, path, viewer);
        context.Response.Headers["X-View-As"] = viewer;
        if (Closed.Any(p => path.StartsWithSegments(p)))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new ApiError("VIEW_AS_PRIVATE", "This area is private and not shown in view-as mode"));
            return;
        }
        if (!HttpMethods.IsGet(method) && !HttpMethods.IsHead(method) && !HttpMethods.IsOptions(method))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new ApiError("VIEW_AS_READ_ONLY", "View-as mode is read-only"));
            return;
        }
        await next(context);
    }
}
