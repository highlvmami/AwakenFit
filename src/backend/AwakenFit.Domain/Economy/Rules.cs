using System.Security.Cryptography;
using System.Text;
using AwakenFit.Domain.Progression;

namespace AwakenFit.Domain.Economy;

/// <summary>An equipped item with its definition.</summary>
public sealed record EquippedItem(string Key, ItemSpec Spec, int Enhancement);

/// <summary>Stat points and derived bonuses from gear, sets and the pet, by source.</summary>
public sealed record GearTotals(
    IReadOnlyDictionary<string, int> EquipmentStats,
    IReadOnlyDictionary<string, double> Bonuses,
    IReadOnlyDictionary<string, int> CompanionStats,
    IReadOnlyList<SetProgress> Sets)
{
    public static GearTotals Empty => new(new Dictionary<string, int>(), new Dictionary<string, double>(), new Dictionary<string, int>(), []);
}

/// <summary>K3 — "2/4 pieces", with the tiers that are on.</summary>
public sealed record SetProgress(string Key, int Equipped, int Total, IReadOnlyList<int> ActiveTiers);

public static class Gear
{
    /// <summary>C3 — an item's stat after enhancement: base × (1 + level × per-level share), rounded away from zero.</summary>
    public static int EnhancedStat(int value, int enhancement, EconomyBalance b) =>
        value == 0 ? 0 : (int)(Math.Sign(value) * Math.Ceiling(Math.Abs(value) * (1 + enhancement * b.EnhanceStatPerLevel) - 1e-9));

    public static double EnhancedBonus(double value, int enhancement, EconomyBalance b) =>
        Math.Round(value * (1 + enhancement * b.EnhanceStatPerLevel), 2);

    /// <summary>C1 + K3 — everything the worn gear gives. Set bonuses count once per tier reached.</summary>
    public static GearTotals Compute(IReadOnlyList<EquippedItem> equipped, IReadOnlyDictionary<string, SetSpec> sets, EconomyBalance b,
        (CompanionSpec Spec, int Level)? companion = null)
    {
        var stats = new Dictionary<string, int>();
        var bonuses = new Dictionary<string, double>();
        void AddStat(string k, int v) { var c = StatMap.Code(k); stats[c] = (stats.TryGetValue(c, out var x) ? x : 0) + v; }
        void AddBonus(string k, double v) => bonuses[k] = Math.Round((bonuses.TryGetValue(k, out var x) ? x : 0) + v, 2);

        foreach (var item in equipped)
        {
            foreach (var (k, v) in item.Spec.Stats) AddStat(k, EnhancedStat(v, item.Enhancement, b));
            foreach (var (k, v) in item.Spec.Bonuses) AddBonus(k, EnhancedBonus(v, item.Enhancement, b));
        }

        var progress = new List<SetProgress>();
        var keys = equipped.Select(e => e.Key).ToHashSet();
        foreach (var setKey in equipped.Select(e => e.Spec.Set).Where(s => s is not null).Distinct())
        {
            if (!sets.TryGetValue(setKey!, out var set)) continue;
            var count = set.Pieces.Count(keys.Contains);
            var active = set.Tiers.Where(t => count >= t.Pieces).OrderBy(t => t.Pieces).ToList();
            foreach (var t in active)
            {
                foreach (var (k, v) in t.Stats) AddStat(k, v);
                foreach (var (k, v) in t.Bonuses) AddBonus(k, v);
            }
            progress.Add(new SetProgress(setKey!, count, set.Pieces.Count, active.Select(t => t.Pieces).ToList()));
        }

        var pet = new Dictionary<string, int>();
        if (companion is { } c)
        {
            var points = CompanionBonus(c.Spec, c.Level);
            if (points > 0) pet[StatMap.Code(c.Spec.Stat)] = points;
            if (points > 0 && c.Spec.MaxBonus > 0)
                foreach (var (k, v) in c.Spec.Bonuses) AddBonus(k, Math.Round(v * points / c.Spec.MaxBonus, 2));
        }
        return new GearTotals(stats, bonuses, pet, progress);
    }

    /// <summary>C5 — the pet's level follows the user's XP since adoption on the normal level curve.</summary>
    public static int CompanionLevel(long userTotalXp, long xpStart, LevelingBalance b) =>
        Leveling.FromTotalXp(Math.Max(0, userTotalXp - xpStart), b).Level;

    public static int CompanionBonus(CompanionSpec spec, int level) => Math.Min(spec.MaxBonus, (int)Math.Floor(level * spec.PerLevel + 1e-9));
}

/// <summary>C3 — +1 … +10 with visible odds. A failed attempt keeps the level and uses up the costs.</summary>
public static class Enhancement
{
    public sealed record Cost(int Target, double Chance, long Gold, int Stones);

    public static Cost? Next(int current, Rarity rarity, EconomyBalance b)
    {
        if (current >= b.MaxEnhance) return null;
        var target = current + 1;
        var gold = (long)Math.Round(b.EnhanceGoldBase * b.RarityFactors[(int)rarity] * target);
        return new Cost(target, b.EnhanceRates[current], gold, b.EnhanceStones[current]);
    }

    /// <summary><paramref name="roll"/> is uniform in [0, 1).</summary>
    public static bool Succeeds(Cost cost, double roll) => roll * 100 < cost.Chance;
}

