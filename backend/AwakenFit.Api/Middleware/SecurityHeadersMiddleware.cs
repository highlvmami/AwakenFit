namespace AwakenFit.Api.Middleware;

/// <summary>Baseline security headers (spec §11 "güvenli başlıklar").</summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var h = context.Response.Headers;
        h.XContentTypeOptions = "nosniff";
        h.XFrameOptions = "DENY";
        h["Referrer-Policy"] = "strict-origin-when-cross-origin";
        h["Permissions-Policy"] = "camera=(self), geolocation=(self), microphone=(self)";
        if (!context.Request.Path.StartsWithSegments("/swagger"))
        {
            // OSM tiles, MediaPipe and Google sign-in will extend this policy in their stages.
            h.ContentSecurityPolicy =
                "default-src 'self'; img-src 'self' data: blob:; style-src 'self' 'unsafe-inline'; " +
                "script-src 'self'; connect-src 'self' blob: ws: wss:; font-src 'self' data:; frame-ancestors 'none'; " +
                "base-uri 'self'; worker-src 'self' blob:";
        }
        return next(context);
    }
}
