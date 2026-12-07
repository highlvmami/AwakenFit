using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Motivation;

namespace AwakenFit.Domain.Seasons;

/// <summary>E4 — one step of the free season pass. There is no paid track and nothing is sold for real money.</summary>
public sealed record SeasonPassTier
{
    public int Tier { get; init; }
    public Reward Reward { get; init; } = new();
}

/// <summary>
/// F1 / E4 — a season: a dated period with its own free pass. Season XP is what the hunter earned inside the season (counted
/// workout XP plus quest and event rewards), so it follows the ledger like everything else.
/// </summary>
public class Season
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Key { get; private set; } = string.Empty;
    public LocalizedText Name { get; private set; } = new("");
    public LocalizedText Description { get; private set; } = new("");
    public string Icon { get; private set; } = "🌌";
    public string Color { get; private set; } = "#38bdf8";
    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    public int XpPerTier { get; private set; } = 1000;
    public List<SeasonPassTier> Tiers { get; private set; } = new();
    /// <summary>After the last tier, every further <see cref="XpPerTier"/> pays this (up to the setting's limit).</summary>
    public Reward? RepeatReward { get; private set; }
    public DateTimeOffset? AnnouncedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private Season() { }

    public static Season Create(string key, DateTimeOffset now)
    {
        SeasonRules.Key(key);
        return new Season { Key = key, CreatedAt = now };
    }

    public void Update(LocalizedText name, LocalizedText description, string? icon, string? color, DateTimeOffset startsAt, DateTimeOffset endsAt, int xpPerTier,
        List<SeasonPassTier> tiers, Reward? repeatReward)
    {
        if (string.IsNullOrWhiteSpace(name.Tr) || name.Tr.Length > 60) throw new DomainException("Name is required (max 60)", "SEASON_INVALID");
        if (endsAt <= startsAt || endsAt - startsAt > TimeSpan.FromDays(366)) throw new DomainException("A season lasts up to a year", "SEASON_INVALID");
        if (xpPerTier is < 10 or > 1_000_000) throw new DomainException("XP per tier must be 10-1,000,000", "SEASON_INVALID");
        if (tiers.Count is < 1 or > 200) throw new DomainException("1-200 tiers", "SEASON_INVALID");
        var ordered = tiers.OrderBy(t => t.Tier).ToList();
        for (var i = 0; i < ordered.Count; i++)
        {
            if (ordered[i].Tier != i + 1) throw new DomainException("Tiers are numbered 1, 2, 3 … without gaps", "SEASON_INVALID");
            ordered[i].Reward.Validate($"tiers[{i + 1}]");
        }
        repeatReward?.Validate("repeatReward");
        Name = name;
        Description = description;
        Icon = string.IsNullOrWhiteSpace(icon) ? "🌌" : icon.Trim()[..Math.Min(icon.Trim().Length, 16)];
        Color = SeasonRules.Color(color);
        StartsAt = startsAt;
        EndsAt = endsAt;
        XpPerTier = xpPerTier;
        Tiers = ordered;
        RepeatReward = repeatReward;
    }

    public bool IsRunning(DateTimeOffset now) => now >= StartsAt && now < EndsAt;

    public void MarkAnnounced(DateTimeOffset now) => AnnouncedAt ??= now;
}

/// <summary>What an event quest counts (F1).</summary>
public enum EventQuestMetric { Workouts, Minutes, Xp, DistanceKm, ActiveDays, ExerciseReps, SportWorkouts }

/// <summary>F1 — a quest that exists only while its event runs. Completed quests pay out automatically.</summary>
public sealed record EventQuestSpec
{
    public string Key { get; init; } = "";
    public LocalizedText Name { get; init; } = new("");
    public string Icon { get; init; } = "🎯";
    public EventQuestMetric Metric { get; init; }
    public double Target { get; init; } = 1;
    /// <summary>ExerciseReps: the exercise key (e.g. "push-up").</summary>
    public string? ExerciseKey { get; init; }
    /// <summary>SportWorkouts: the sport key (e.g. "running").</summary>
    public string? SportKey { get; init; }
    public Reward Reward { get; init; } = new();
}