/// <summary>C2 — chest odds and rolls. LUK's loot chance multiplies the weight of rarer entries.</summary>
public static class Loot
{
    public sealed record Odds(string Item, Rarity Rarity, double Percent, int Min, int Max);
    public sealed record Drop(string Item, int Quantity);
    public sealed record Opening(long Gold, long Diamonds, IReadOnlyList<Drop> Items);

    /// <summary>Weight × (1 + lootChance% / 100 × rarity index × factor): commons never change, mythics gain most.</summary>
    public static double Weight(DropEntry e, Rarity rarity, double lootChancePercent, EconomyBalance b) =>
        e.Weight * (1 + lootChancePercent / 100 * (int)rarity * b.LuckRarityFactor);

    public static IReadOnlyList<Odds> Chances(DropTable table, Func<string, Rarity> rarityOf, double lootChancePercent, EconomyBalance b)
    {
        var weights = table.Entries.Select(e => (Entry: e, Rarity: rarityOf(e.Item), W: Weight(e, rarityOf(e.Item), lootChancePercent, b))).ToList();
        var total = weights.Sum(w => w.W);
        return weights.Select(w => new Odds(w.Entry.Item, w.Rarity, total <= 0 ? 0 : Math.Round(w.W / total * 100, 2), w.Entry.Min, w.Entry.Max)).ToList();
    }

    /// <summary>Rolls a chest with a seeded generator, so a disputed opening can be replayed.</summary>
    public static Opening Open(DropTable table, Func<string, Rarity> rarityOf, double lootChancePercent, EconomyBalance b, int seed)
    {
        var rng = new Random(seed);
        long Between(long min, long max) => max <= min ? min : min + (long)Math.Floor(rng.NextDouble() * (max - min + 1));
        var gold = Between(table.GoldMin, table.GoldMax);
        var diamonds = Between(table.DiamondsMin, table.DiamondsMax);
        var drops = new List<Drop>();
        var weights = table.Entries.Select(e => (Entry: e, W: Weight(e, rarityOf(e.Item), lootChancePercent, b))).ToList();
        var total = weights.Sum(w => w.W);
        for (var i = 0; i < table.Rolls && total > 0; i++)
        {
            var target = rng.NextDouble() * total;
            var pick = weights[^1].Entry;
            double acc = 0;
            foreach (var w in weights)
            {
                acc += w.W;
                if (target < acc) { pick = w.Entry; break; }
            }
            drops.Add(new Drop(pick.Item, (int)Between(pick.Min, pick.Max)));
        }
        var merged = drops.GroupBy(d => d.Item).Select(g => new Drop(g.Key, g.Sum(d => d.Quantity))).ToList();
        return new Opening(gold, diamonds, merged);
    }
}

/// <summary>E2 — daily rotation and prices.</summary>
public static class Market
{
    public sealed record Price(long Gold, long Diamonds);

    /// <summary>Same rotation for everyone on the same calendar day.</summary>
    public static List<string> Rotation(IReadOnlyList<(string Key, int Weight)> pool, DateOnly day, int size)
    {
        var left = pool.Where(p => p.Weight > 0).OrderBy(p => p.Key, StringComparer.Ordinal).ToList();
        var picked = new List<string>();
        for (var i = 0; i < size && left.Count > 0; i++)
        {
            var total = left.Sum(p => p.Weight);
            var target = Roll($"market-rotation|{day:yyyy-MM-dd}|{i}") * total;
            var idx = 0;
            for (double acc = 0; idx < left.Count - 1; idx++)
            {
                acc += left[idx].Weight;
                if (target < acc) break;
            }
            picked.Add(left[idx].Key);
            left.RemoveAt(idx);
        }
        return picked;
    }

    /// <summary>Base price × price multiplier × (1 − rotation discount) × (1 − CHA discount%), at least 1 of each currency used.</summary>
    public static Price PriceFor(OfferSpec offer, bool inRotation, double chaDiscountPercent, EconomyBalance b)
    {
        var factor = b.PriceMultiplier * (inRotation ? 1 - b.RotationDiscount : 1) * (1 - Math.Clamp(chaDiscountPercent, 0, 90) / 100);
        long Apply(long v) => v == 0 ? 0 : Math.Max(1, (long)Math.Round(v * factor));
        return new Price(Apply(offer.PriceGold), Apply(offer.PriceDiamonds));
    }

    public static long SellPrice(ItemSpec spec, int quantity, EconomyBalance b) => (long)Math.Floor(spec.Value * b.SellRatio) * quantity;

    public static double Roll(string text)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return BitConverter.ToUInt64(bytes, 0) / (double)ulong.MaxValue;
    }
}

/// <summary>J4 — streak shields turn the first missed day inside their window into a kept day.</summary>
public static class Shields
{
    public static HashSet<DateOnly> ProtectedDays(IEnumerable<(DateOnly From, DateOnly Until)> shields, IReadOnlySet<DateOnly> active,
        IReadOnlySet<DateOnly> rest, DateOnly today)
    {
        var saved = new HashSet<DateOnly>();
        foreach (var (from, until) in shields.OrderBy(s => s.From))
            for (var d = from; d <= until && d < today; d = d.AddDays(1))
            {
                if (active.Contains(d) || rest.Contains(d) || saved.Contains(d)) continue;
                saved.Add(d);
                break;
            }
        return saved;
    }
}
