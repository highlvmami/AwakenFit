using AwakenFit.Api.Infrastructure;
using AwakenFit.Infrastructure.Auth;

namespace AwakenFit.Api.Middleware;

/// <summary>
/// Spec §2 — after an admin issues a temporary password the access token carries the "mcp" claim. Until the user
/// sets a new password only auth, version, the password endpoint and error reports work (403 PASSWORD_CHANGE_REQUIRED).
/// </summary>
public sealed class PasswordChangeMiddleware(RequestDelegate next)
{
    private static readonly string[] Allowed =
    {
        "/api/version", "/api/system", "/api/auth", "/api/features", "/api/client-errors", "/api/me/password",
    };

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path;
        if (path.StartsWithSegments("/api") && !Allowed.Any(p => path.StartsWithSegments(p))
            && context.User.HasClaim(AwakenClaims.MustChangePassword, "1"))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new ApiError("PASSWORD_CHANGE_REQUIRED", "Set a new password first"));
            return;
        }
        await next(context);
    }
}
