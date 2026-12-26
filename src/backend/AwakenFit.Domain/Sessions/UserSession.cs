namespace AwakenFit.Domain.Sessions;

/// <summary>
/// O2 — one signed-in device. Holds the hash (never the raw value) of its current refresh token.
/// Refresh tokens rotate on every use; presenting the previous token again is treated as theft
/// and revokes the session.
/// </summary>
public class UserSession
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public string RefreshTokenHash { get; private set; } = string.Empty;
    public string? PreviousRefreshTokenHash { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset LastSeenAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public string? RevokedReason { get; private set; }

    /// <summary>Human readable device, e.g. "Chrome · Windows" or "AwakenFit Android".</summary>
    public string DeviceName { get; private set; } = "Unknown";
    public string Platform { get; private set; } = "web";
    /// <summary>City/country level only — never a precise location or the raw IP.</summary>
    public string? ApproximateLocation { get; private set; }

    private UserSession() { }

    public static UserSession Start(Guid userId, string refreshTokenHash, DateTimeOffset now, TimeSpan lifetime,
        string deviceName, string platform, string? approximateLocation)
    {
        return new UserSession
        {
            UserId = userId,
            RefreshTokenHash = refreshTokenHash,
            CreatedAt = now,
            LastSeenAt = now,
            ExpiresAt = now + lifetime,
            DeviceName = Truncate(deviceName, 120) ?? "Unknown",
            Platform = Truncate(platform, 20) ?? "web",
            ApproximateLocation = Truncate(approximateLocation, 120),
        };
    }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && now < ExpiresAt;

    public void Rotate(string newRefreshTokenHash, DateTimeOffset now, TimeSpan lifetime)
    {
        if (!IsActive(now)) throw new DomainException("Session is not active");
        PreviousRefreshTokenHash = RefreshTokenHash;
        RefreshTokenHash = newRefreshTokenHash;
        LastSeenAt = now;
        ExpiresAt = now + lifetime;
    }

    public void Touch(DateTimeOffset now) => LastSeenAt = now;

    public void Revoke(DateTimeOffset now, string reason)
    {
        if (RevokedAt is not null) return;
        RevokedAt = now;
        RevokedReason = Truncate(reason, 60);
    }

    private static string? Truncate(string? s, int max) =>
        string.IsNullOrWhiteSpace(s) ? null : (s.Length <= max ? s : s[..max]);
}
