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
    /// <param name="gear">Stage 7 — direct bonuses from equipment and sets, added as an "equipment" part.</param>
    public static IReadOnlyList<DerivedValue> Compute(IReadOnlyDictionary<string, int> stats, int level, DerivedBalance b,
        IReadOnlyDictionary<string, double>? gear = null)
    {
        int S(string code) => stats.TryGetValue(code, out var v) ? v : 0;
        (string, double) G(string key) => ("equipment", gear is not null && gear.TryGetValue(key, out var v) ? v : 0);
        var list = new List<DerivedValue>
        {
            Make("maxHp", "", null, ("base", b.HpBase), ("END", S("END") * b.HpPerEnd), ("STR", S("STR") * b.HpPerStr), ("level", level * b.HpPerLevel), G("maxHp")),
            Make("maxMp", "", null, ("base", b.MpBase), ("INT", S("INT") * b.MpPerInt), ("level", level * b.MpPerLevel), G("maxMp")),
            Make("physicalDamage", "", null, ("base", b.PhysicalBase), ("STR", S("STR") * b.PhysicalPerStr), G("physicalDamage")),
            Make("skillDamage", "", null, ("INT", S("INT") * b.SkillPerInt), G("skillDamage")),
            Make("defense", "", null, ("END", S("END") * b.DefensePerEnd), G("defense")),
            Make("hitRate", "%", b.HitCap, ("base", b.HitBase), ("PRE", S("PRE") * b.HitPerPre), G("hitRate")),
            Make("dodgeRate", "%", b.DodgeCap, ("base", b.DodgeBase), ("AGI", S("AGI") * b.DodgePerAgi), G("dodgeRate")),
            Make("critChance", "%", b.CritCap, ("base", b.CritBase), ("LUK", S("LUK") * b.CritPerLuk), G("critChance")),
            Make("critDamage", "%", null, ("base", b.CritDamageBase), ("PRE", S("PRE") * b.CritDamagePerPre), G("critDamage")),
            Make("attackSpeed", "x", null, ("base", b.AttackSpeedBase), ("AGI", S("AGI") * b.AttackSpeedPerAgi), G("attackSpeed")),
            Make("damageReduction", "%", b.DamageReductionCap, ("END", S("END") * b.DamageReductionPerEnd), G("damageReduction")),
            Make("hpRegen", "/tur", null, ("FLX", S("FLX") * b.HpRegenPerFlx), G("hpRegen")),
            Make("mpRegen", "/tur", null, ("WIL", S("WIL") * b.MpRegenPerWil), G("mpRegen")),
            Make("debuffResist", "%", b.DebuffResistCap, ("FLX", S("FLX") * b.DebuffResistPerFlx), G("debuffResist")),
            Make("streakProtect", "%", b.StreakProtectCap, ("WIL", S("WIL") * b.StreakProtectPerWil), G("streakProtect")),
            Make("marketDiscount", "%", b.DiscountCap, ("CHA", S("CHA") * b.DiscountPerCha), G("marketDiscount")),
            Make("questReward", "%", b.QuestRewardCap, ("CHA", S("CHA") * b.QuestRewardPerCha), G("questReward")),
            Make("lootChance", "%", b.LootCap, ("LUK", S("LUK") * b.LootPerLuk), G("lootChance")),
        };
        return list;
    }

    /// <summary>What one more point of <paramref name="stat"/> changes (allocation preview, İncele screen).</summary>
    public static IReadOnlyList<(string Key, double Delta)> EffectOfOnePoint(string stat, IReadOnlyDictionary<string, int> stats, int level, DerivedBalance b,
        IReadOnlyDictionary<string, double>? gear = null)
    {
        var before = Compute(stats, level, b, gear).ToDictionary(d => d.Key, d => d.Value);
        var plus = new Dictionary<string, int>(stats) { [stat] = (stats.TryGetValue(stat, out var v) ? v : 0) + 1 };
        return Compute(plus, level, b, gear).Select(d => (d.Key, Math.Round(d.Value - before[d.Key], 4)))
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
