namespace AwakenFit.Api.Infrastructure;

/// <summary>
/// The refresh token travels in an HttpOnly cookie scoped to /api/auth so page scripts can never read it.
/// The Capacitor app loads the site from the same origin, so the cookie works there too.
/// </summary>
public static class RefreshCookie
{
    public const string Name = "af_refresh";
    private const string Path = "/api/auth";

    public static void Set(HttpResponse response, string token, DateTimeOffset expires, bool secure) =>
        response.Cookies.Append(Name, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Strict,
            Path = Path,
            Expires = expires,
            IsEssential = true,
        });

    public static void Clear(HttpResponse response, bool secure) =>
        response.Cookies.Delete(Name, new CookieOptions { Path = Path, Secure = secure, SameSite = SameSiteMode.Strict, HttpOnly = true });

    public static string? Read(HttpRequest request) => request.Cookies.TryGetValue(Name, out var v) ? v : null;
}
