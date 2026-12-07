namespace AwakenFit.Infrastructure.Auth;

public sealed class JwtOptions
{
    public const string Section = "Jwt";

    public string Issuer { get; set; } = "AwakenFit";
    public string Audience { get; set; } = "AwakenFit";
    /// <summary>HMAC-SHA256 key, at least 32 bytes. Supplied via environment (Jwt__SigningKey), never committed.</summary>
    public string SigningKey { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 30;
}

public sealed class GoogleAuthOptions
{
    public const string Section = "Authentication:Google";
    /// <summary>OAuth client id(s) whose ID tokens are accepted. Empty = Google sign-in not configured.</summary>
    public string[] ClientIds { get; set; } = Array.Empty<string>();
}

public sealed class SeedOptions
{
    public const string Section = "Seed";
    public string? AdminEmail { get; set; }
    public string? AdminUserName { get; set; }
    public string? AdminPassword { get; set; }
    /// <summary>Stage 12 — create the starter season and opening event on first start-up (off in tests).</summary>
    public bool Seasons { get; set; } = true;
}
