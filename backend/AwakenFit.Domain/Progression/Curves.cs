using AwakenFit.Domain.Stats;

namespace AwakenFit.Domain.Progression;

public readonly record struct LevelInfo(int Level, long XpIntoLevel, long XpForNext, long TotalXp, bool IsMax);

/// <summary>§4.4 — the level curve.</summary>
public static class Leveling
{
    /// <summary>XP needed to go from <paramref name="level"/> to level + 1.</summary>
    public static long XpToNext(int level, LevelingBalance b) =>
        Math.Max(1, (long)Math.Round(b.XpBase * Math.Pow(Math.Max(1, level), b.XpExponent)));

    /// <summary>Total XP needed to reach <paramref name="level"/> from level 1.</summary>
    public static long TotalXpForLevel(int level, LevelingBalance b)
    {
        long sum = 0;
        for (var l = 1; l < level; l++) sum += XpToNext(l, b);
        return sum;
    }

    public static LevelInfo FromTotalXp(long totalXp, LevelingBalance b)
    {
        totalXp = Math.Max(0, totalXp);
        var level = 1;
        var remaining = totalXp;
        while (level < b.MaxLevel)
        {
            var need = XpToNext(level, b);
            if (remaining < need) return new LevelInfo(level, remaining, need, totalXp, false);
            remaining -= need;
            level++;
        }
        return new LevelInfo(b.MaxLevel, 0, 0, totalXp, true);
    }
}

public readonly record struct StatGrowthInfo(int Value, double ProgressInto, double CostForNext, double TotalProgress);

/// <summary>§4.3 — each stat point costs more than the last: Cost(n) = base × growth^n.</summary>
public static class StatGrowth
{
    public const int MaxTrainingValue = 999;

    public static double Cost(int currentValue, StatGrowthBalance b) => b.CostBase * Math.Pow(b.CostGrowth, currentValue);

    /// <summary>Cumulative progress needed to reach <paramref name="value"/>.</summary>
    public static double TotalCostFor(int value, StatGrowthBalance b)
    {
        double sum = 0;
        for (var n = 0; n < value; n++) sum += Cost(n, b);
        return sum;
    }

    public static StatGrowthInfo FromProgress(double totalProgress, StatGrowthBalance b)
    {
        totalProgress = Math.Max(0, totalProgress);
        var value = 0;
        var remaining = totalProgress;
        while (value < MaxTrainingValue)
        {
            var cost = Cost(value, b);
            // Tolerance so an exact admin-set value is not lost to floating point noise.
            if (remaining + 1e-9 < cost) break;
            remaining -= cost;
            value++;
        }
        return new StatGrowthInfo(value, Math.Max(0, remaining), Cost(value, b), totalProgress);
    }
}

/// <summary>Helpers for the nine-stat dictionaries stored as JSON.</summary>
public static class StatMap
{
    public static readonly IReadOnlyList<string> Codes = Enum.GetNames<StatType>();

    public static Dictionary<string, double> Add(IReadOnlyDictionary<string, double>? a, IReadOnlyDictionary<string, double>? b, double factor = 1)
    {
        var r = new Dictionary<string, double>(a ?? new Dictionary<string, double>());
        foreach (var (k, v) in b ?? new Dictionary<string, double>())
            r[k] = (r.TryGetValue(k, out var x) ? x : 0) + v * factor;
        return r;
    }

    public static string Code(string raw) =>
        Enum.TryParse<StatType>(raw, true, out var s) ? s.ToString() : throw new DomainException($"Unknown stat '{raw}'", "STAT_UNKNOWN");
}
