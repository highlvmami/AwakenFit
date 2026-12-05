namespace AwakenFit.Domain.Progression;

/// <summary>One part of a derived value: "base", "level", a stat code, or later "equipment" / "class".</summary>
public sealed record DerivedPart(string Source, double Amount);

public sealed record DerivedValue(string Key, double Value, string Unit, double? Cap, bool Capped, IReadOnlyList<DerivedPart> Parts);

/// <summary>Stat totals by source (spec §4.4 / §4.5: training and level points are kept apart).</summary>
public sealed record StatBreakdown(string Stat, int Training, int Allocated, int Equipment = 0, int Title = 0, int Class = 0, int Companion = 0,
    int Effects = 0)
{
    public int Total => Math.Max(0, Training + Allocated + Equipment + Title + Class + Companion + Effects);

    /// <summary>J3 — a stat multiplier (penalty debuff 0.95) as a whole-point change, rounded towards a loss.</summary>
    public StatBreakdown WithMultiplier(double multiplier)
    {
        var before = Training + Allocated + Equipment + Title + Class + Companion;
        return this with { Effects = multiplier == 1 ? 0 : (int)Math.Floor(before * multiplier) - before };
    }
}

/// <summary>§4.2 — derived combat and economy values with their caps and a per-source breakdown.</summary>
public static class DerivedStats
{
    public static IReadOnlyList<DerivedValue> Compute(IReadOnlyDictionary<string, int> stats, int level, DerivedBalance b)
    {
        int S(string code) => stats.TryGetValue(code, out var v) ? v : 0;
        var list = new List<DerivedValue>
        {
            Make("maxHp", "", null, ("base", b.HpBase), ("END", S("END") * b.HpPerEnd), ("STR", S("STR") * b.HpPerStr), ("level", level * b.HpPerLevel)),
            Make("maxMp", "", null, ("base", b.MpBase), ("INT", S("INT") * b.MpPerInt), ("level", level * b.MpPerLevel)),
            Make("physicalDamage", "", null, ("base", b.PhysicalBase), ("STR", S("STR") * b.PhysicalPerStr)),
            Make("skillDamage", "", null, ("INT", S("INT") * b.SkillPerInt)),
            Make("defense", "", null, ("END", S("END") * b.DefensePerEnd)),
            Make("hitRate", "%", b.HitCap, ("base", b.HitBase), ("PRE", S("PRE") * b.HitPerPre)),
            Make("dodgeRate", "%", b.DodgeCap, ("base", b.DodgeBase), ("AGI", S("AGI") * b.DodgePerAgi)),
            Make("critChance", "%", b.CritCap, ("base", b.CritBase), ("LUK", S("LUK") * b.CritPerLuk)),
            Make("critDamage", "%", null, ("base", b.CritDamageBase), ("PRE", S("PRE") * b.CritDamagePerPre)),
            Make("attackSpeed", "x", null, ("base", b.AttackSpeedBase), ("AGI", S("AGI") * b.AttackSpeedPerAgi)),
            Make("damageReduction", "%", b.DamageReductionCap, ("END", S("END") * b.DamageReductionPerEnd)),
            Make("hpRegen", "/tur", null, ("FLX", S("FLX") * b.HpRegenPerFlx)),
            Make("mpRegen", "/tur", null, ("WIL", S("WIL") * b.MpRegenPerWil)),
            Make("debuffResist", "%", b.DebuffResistCap, ("FLX", S("FLX") * b.DebuffResistPerFlx)),
            Make("streakProtect", "%", b.StreakProtectCap, ("WIL", S("WIL") * b.StreakProtectPerWil)),
            Make("marketDiscount", "%", b.DiscountCap, ("CHA", S("CHA") * b.DiscountPerCha)),
            Make("questReward", "%", b.QuestRewardCap, ("CHA", S("CHA") * b.QuestRewardPerCha)),
            Make("lootChance", "%", b.LootCap, ("LUK", S("LUK") * b.LootPerLuk)),
        };
        return list;
    }

    /// <summary>What one more point of <paramref name="stat"/> changes (allocation preview, İncele screen).</summary>
    public static IReadOnlyList<(string Key, double Delta)> EffectOfOnePoint(string stat, IReadOnlyDictionary<string, int> stats, int level, DerivedBalance b)
    {
        var before = Compute(stats, level, b).ToDictionary(d => d.Key, d => d.Value);
        var plus = new Dictionary<string, int>(stats) { [stat] = (stats.TryGetValue(stat, out var v) ? v : 0) + 1 };
        return Compute(plus, level, b).Select(d => (d.Key, Math.Round(d.Value - before[d.Key], 4)))
            .Where(x => Math.Abs(x.Item2) > 1e-9).ToList();
    }

    private static DerivedValue Make(string key, string unit, double? cap, params (string Source, double Amount)[] parts)
    {
        var raw = parts.Sum(p => p.Amount);
        var capped = cap is { } c && raw > c;
        var value = Math.Round(capped ? cap!.Value : raw, 3);
        return new DerivedValue(key, value, unit, cap, capped,
            parts.Where(p => Math.Abs(p.Amount) > 1e-9).Select(p => new DerivedPart(p.Source, Math.Round(p.Amount, 3))).ToList());
    }
}
