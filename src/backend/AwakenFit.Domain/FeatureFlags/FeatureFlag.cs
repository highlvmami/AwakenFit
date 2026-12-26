namespace AwakenFit.Domain.FeatureFlags;

/// <summary>Who is asking. Anonymous callers have no user id and no roles.</summary>
public sealed record FeatureContext(Guid? UserId, IReadOnlyCollection<string> Roles)
{
    public static FeatureContext Anonymous { get; } = new(null, Array.Empty<string>());
}

/// <summary>
/// O6 — a feature flag with staged rollout. Evaluation order:
/// disabled → off; explicit user allow-list → on; role allow-list → on;
/// otherwise a stable per-user bucket (0..99) is compared to <see cref="RolloutPercent"/>.
/// </summary>
public class FeatureFlag
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Key { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public bool Enabled { get; private set; }
    public int RolloutPercent { get; private set; } = 100;
    public List<string> AllowedRoles { get; private set; } = new();
    public List<Guid> AllowedUserIds { get; private set; } = new();
    public DateTimeOffset UpdatedAt { get; private set; } = DateTimeOffset.UtcNow;

    private FeatureFlag() { }

    public static FeatureFlag Create(string key, string description, bool enabled = false, int rolloutPercent = 100)
    {
        var flag = new FeatureFlag { Key = NormalizeKey(key) };
        flag.Update(description, enabled, rolloutPercent, Array.Empty<string>(), Array.Empty<Guid>(), DateTimeOffset.UtcNow);
        return flag;
    }

    public void Update(string description, bool enabled, int rolloutPercent,
        IEnumerable<string> allowedRoles, IEnumerable<Guid> allowedUserIds, DateTimeOffset now)
    {
        if (rolloutPercent is < 0 or > 100)
            throw new DomainException("rolloutPercent must be between 0 and 100");

        Description = description?.Trim() ?? string.Empty;
        Enabled = enabled;
        RolloutPercent = rolloutPercent;
        AllowedRoles = allowedRoles.Where(r => !string.IsNullOrWhiteSpace(r)).Select(r => r.Trim()).Distinct().ToList();
        AllowedUserIds = allowedUserIds.Distinct().ToList();
        UpdatedAt = now;
    }

    /// <summary>
    /// When a role or user allow-list is set, the flag is restricted to that audience
    /// (plus the percentage rollout among everyone else only if no audience restriction exists).
    /// </summary>
    public bool IsEnabledFor(FeatureContext context)
    {
        if (!Enabled) return false;

        if (context.UserId is { } uid && AllowedUserIds.Contains(uid)) return true;
        if (AllowedRoles.Count > 0 && context.Roles.Any(r => AllowedRoles.Contains(r, StringComparer.OrdinalIgnoreCase))) return true;

        var restricted = AllowedRoles.Count > 0 || AllowedUserIds.Count > 0;
        if (restricted) return false;

        if (RolloutPercent >= 100) return true;
        if (RolloutPercent <= 0) return false;

        // Anonymous users have no stable identity, so partial rollouts exclude them.
        if (context.UserId is not { } id) return false;
        return Bucket(Key, id) < RolloutPercent;
    }

    /// <summary>Stable 0..99 bucket so a user keeps the same answer as the percentage grows.</summary>
    public static int Bucket(string key, Guid userId)
    {
        const uint offset = 2166136261, prime = 16777619;
        var hash = offset;
        foreach (var b in System.Text.Encoding.UTF8.GetBytes(key + ":" + userId.ToString("N")))
        {
            hash ^= b;
            hash *= prime;
        }
        return (int)(hash % 100);
    }

    public static string NormalizeKey(string key)
    {
        var k = (key ?? string.Empty).Trim().ToLowerInvariant();
        if (k.Length is 0 or > 100 || !k.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_'))
            throw new DomainException("Feature key may contain a-z, 0-9, '.', '-', '_' (max 100)");
        return k;
    }
}