/// <summary>
/// F1 — a time-limited special event (winter, new year, summer…): its own quests, an optional XP multiplier for workouts
/// inside the window, a leaderboard, and cosmetics unlocked by taking part (parts with an Event unlock rule).
/// </summary>
public class SeasonEvent
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Key { get; private set; } = string.Empty;
    public Guid? SeasonId { get; private set; }
    public LocalizedText Name { get; private set; } = new("");
    public LocalizedText Description { get; private set; } = new("");
    public string Icon { get; private set; } = "🎉";
    public string Color { get; private set; } = "#f59e0b";
    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    /// <summary>XP of workouts started inside the window is multiplied by this (1 = none).</summary>
    public double XpMultiplier { get; private set; } = 1;
    public List<EventQuestSpec> Quests { get; private set; } = new();
    public DateTimeOffset? AnnouncedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private SeasonEvent() { }

    public static SeasonEvent Create(string key, DateTimeOffset now)
    {
        SeasonRules.Key(key);
        return new SeasonEvent { Key = key, CreatedAt = now };
    }

    public void Update(Guid? seasonId, LocalizedText name, LocalizedText description, string? icon, string? color, DateTimeOffset startsAt,
        DateTimeOffset endsAt, double xpMultiplier, List<EventQuestSpec> quests)
    {
        if (string.IsNullOrWhiteSpace(name.Tr) || name.Tr.Length > 60) throw new DomainException("Name is required (max 60)", "EVENT_INVALID");
        if (endsAt <= startsAt || endsAt - startsAt > TimeSpan.FromDays(92)) throw new DomainException("An event lasts up to 92 days", "EVENT_INVALID");
        if (double.IsNaN(xpMultiplier) || xpMultiplier is < 1 or > 3) throw new DomainException("XP multiplier must be 1-3", "EVENT_INVALID");
        if (quests.Count > 20) throw new DomainException("At most 20 event quests", "EVENT_INVALID");
        foreach (var q in quests)
        {
            SeasonRules.Key(q.Key);
            if (string.IsNullOrWhiteSpace(q.Name.Tr)) throw new DomainException("Quest name is required", "EVENT_INVALID");
            if (double.IsNaN(q.Target) || q.Target is <= 0 or > 1_000_000) throw new DomainException("Quest target must be above 0", "EVENT_INVALID");
            if (q.Metric == EventQuestMetric.ExerciseReps && string.IsNullOrWhiteSpace(q.ExerciseKey))
                throw new DomainException("Choose an exercise for a reps quest", "EVENT_INVALID");
            if (q.Metric == EventQuestMetric.SportWorkouts && string.IsNullOrWhiteSpace(q.SportKey))
                throw new DomainException("Choose a sport for a sport quest", "EVENT_INVALID");
            q.Reward.Validate($"quests[{q.Key}].reward");
        }
        if (quests.Select(q => q.Key).Distinct().Count() != quests.Count) throw new DomainException("Quest keys must be unique", "EVENT_INVALID");
        SeasonId = seasonId;
        Name = name;
        Description = description;
        Icon = string.IsNullOrWhiteSpace(icon) ? "🎉" : icon.Trim()[..Math.Min(icon.Trim().Length, 16)];
        Color = SeasonRules.Color(color);
        StartsAt = startsAt;
        EndsAt = endsAt;
        XpMultiplier = Math.Round(xpMultiplier, 2);
        Quests = quests;
    }

    public bool IsRunning(DateTimeOffset now) => now >= StartsAt && now < EndsAt;

    public void MarkAnnounced(DateTimeOffset now) => AnnouncedAt ??= now;
}

