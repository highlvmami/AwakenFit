using AwakenFit.Domain.Catalog;

namespace AwakenFit.Domain.Settings;

/// <summary>G4 themes, G5 sound and M10 accessibility choices of one user. Synced so every device looks the same.</summary>
public sealed record UiPreferences
{
    public static readonly string[] Themes = ["system", "crimson", "shadow", "emerald"];
    public static readonly string[] TextSizes = ["normal", "large", "xlarge"];
    public static readonly string[] Palettes = ["default", "colorblind"];
    public static readonly string[] MotionModes = ["auto", "reduced", "full"];
    public static readonly string[] GraphicsModes = ["auto", "low", "high"];

    public string Theme { get; init; } = "system";
    /// <summary>M10 — large text mode.</summary>
    public string TextSize { get; init; } = "normal";
    /// <summary>M10 — colour-blind friendly palette (no red/green pairs).</summary>
    public string Palette { get; init; } = "default";
    /// <summary>M10 — "auto" follows prefers-reduced-motion.</summary>
    public string Motion { get; init; } = "auto";
    public bool SoundOn { get; init; } = true;
    public double EffectsVolume { get; init; } = 0.6;
    public bool MusicOn { get; init; }
    public double MusicVolume { get; init; } = 0.3;
    /// <summary>Stage 6 — 3D quality; "low" is the light mode for weak phones, "auto" decides per device.</summary>
    public string Graphics { get; init; } = "auto";

    public void Validate()
    {
        if (!Themes.Contains(Theme) || !TextSizes.Contains(TextSize) || !Palettes.Contains(Palette) || !MotionModes.Contains(Motion)
            || !GraphicsModes.Contains(Graphics))
            throw new DomainException("Unknown appearance option", "UI_INVALID");
        if (EffectsVolume is < 0 or > 1 || MusicVolume is < 0 or > 1)
            throw new DomainException("Volume must be between 0 and 1", "UI_INVALID");
    }
}

/// <summary>Admin-editable defaults for the interface (setting "ui-defaults").</summary>
public sealed record UiDefaults
{
    public const string SettingKey = "ui-defaults";

    /// <summary>What a user gets before choosing anything.</summary>
    public UiPreferences Preferences { get; init; } = new();
    /// <summary>G6 — show the Awakening onboarding to users who have not finished it.</summary>
    public bool OnboardingEnabled { get; init; } = true;
    /// <summary>Spec §11 — shown at first login and in settings.</summary>
    public LocalizedText HealthNotice { get; init; } = new(
        "AwakenFit tıbbi tavsiye vermez. Antrenman sırasında ağrı, baş dönmesi veya rahatsızlık hissedersen hemen dur ve gerekirse bir sağlık uzmanına danış.",
        "AwakenFit does not give medical advice. If you feel pain, dizziness or discomfort while training, stop right away and see a health professional if needed.");

    public void Validate()
    {
        Preferences.Validate();
        if (string.IsNullOrWhiteSpace(HealthNotice.Tr) || HealthNotice.Tr.Length > 1000 || (HealthNotice.En?.Length ?? 0) > 1000)
            throw new DomainException("Health notice must be 1-1000 characters", "UI_INVALID");
    }
}
