using AwakenFit.Domain.Versioning;

namespace AwakenFit.Domain.Operations;

/// <summary>Single-row table holding what <c>GET /api/version</c> returns (spec §3).</summary>
public class AppVersionInfo
{
    public const int SingletonId = 1;

    public int Id { get; private set; } = SingletonId;
    public string WebVersion { get; private set; } = "0.1.0";
    public string MinNativeVersion { get; private set; } = "0.1.0";
    public string LatestNativeVersion { get; private set; } = "0.1.0";
    public string? ApkUrl { get; private set; }
    public string? ApkSha256 { get; private set; }
    public string Changelog { get; private set; } = string.Empty;
    public DateTimeOffset UpdatedAt { get; private set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Called at startup with the version of the web bundle being served. Raises the announced web version when the
    /// deployed bundle is newer, so open clients (and the APK) pick up the new build. Never lowers it.
    /// </summary>
    public bool RaiseWebVersion(string deployed, DateTimeOffset now)
    {
        if (!SemanticVersion.TryParse(deployed, out var next)) return false;
        if (SemanticVersion.TryParse(WebVersion, out var current) && next <= current) return false;
        WebVersion = deployed.Trim();
        UpdatedAt = now;
        return true;
    }

    public void Update(string webVersion, string minNative, string latestNative, string? apkUrl,
        string? apkSha256, string changelog, DateTimeOffset now)
    {
        foreach (var (name, value) in new[] { ("webVersion", webVersion), ("minNativeVersion", minNative), ("latestNativeVersion", latestNative) })
        {
            if (!SemanticVersion.TryParse(value, out _))
                throw new DomainException($"{name} must look like 1.2.3");
        }

        if (SemanticVersion.Parse(minNative) > SemanticVersion.Parse(latestNative))
            throw new DomainException("minNativeVersion cannot be greater than latestNativeVersion");

        if (apkSha256 is { Length: > 0 } && !IsSha256Hex(apkSha256))
            throw new DomainException("apkSha256 must be 64 hex characters");

        WebVersion = webVersion.Trim();
        MinNativeVersion = minNative.Trim();
        LatestNativeVersion = latestNative.Trim();
        ApkUrl = string.IsNullOrWhiteSpace(apkUrl) ? null : apkUrl.Trim();
        ApkSha256 = string.IsNullOrWhiteSpace(apkSha256) ? null : apkSha256.Trim().ToLowerInvariant();
        Changelog = changelog ?? string.Empty;
        UpdatedAt = now;
    }

    private static bool IsSha256Hex(string s) =>
        s.Trim().Length == 64 && s.Trim().All(Uri.IsHexDigit);
}