public static class SeasonRules
{
    public static void Key(string key)
    {
        if (string.IsNullOrEmpty(key) || key.Length is < 2 or > 40 || !key.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-'))
            throw new DomainException("Keys are 2-40 characters of a-z, 0-9 and '-'", "SEASON_INVALID");
    }

    public static string Color(string? color)
    {
        var c = string.IsNullOrWhiteSpace(color) ? "#38bdf8" : color.Trim();
        if (c.Length != 7 || c[0] != '#' || !c[1..].All(Uri.IsHexDigit)) throw new DomainException("Colours are #rrggbb", "SEASON_INVALID");
        return c.ToLowerInvariant();
    }

    /// <summary>Tiers reached with this much season XP (capped at the pass's length) and repeat steps beyond it.</summary>
    public static (int Tier, int Repeats, long IntoTier) Progress(long seasonXp, int xpPerTier, int tierCount)
    {
        var steps = Math.Max(0, seasonXp) / xpPerTier;
        var tier = (int)Math.Min(steps, tierCount);
        var repeats = (int)Math.Max(0, steps - tierCount);
        return (tier, repeats, Math.Max(0, seasonXp) % xpPerTier);
    }

    /// <summary>Claim keys a hunter may take now (tiers reached, then repeat steps up to the limit) minus those already taken.</summary>
    public static IReadOnlyList<string> Claimable(long seasonXp, Season s, int maxRepeats, IReadOnlySet<string> claimed)
    {
        var (tier, repeats, _) = Progress(seasonXp, s.XpPerTier, s.Tiers.Count);
        var keys = Enumerable.Range(1, tier).Select(TierKey);
        if (s.RepeatReward is not null) keys = keys.Concat(Enumerable.Range(1, Math.Min(repeats, maxRepeats)).Select(RepeatKey));
        return keys.Where(k => !claimed.Contains(k)).ToList();
    }

    public static string TierKey(int tier) => $"tier-{tier}";
    public static string RepeatKey(int step) => $"repeat-{step}";
}

/// <summary>J5 — one prestige: the level it was reached at, when, and the cycle XP it set aside.</summary>
public sealed record PrestigeRecord(int Prestige, int Level, long Xp, DateTimeOffset At);

public static class PrestigeRules
{
    /// <summary>Permanent bonus: +<paramref name="perPrestige"/> XP for every prestige reached before the workout started.</summary>
    public static double XpMultiplier(IReadOnlyList<PrestigeRecord> history, DateTimeOffset at, double perPrestige) =>
        1 + perPrestige * history.Count(p => p.At <= at);
}

public sealed record PrestigeSettings
{
    /// <summary>Level needed to prestige (0 = the game's max level).</summary>
    public int RequiredLevel { get; init; }
    public int MaxPrestige { get; init; } = 10;
    public double XpBonusPerPrestige { get; init; } = 0.02;
    /// <summary>Paid once per prestige level.</summary>
    public Reward Reward { get; init; } = new() { Diamonds = 50, Gold = 1000 };
}

public sealed record PassSettings
{
    /// <summary>Rewards of a finished season can still be claimed this many days after it ends.</summary>
    public int ClaimGraceDays { get; init; } = 14;
    /// <summary>Repeat rewards after the last tier, per season.</summary>
    public int MaxRepeats { get; init; } = 20;
}

/// <summary>Stage 12 numbers (setting "seasons", Admin → Sezonlar).</summary>
public sealed class SeasonSettings
{
    public const string SettingKey = "seasons";

    public PrestigeSettings Prestige { get; init; } = new();
    public PassSettings Pass { get; init; } = new();

    public void Validate()
    {
        static void Range(string name, double v, double min, double max)
        {
            if (double.IsNaN(v) || v < min || v > max) throw new DomainException($"{name} must be between {min} and {max}", "SEASONS_INVALID");
        }
        Range("prestige.requiredLevel", Prestige.RequiredLevel, 0, 1000);
        Range("prestige.maxPrestige", Prestige.MaxPrestige, 0, 100);
        Range("prestige.xpBonusPerPrestige", Prestige.XpBonusPerPrestige, 0, 1);
        Prestige.Reward.Validate("prestige.reward");
        Range("pass.claimGraceDays", Pass.ClaimGraceDays, 0, 365);
        Range("pass.maxRepeats", Pass.MaxRepeats, 0, 1000);
    }
}
