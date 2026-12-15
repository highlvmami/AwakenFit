using System.Globalization;
using AwakenFit.Domain.Economy;
using AwakenFit.Domain.Motivation;

namespace AwakenFit.Domain.Combat;

public static class Requirements
{
    /// <summary>How far the hunter is with a training requirement over its window ending today.</summary>
    public static double Progress(TrainingRequirement r, IEnumerable<ActivityFact> facts, DateOnly today, int dawnHour, int nightHour)
    {
        var from = today.AddDays(-(r.Days - 1));
        return Math.Round(MetricEvaluator.Evaluate(r.Metric, r.Filter, facts.Where(f => f.Day >= from && f.Day <= today), null, dawnHour, nightHour), 2);
    }

    public static bool Met(TrainingRequirement r, IEnumerable<ActivityFact> facts, DateOnly today, int dawnHour, int nightHour) =>
        Progress(r, facts, today, dawnHour, nightHour) >= r.Target - 1e-9;
}

public static class Classes
{
    /// <summary>A6 — classes ordered by how well the hunter's strongest stats fit them (average of their primary stats).</summary>
    public static IReadOnlyList<(string Key, double Score)> Recommend(IEnumerable<(string Key, ClassSpec Spec)> classes, IReadOnlyDictionary<string, int> stats) =>
        classes.Select(c => (c.Key, Score: Math.Round(c.Spec.Primary.Average(p => (double)(stats.TryGetValue(p, out var v) ? v : 0)), 1)))
            .OrderByDescending(x => x.Score).ThenBy(x => x.Key, StringComparer.Ordinal).ToList();
}

public static class SkillRules
{
    /// <summary>A7 — points earned: by level, by rank promotions and by weekly boss wins.</summary>
    public static int Earned(int level, string rank, int bossWins, CombatBalance b) =>
        level / b.LevelsPerSkillPoint + HunterRanks.Index(rank) * b.SkillPointsPerRank + bossWins * b.SkillPointsPerBossWin;

    public static int Spent(IReadOnlyDictionary<string, int> learned) => learned.Values.Sum();

    /// <summary>Damage or healing of an active skill at a level.</summary>
    public static double Amount(SkillSpec s, int level, double skillDamage, double physicalDamage) =>
        Math.Round(s.Power + s.PowerPerLevel * Math.Max(0, level - 1) + skillDamage * s.SkillScale + physicalDamage * s.PhysicalScale, 1);

    /// <summary>Why a skill cannot be learned one more level, or null.</summary>
    public static string? Block(string key, SkillSpec s, IReadOnlyDictionary<string, int> learned, string? classKey, int level, int freePoints,
        IReadOnlyDictionary<string, SkillSpec> all)
    {
        var current = learned.TryGetValue(key, out var l) ? l : 0;
        if (current >= s.MaxLevel) return "SKILL_MAX";
        if (s.Class is not null && s.Class != classKey) return "SKILL_CLASS";
        if (level < s.MinLevel) return "SKILL_LEVEL";
        if (freePoints <= 0) return "SKILL_POINTS";
        if (s.Requires is { } req && !(learned.TryGetValue(req, out var r) && r > 0)) return "SKILL_REQUIRES";
        if (s.Tier > 1 && s.Requires is null)
        {
            var sameTree = all.Where(kv => kv.Value.Class == s.Class && kv.Value.Tier == s.Tier - 1).Select(kv => kv.Key);
            if (!sameTree.Any(k => learned.TryGetValue(k, out var x) && x > 0)) return "SKILL_REQUIRES";
        }
        return null;
    }

    /// <summary>Flat stats and derived bonuses of learned passive skills.</summary>
    public static (Dictionary<string, int> Stats, Dictionary<string, double> Bonuses) Passives(IReadOnlyDictionary<string, int> learned,
        IReadOnlyDictionary<string, SkillSpec> all, string? classKey)
    {
        var stats = new Dictionary<string, int>();
        var bonuses = new Dictionary<string, double>();
        foreach (var (key, lvl) in learned)
        {
            if (!all.TryGetValue(key, out var s) || s.Kind != SkillKind.Passive || (s.Class is not null && s.Class != classKey)) continue;
            foreach (var (k, v) in s.Stats) stats[k] = (stats.TryGetValue(k, out var x) ? x : 0) + v * lvl;
            foreach (var (k, v) in s.Bonuses) bonuses[k] = Math.Round((bonuses.TryGetValue(k, out var x) ? x : 0) + v * lvl, 2);
        }
        return (stats, bonuses);
    }
}

