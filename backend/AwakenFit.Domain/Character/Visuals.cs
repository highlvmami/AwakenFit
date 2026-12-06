namespace AwakenFit.Domain.Character;

/// <summary>Admin-editable numbers for how training shows on the character (setting "character-visuals").</summary>
public sealed record CharacterVisualSettings
{
    public const string SettingKey = "character-visuals";

    /// <summary>H2 — STR at which muscle definition is at its maximum.</summary>
    public int MuscleFullAt { get; init; } = 60;
    /// <summary>H2 — END at which the body glow is at its maximum.</summary>
    public int GlowFullAt { get; init; } = 60;
    /// <summary>H2 — AGI from which speed lines appear, and where they are strongest.</summary>
    public int SpeedFrom { get; init; } = 10;
    public int SpeedFullAt { get; init; } = 60;
    /// <summary>H2 — INT + WIL at which the eyes glow fully.</summary>
    public int EyeGlowFullAt { get; init; } = 80;
    /// <summary>K1 — highest muscle fatigue (0-100) from which the tired animation plays.</summary>
    public double TiredFatigue { get; init; } = 70;
    /// <summary>K1 — hours after a workout during which the character sweats.</summary>
    public double SweatHours { get; init; } = 2;
    /// <summary>K1 — hours after a record during which the character celebrates.</summary>
    public double CelebrateHours { get; init; } = 6;
    /// <summary>K2 — level needed for each rank until stage 8 adds promotion exams (E, D, C, B, A, S).</summary>
    public int[] RankLevels { get; init; } = [1, 10, 20, 35, 50, 70];
    /// <summary>K2 — aura colour per rank (E grey, D green, C blue, B purple, A red, S purple-black).</summary>
    public string[] RankColors { get; init; } = ["#9ca3af", "#22c55e", "#3b82f6", "#a855f7", "#ef4444", "#4c1d95"];
    /// <summary>K5 — saved look slots per user.</summary>
    public int LookSlots { get; init; } = 3;

    public void Validate()
    {
        if (MuscleFullAt < 1 || GlowFullAt < 1 || SpeedFullAt <= SpeedFrom || SpeedFrom < 0 || EyeGlowFullAt < 1)
            throw new DomainException("Stat thresholds must be positive and 'full' above 'from'", "VISUALS_INVALID");
        if (TiredFatigue is < 0 or > 100 || SweatHours is < 0 or > 48 || CelebrateHours is < 0 or > 72)
            throw new DomainException("Fatigue 0-100, sweat 0-48 h, celebrate 0-72 h", "VISUALS_INVALID");
        if (RankLevels.Length != HunterRanks.All.Length || RankColors.Length != HunterRanks.All.Length)
            throw new DomainException("Six rank levels and colours are required", "VISUALS_INVALID");
        if (RankLevels[0] != 1 || RankLevels.Zip(RankLevels.Skip(1)).Any(p => p.Second <= p.First))
            throw new DomainException("Rank levels must start at 1 and increase", "VISUALS_INVALID");
        if (RankColors.Any(c => !CharacterAppearance.IsColor(c)))
            throw new DomainException("Rank colours must look like #a1b2c3", "VISUALS_INVALID");
        if (LookSlots is < 3 or > 10) throw new DomainException("Look slots must be 3-10", "VISUALS_INVALID");
    }
}

public enum CharacterMood { Idle, Tired, Celebrate }

/// <summary>How the character looks right now (H2, K1, K2). Values are 0-1 intensities for the renderer.</summary>
public sealed record CharacterVisualState(
    double Muscle, double Glow, double Speed, double EyeGlow, string Rank, string AuraColor, CharacterMood Mood, bool Sweat);

/// <summary>Inputs for <see cref="CharacterVisuals.Compute"/>.</summary>
public sealed record VisualInput(IReadOnlyDictionary<string, int> Stats, int Level, double MaxFatigue,
    DateTimeOffset? LastWorkoutAt, DateTimeOffset? LastRecordAt, DateTimeOffset Now, string? Rank = null);

public static class CharacterVisuals
{
    public static string RankFor(int level, CharacterVisualSettings s)
    {
        var rank = 0;
        for (var i = 0; i < s.RankLevels.Length; i++)
        {
            if (level >= s.RankLevels[i]) rank = i;
        }
        return HunterRanks.All[rank];
    }

    public static CharacterVisualState Compute(VisualInput i, CharacterVisualSettings s)
    {
        int Stat(string code) => i.Stats.TryGetValue(code, out var v) ? v : 0;
        static double Ratio(double value, double full) => Math.Clamp(value / full, 0, 1);

        // Stage 8: the rank comes from promotion exams (A5); the level table stays as a fallback.
        var rank = i.Rank is { } r0 && HunterRanks.All.Contains(r0) ? r0 : RankFor(i.Level, s);
        var mood = i.LastRecordAt is { } r && i.Now - r <= TimeSpan.FromHours(s.CelebrateHours) ? CharacterMood.Celebrate
            : i.MaxFatigue >= s.TiredFatigue ? CharacterMood.Tired
            : CharacterMood.Idle;
        var sweat = i.LastWorkoutAt is { } w && i.Now - w <= TimeSpan.FromHours(s.SweatHours) && i.Now >= w;
        return new CharacterVisualState(
            Math.Round(Ratio(Stat("STR"), s.MuscleFullAt), 3),
            Math.Round(Ratio(Stat("END"), s.GlowFullAt), 3),
            Math.Round(Ratio(Stat("AGI") - s.SpeedFrom, s.SpeedFullAt - s.SpeedFrom), 3),
            Math.Round(Ratio(Stat("INT") + Stat("WIL"), s.EyeGlowFullAt), 3),
            rank,
            s.RankColors[HunterRanks.Index(rank)],
            mood,
            sweat);
    }
}
