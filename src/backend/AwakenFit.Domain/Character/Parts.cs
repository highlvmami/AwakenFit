using AwakenFit.Domain.Catalog;

namespace AwakenFit.Domain.Character;

public enum UnlockKind { None, Level, Achievement, Rank, Prestige, Event }

/// <summary>When a part (or K7 background/frame) becomes usable.</summary>
public sealed record UnlockRule
{
    public UnlockKind Kind { get; init; }
    public int Level { get; init; }
    /// <summary>Achievement content key; any earned tier counts.</summary>
    public string? Achievement { get; init; }
    /// <summary>Hunter rank E..S.</summary>
    public string? Rank { get; init; }
    public int Prestige { get; init; }
    /// <summary>Event key (stage 12).</summary>
    public string? Event { get; init; }

    public void Validate()
    {
        switch (Kind)
        {
            case UnlockKind.Level when Level < 1:
            case UnlockKind.Achievement when string.IsNullOrWhiteSpace(Achievement):
            case UnlockKind.Rank when !HunterRanks.All.Contains(Rank ?? ""):
            case UnlockKind.Prestige when Prestige < 1:
            case UnlockKind.Event when string.IsNullOrWhiteSpace(Event):
                throw new DomainException($"Unlock rule '{Kind}' is incomplete", "CONTENT_INVALID");
        }
    }
}

/// <summary>What the server knows about a user when deciding unlocks.</summary>
public sealed record UnlockContext(int Level, string Rank, IReadOnlySet<string> Achievements, int Prestige, IReadOnlySet<string> Events);

public static class Unlocks
{
    public static bool IsUnlocked(UnlockRule? rule, UnlockContext u) => rule?.Kind switch
    {
        null or UnlockKind.None => true,
        UnlockKind.Level => u.Level >= rule.Level,
        UnlockKind.Achievement => u.Achievements.Contains(rule.Achievement!),
        UnlockKind.Rank => HunterRanks.Index(u.Rank) >= HunterRanks.Index(rule.Rank!),
        UnlockKind.Prestige => u.Prestige >= rule.Prestige,
        UnlockKind.Event => u.Events.Contains(rule.Event!),
        _ => false,
    };
}

/// <summary>
/// One piece of the modular 3D character, stored as "part" content so it can be added in Admin → Content.
/// <see cref="Shape"/> names a renderer in the client (e.g. hair "spiky"); <see cref="Params"/> tune it, so a new
/// variant of an existing shape needs no code.
/// </summary>
public sealed record PartSpec
{

    public LocalizedText Name { get; init; } = new("");
    public string Slot { get; init; } = PartSlots.Hair;
    public string Shape { get; init; } = string.Empty;
    public Dictionary<string, double> Params { get; init; } = new();
    /// <summary>Colour used when the user has not picked one (clothes, backgrounds, frames).</summary>
    public string? Color { get; init; }
    public string? Color2 { get; init; }
    public UnlockRule? Unlock { get; init; }
    /// <summary>Shown to new characters (one per single slot).</summary>
    public bool IsDefault { get; init; }
    /// <summary>Stage 7 — the look of an item (armour, weapon); not offered in the character editor.</summary>
    public bool ItemOnly { get; init; }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name.Tr) || Name.Tr.Length > 60) throw new DomainException("Name is required (max 60)", "CONTENT_INVALID");
        if (!PartSlots.IsKnown(Slot)) throw new DomainException($"Unknown slot '{Slot}'", "CONTENT_INVALID");
        if (string.IsNullOrWhiteSpace(Shape) || Shape.Length > 40) throw new DomainException("Shape is required", "CONTENT_INVALID");
        if ((Color is not null && !CharacterAppearance.IsColor(Color)) || (Color2 is not null && !CharacterAppearance.IsColor(Color2)))
            throw new DomainException("Colours must look like #a1b2c3", "CONTENT_INVALID");
        if (Params.Count > 12 || Params.Values.Any(v => double.IsNaN(v) || Math.Abs(v) > 100))
            throw new DomainException("At most 12 params between -100 and 100", "CONTENT_INVALID");
        Unlock?.Validate();
        if (PartSlots.GearOnly.Contains(Slot) && !ItemOnly) throw new DomainException($"'{Slot}' parts are item looks only", "CONTENT_INVALID");
        if (ItemOnly && IsDefault) throw new DomainException("An item look cannot be a default part", "CONTENT_INVALID");
    }
}

/// <summary>A5 hunter ranks. Until stage 8 brings promotion exams the rank follows level thresholds.</summary>
public static class HunterRanks
{
    public static readonly string[] All = ["E", "D", "C", "B", "A", "S"];

    public static int Index(string rank) => Array.IndexOf(All, rank);
}
