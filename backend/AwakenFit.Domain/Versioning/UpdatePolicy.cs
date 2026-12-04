namespace AwakenFit.Domain.Versioning;

public enum NativeUpdateRequirement
{
    /// <summary>The installed shell is current.</summary>
    None,
    /// <summary>A newer APK exists; the user may postpone it.</summary>
    Optional,
    /// <summary>The installed shell is below the minimum; the app must not continue.</summary>
    Required,
}

/// <summary>Pure decision rules for the version check (spec §3). Mirrored in frontend/src/update/versionPolicy.ts.</summary>
public static class UpdatePolicy
{
    /// <summary>True when the server announces a newer web bundle than the one the client runs.</summary>
    public static bool IsWebUpdateAvailable(string clientWebVersion, string serverWebVersion)
    {
        if (!SemanticVersion.TryParse(serverWebVersion, out var server)) return false;
        if (!SemanticVersion.TryParse(clientWebVersion, out var client)) return true;
        return server > client;
    }

    public static NativeUpdateRequirement EvaluateNative(string installed, string minimum, string latest)
    {
        if (!SemanticVersion.TryParse(installed, out var current)) return NativeUpdateRequirement.None;

        if (SemanticVersion.TryParse(minimum, out var min) && current < min)
            return NativeUpdateRequirement.Required;

        if (SemanticVersion.TryParse(latest, out var max) && current < max)
            return NativeUpdateRequirement.Optional;

        return NativeUpdateRequirement.None;
    }
}
