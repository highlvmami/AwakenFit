using AwakenFit.Domain.Motivation;

namespace AwakenFit.Domain.Combat;

/// <summary>What a hunter rank gives permanently (percent values), plus its one-time chest and the boost after the exam.</summary>
public sealed record RankPerk
{
    public string Rank { get; init; } = "D";
    public double XpPct { get; init; }
    public double GoldPct { get; init; }
    /// <summary>Extra crit chance in percentage points.</summary>
    public double LuckPct { get; init; }
    public double DamagePct { get; init; }
    public double HpPct { get; init; }
    /// <summary>Extra entries per day for every dungeon class.</summary>
    public int ExtraEntries { get; init; }
    /// <summary>"xp" or "gold": what doubles for the hours after passing the exam.</summary>
    public string BoostKind { get; init; } = "xp";
    /// <summary>Item key of the one-time rank chest (also sold to this rank and above).</summary>
    public string Chest { get; init; } = "";
    /// <summary>Extra reward handed out together with the chest.</summary>
    public Reward Bonus { get; init; } = new();

    public static readonly RankPerk None = new() { Rank = "E" };

    public void Validate()
    {
        if (!HunterRanks.IsKnown(Rank) || Rank == "E") throw new DomainException("Rank perk rank must be D-S", "COMBAT_INVALID");
        foreach (var (name, v) in new[] { ("XpPct", XpPct), ("GoldPct", GoldPct), ("LuckPct", LuckPct), ("DamagePct", DamagePct), ("HpPct", HpPct) })
            if (double.IsNaN(v) || v is < 0 or > 200) throw new DomainException($"{name} must be between 0 and 200", "COMBAT_INVALID");
        if (ExtraEntries is < 0 or > 20) throw new DomainException("Extra entries 0-20", "COMBAT_INVALID");
        if (BoostKind is not ("xp" or "gold")) throw new DomainException("Boost kind must be xp or gold", "COMBAT_INVALID");
        Bonus.Validate($"rank {Rank} bonus");
    }
}

public static class RankPerkRules
{
    public static List<RankPerk> Defaults() =>
    [
        new() { Rank = "D", XpPct = 3, BoostKind = "xp", Chest = "chest-rank-d", Bonus = new Reward { Gold = 200, Diamonds = 3 } },
        new() { Rank = "C", XpPct = 5, GoldPct = 3, DamagePct = 2, BoostKind = "gold", Chest = "chest-rank-c", Bonus = new Reward { Gold = 500, Diamonds = 5 } },
        new() { Rank = "B", XpPct = 8, GoldPct = 5, LuckPct = 5, DamagePct = 4, HpPct = 3, ExtraEntries = 1, BoostKind = "xp", Chest = "chest-rank-b",
            Bonus = new Reward { Gold = 1200, Diamonds = 10 } },
        new() { Rank = "A", XpPct = 10, GoldPct = 8, LuckPct = 6, DamagePct = 6, HpPct = 5, ExtraEntries = 2, BoostKind = "gold", Chest = "chest-rank-a",
            Bonus = new Reward { Gold = 3000, Diamonds = 20 } },
        new() { Rank = "S", XpPct = 15, GoldPct = 10, LuckPct = 8, DamagePct = 10, HpPct = 8, ExtraEntries = 3, BoostKind = "xp", Chest = "chest-rank-s",
            Bonus = new Reward { Gold = 8000, Diamonds = 50 } },
    ];

    /// <summary>The perk of a rank. Rank perks do not stack: a hunter has the perk of the current rank only (each includes the lower ones' values).</summary>
    public static RankPerk For(IReadOnlyList<RankPerk> perks, string? rank) =>
        perks.FirstOrDefault(p => p.Rank == rank) ?? RankPerk.None;

    /// <summary>A hunter's rank at an instant, from the times each exam was passed (everyone starts as E).</summary>
    public static string RankAt(IReadOnlyList<(string Rank, DateTimeOffset At)> passed, DateTimeOffset at) =>
        passed.Where(p => p.At <= at).OrderBy(p => HunterRanks.Index(p.Rank)).Select(p => p.Rank).LastOrDefault() ?? "E";

    /// <summary>1 + percent bonus of the rank held at that time, plus ×factor while the post-exam boost of the given kind runs.</summary>
    public static double Multiplier(IReadOnlyList<RankPerk> perks, IReadOnlyList<(string Rank, DateTimeOffset At)> passed, DateTimeOffset at,
        string kind, double boostFactor, double boostHours)
    {
        var perk = For(perks, RankAt(passed, at));
        var pct = kind == "xp" ? perk.XpPct : perk.GoldPct;
        var m = 1 + pct / 100.0;
        foreach (var (rank, when) in passed)
            if (at >= when && at < when.AddHours(boostHours) && For(perks, rank).BoostKind == kind) m *= boostFactor;
        return m;
    }

    /// <summary>Active boost (kind, ends at), if any.</summary>
    public static (string Kind, DateTimeOffset EndsAt)? ActiveBoost(IReadOnlyList<RankPerk> perks, IReadOnlyList<(string Rank, DateTimeOffset At)> passed,
        DateTimeOffset now, double boostHours)
    {
        foreach (var (rank, when) in passed.OrderByDescending(p => p.At))
            if (now >= when && now < when.AddHours(boostHours)) return (For(perks, rank).BoostKind, when.AddHours(boostHours));
        return null;
    }
}
