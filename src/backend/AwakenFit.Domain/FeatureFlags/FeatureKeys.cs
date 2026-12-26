namespace AwakenFit.Domain.FeatureFlags;

/// <summary>Flags the code knows about. They are seeded (disabled unless noted) and editable in the admin panel.</summary>
public static class FeatureKeys
{
    /// <summary>G7 — "Sign in with Google" (completed in stage 14).</summary>
    public const string GoogleLogin = "auth.google";

    /// <summary>Self registration. Enabled by default.</summary>
    public const string Registration = "auth.registration";

    /// <summary>In-app APK update flow (spec §3). Enabled by default.</summary>
    public const string NativeSelfUpdate = "update.native-apk";

    /// <summary>R1 — the one-tap "Try the demo" button on the sign-in screen. Off by default (or Demo:Enabled=true).</summary>
    public const string Demo = "auth.demo";
}