public static class Calendar
{
    public static string IsoWeek(DateOnly day) =>
        $"{ISOWeek.GetYear(day.ToDateTime(TimeOnly.MinValue))}-W{ISOWeek.GetWeekOfYear(day.ToDateTime(TimeOnly.MinValue)):00}";

    public static DateOnly WeekStart(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
}

public static class WeeklyBoss
{
    /// <summary>A4 — the boss of the week: a weighted pick seeded by the week, the same for everyone.</summary>
    public static string? Pick(IReadOnlyList<(string Key, int Weight)> pool, DateOnly day) =>
        Market.Rotation(pool, Calendar.WeekStart(day), 1).FirstOrDefault();
}

public static class RandomEvents
{
    /// <summary>
    /// J2 — whether an event opens for this hunter today, which one and when (local hour with fraction). Seeded by user
    /// and day, so asking twice gives the same answer.
    /// </summary>
    public static (string Key, double StartHour)? Roll(Guid userId, DateOnly day, IReadOnlyList<(string Key, int Weight)> pool, CombatBalance b)
    {
        var seed = $"event|{userId}|{day:yyyy-MM-dd}";
        if (pool.Count == 0 || Market.Roll(seed + "|open") >= b.EventChancePerDay) return null;
        var total = pool.Where(p => p.Weight > 0).Sum(p => p.Weight);
        if (total <= 0) return null;
        var target = Market.Roll(seed + "|which") * total;
        string key = pool[0].Key;
        double acc = 0;
        foreach (var p in pool.Where(p => p.Weight > 0).OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            acc += p.Weight;
            key = p.Key;
            if (target < acc) break;
        }
        var hour = b.EventFromHour + Market.Roll(seed + "|when") * (b.EventUntilHour - b.EventFromHour);
        return (key, Math.Round(hour, 2));
    }
}

/// <summary>What a title check needs to know about the hunter.</summary>
public sealed record TitleContext(IReadOnlyCollection<string> AchievementTiers, string Rank, int Level, int BossWins, double CodexPercent, int Prestige = 0,
    IReadOnlySet<string>? ChampionRanks = null);

public static class Titles
{
    public static bool Unlocked(TitleSpec t, TitleContext c) => t.Unlock switch
    {
        TitleUnlockKind.Achievement => c.AchievementTiers.Contains(string.IsNullOrEmpty(t.Tier) ? t.Value : $"{t.Value}|{t.Tier}")
                                       || (string.IsNullOrEmpty(t.Tier) && c.AchievementTiers.Any(x => x.StartsWith(t.Value + "|", StringComparison.Ordinal))),
        TitleUnlockKind.Rank => HunterRanks.Index(c.Rank) >= HunterRanks.Index(t.Value),
        TitleUnlockKind.Level => c.Level >= int.Parse(t.Value, CultureInfo.InvariantCulture),
        TitleUnlockKind.Boss => c.BossWins >= int.Parse(t.Value, CultureInfo.InvariantCulture),
        TitleUnlockKind.Codex => c.CodexPercent >= int.Parse(t.Value, CultureInfo.InvariantCulture),
        TitleUnlockKind.Prestige => c.Prestige >= int.Parse(t.Value, CultureInfo.InvariantCulture),
        TitleUnlockKind.SeasonChampion => c.ChampionRanks?.Contains(t.Value) == true,
        _ => false,
    };
}

/// <summary>Season-end leaderboard: the top hunter of each rank by season XP earns that rank's champion title.</summary>
public static class SeasonChampions
{
    /// <param name="xp">Season XP of every hunter.</param>
    /// <param name="rankAt">Rank of every hunter when the season ended.</param>
    public static Dictionary<string, Guid> Winners(IReadOnlyDictionary<Guid, long> xp, IReadOnlyDictionary<Guid, string> rankAt) =>
        xp.Where(x => x.Value > 0).GroupBy(x => rankAt.GetValueOrDefault(x.Key, "E")).Where(g => g.Key != "E")
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Value).ThenBy(x => x.Key).First().Key);
}

public static class Codex
{
    public static double Percent(int found, int total) => total <= 0 ? 0 : Math.Round(Math.Min(found, total) * 100.0 / total, 1);

    /// <summary>Milestones reached for a category (percent values).</summary>
    public static IReadOnlyList<int> Reached(double percent, IEnumerable<int> milestones) => milestones.Where(m => percent >= m).OrderBy(m => m).ToList();
}
