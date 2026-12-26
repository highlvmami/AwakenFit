using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Progression;

namespace AwakenFit.Domain.Motivation;

/// <summary>
/// Admin-managed motivation content (spec §6, §10): quests, achievements, chains, combos, daily system messages and
/// level locks. Each row stores one spec as JSON so admins can add content without code or migrations.
/// </summary>
public static class ContentTypes
{
    public const string Quest = "quest";
    public const string Achievement = "achievement";
    public const string Chain = "chain";
    public const string Combo = "combo";
    public const string Message = "message";
    public const string Lock = "lock";
    /// <summary>Stage 6 — 3D character parts, profile backgrounds and frames.</summary>
    public const string Part = "part";
    /// <summary>Stage 7 — gear, cosmetics, potions, materials, chests and pets.</summary>
    public const string Item = "item";
    /// <summary>K3 — gear sets.</summary>
    public const string Set = "set";
    /// <summary>E2 — market listings.</summary>
    public const string Offer = "offer";
    /// <summary>Stage 8 — monsters (J6), gates (A3), weekly bosses (A4), classes (A6), skills (A7), titles (A9), random events (J2).</summary>
    public const string Monster = "monster";
    public const string Gate = "gate";
    public const string Boss = "boss";
    public const string Class = "class";
    public const string Skill = "skill";
    public const string Title = "title";
    public const string Event = "event";

    public static readonly IReadOnlyList<string> All = [Quest, Achievement, Chain, Combo, Message, Lock, Part, Item, Set, Offer, Monster, Gate, Boss, Class, Skill, Title, Event];

    public static string Normalize(string type) =>
        All.FirstOrDefault(t => t == type?.Trim().ToLowerInvariant()) ?? throw new DomainException($"Unknown content type '{type}'", "CONTENT_TYPE_UNKNOWN");
}

/// <summary>What a quest, achievement or chain step counts.</summary>
public enum QuestMetric
{
    Workouts,
    Minutes,
    Reps,
    Sets,
    VolumeKg,
    DistanceKm,
    DistinctSports,
    /// <summary>Warm-ups plus cool-downs done (B8).</summary>
    Routines,
    Xp,
    /// <summary>I12 — workouts started before the dawn hour (local time).</summary>
    DawnWorkouts,
    /// <summary>I12 — workouts started at or after the night hour (local time).</summary>
    NightWorkouts,
    Records,
    /// <summary>Best single working set (reps) of the filtered exercise.</summary>
    BestSetReps,
    /// <summary>Longest single workout distance.</summary>
    BestDistanceKm,
    /// <summary>Heaviest working set.</summary>
    BestWeightKg,
    ActiveDays,
    CurrentStreak,
    LongestStreak,
    Level,
    PenaltiesCleared,
    QuestsCompleted,
    CombosDone,
}

public static class QuestMetrics
{
    /// <summary>Metrics read from the user's state, not from a list of workouts.</summary>
    public static bool IsStateMetric(QuestMetric m) =>
        m is QuestMetric.CurrentStreak or QuestMetric.LongestStreak or QuestMetric.Level or QuestMetric.PenaltiesCleared
            or QuestMetric.QuestsCompleted or QuestMetric.CombosDone;

    /// <summary>Best-of metrics compare single values instead of summing them.</summary>
    public static bool IsBestMetric(QuestMetric m) => m is QuestMetric.BestSetReps or QuestMetric.BestDistanceKm or QuestMetric.BestWeightKg;
}

/// <summary>Narrows a metric to a sport, exercise, muscle group or sport category. Empty = everything.</summary>
public sealed record MetricFilter
{
    public Guid? SportId { get; init; }
    public Guid? ExerciseId { get; init; }
    public string? Muscle { get; init; }
    public SportCategory? Category { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty => SportId is null && ExerciseId is null && Muscle is null && Category is null;
}

/// <summary>A prize: XP, stat progress, free points, gold and diamonds (E1) and items.</summary>
public sealed record Reward
{
    public long Xp { get; init; }
    public long Gold { get; init; }
    public long Diamonds { get; init; }
    public Dictionary<string, double> Stats { get; init; } = new();
    public int BonusPoints { get; init; }
    /// <summary>Stage 7 — item key → count (chests, potions, stones). Handed out once per grant.</summary>
    public Dictionary<string, int> Items { get; init; } = new();

    public static Reward None => new();

    public void Validate(string field)
    {
        if (Xp is < 0 or > 100_000 || Gold is < 0 or > 1_000_000 || Diamonds is < 0 or > 10_000 || BonusPoints is < 0 or > 50)
            throw new DomainException($"{field}: reward out of range", "CONTENT_INVALID");
        foreach (var (k, v) in Stats)
        {
            StatMap.Code(k);
            if (v is < 0 or > 1000) throw new DomainException($"{field}: stat reward out of range", "CONTENT_INVALID");
        }
        if (Items.Count > 10 || Items.Any(kv => string.IsNullOrWhiteSpace(kv.Key) || kv.Value is < 1 or > 99))
            throw new DomainException($"{field}: at most 10 items, 1-99 each", "CONTENT_INVALID");
    }

    public Reward Scale(double factor) => this with
    {
        Xp = (long)Math.Round(Xp * factor),
        Gold = (long)Math.Round(Gold * factor),
        Stats = Stats.ToDictionary(kv => kv.Key, kv => Math.Round(kv.Value * factor, 2)),
    };
}

public enum QuestKind { Daily, Weekly, Hidden }

/// <summary>Where a hidden quest (A10) looks for its condition.</summary>
public enum QuestWindow { Day, Week, AllTime }

public sealed record QuestSpec
{
    public LocalizedText Name { get; init; } = new("");
    public LocalizedText Description { get; init; } = new("");
    /// <summary>Shown instead of the condition while a hidden quest is still secret.</summary>
    public LocalizedText? Hint { get; init; }
    public string Icon { get; init; } = "📜";
    public QuestKind Kind { get; init; }
    public QuestMetric Metric { get; init; }
    public MetricFilter Filter { get; init; } = new();
    /// <summary>Target at level 1 and difficulty 1 (H10 scales it).</summary>
    public double BaseTarget { get; init; } = 1;
    /// <summary>Relative growth of the target per level above 1 (0.05 = +5% per level).</summary>
    public double TargetPerLevel { get; init; }
    public double MinTarget { get; init; } = 1;
    public double MaxTarget { get; init; } = 100_000;
    /// <summary>Hidden quests only.</summary>
    public QuestWindow Window { get; init; } = QuestWindow.Day;
    public Reward Reward { get; init; } = new();
    /// <summary>J8 — offered only from this level on.</summary>
    public int MinLevel { get; init; } = 1;
    /// <summary>Relative chance to be picked into a daily/weekly set.</summary>
    public int Weight { get; init; } = 10;
    /// <summary>
    /// Offered even when the user has not trained the filtered exercise or sport lately (no-equipment basics such as push-ups).
    /// </summary>
    public bool AlwaysOffered { get; init; }

    public void Validate()
    {
        Check(Name, Description);
        if (BaseTarget <= 0 || MinTarget <= 0 || MaxTarget < MinTarget || TargetPerLevel is < 0 or > 1)
            throw new DomainException("Quest target values are invalid", "CONTENT_INVALID");
        if (MinLevel is < 1 or > 1000 || Weight is < 0 or > 1000) throw new DomainException("Quest level/weight out of range", "CONTENT_INVALID");
        if (Kind != QuestKind.Hidden && QuestMetrics.IsStateMetric(Metric))
            throw new DomainException("Daily/weekly quests need an activity metric", "CONTENT_INVALID");
        Reward.Validate("reward");
    }

    internal static void Check(LocalizedText name, LocalizedText? description)
    {
        LocalizedText.Required(name?.Tr, name?.En, "name", 120);
        LocalizedText.Optional(description?.Tr, description?.En, "description", 400);
    }
}

public enum BadgeTier { Bronze, Silver, Gold }

public sealed record AchievementTier
{
    public BadgeTier Tier { get; init; }
    public double Threshold { get; init; }
    public Reward Reward { get; init; } = new();
}

public sealed record AchievementSpec
{
    public LocalizedText Name { get; init; } = new("");
    public LocalizedText Description { get; init; } = new("");
    public string Icon { get; init; } = "🏅";
    public string Category { get; init; } = "training";
    public QuestMetric Metric { get; init; }
    public MetricFilter Filter { get; init; } = new();
    public List<AchievementTier> Tiers { get; init; } = new();
    /// <summary>Hidden until the first tier is unlocked.</summary>
    public bool Secret { get; init; }

    public void Validate()
    {
        QuestSpec.Check(Name, Description);
        if (Tiers.Count is < 1 or > 3) throw new DomainException("An achievement needs 1-3 tiers", "CONTENT_INVALID");
        double last = 0;
        foreach (var t in Tiers)
        {
            if (t.Threshold <= last) throw new DomainException("Tier thresholds must increase", "CONTENT_INVALID");
            last = t.Threshold;
            t.Reward.Validate("tier reward");
        }
    }
}

public sealed record ChainStep
{
    public LocalizedText Name { get; init; } = new("");
    public QuestMetric Metric { get; init; }
    public MetricFilter Filter { get; init; } = new();
    public double Target { get; init; } = 1;
    public Reward Reward { get; init; } = new();
}

/// <summary>H8 — a sport-specific path (Runner's Road: 1K → 5K → 10K → half marathon).</summary>
public sealed record ChainSpec
{
    public LocalizedText Name { get; init; } = new("");
    public LocalizedText Description { get; init; } = new("");
    public string Icon { get; init; } = "🛤️";
    public List<ChainStep> Steps { get; init; } = new();
    public int MinLevel { get; init; } = 1;

    public void Validate()
    {
        QuestSpec.Check(Name, Description);
        if (Steps.Count is < 1 or > 20) throw new DomainException("A chain needs 1-20 steps", "CONTENT_INVALID");
        foreach (var s in Steps)
        {
            LocalizedText.Required(s.Name?.Tr, s.Name?.En, "step name", 120);
            if (s.Target <= 0) throw new DomainException("Step target must be positive", "CONTENT_INVALID");
            if (QuestMetrics.IsStateMetric(s.Metric)) throw new DomainException("Chain steps need an activity metric", "CONTENT_INVALID");
            s.Reward.Validate("step reward");
        }
    }
}

/// <summary>J1 — bonus for different sports on the same local day.</summary>
public sealed record ComboSpec
{
    public LocalizedText Name { get; init; } = new("");
    public LocalizedText Description { get; init; } = new("");
    public string Icon { get; init; } = "🔗";
    public int MinDistinctSports { get; init; } = 2;
    /// <summary>Every listed category must appear that day (e.g. Strength + Cardio).</summary>
    public List<SportCategory> RequiredCategories { get; init; } = new();
    public Reward Reward { get; init; } = new();

    public void Validate()
    {
        QuestSpec.Check(Name, Description);
        if (MinDistinctSports is < 1 or > 10) throw new DomainException("Distinct sports must be 1-10", "CONTENT_INVALID");
        Reward.Validate("reward");
    }

    public bool Matches(IReadOnlyCollection<(Guid SportId, SportCategory Category)> day) =>
        day.Select(d => d.SportId).Distinct().Count() >= MinDistinctSports
        && RequiredCategories.All(c => day.Any(d => d.Category == c));
}

/// <summary>H4 — one line of "System" flavour per day.</summary>
public sealed record MessageSpec
{
    public LocalizedText Text { get; init; } = new("");
    public int Weight { get; init; } = 10;
    /// <summary>Optional fixed day (yyyy-MM-dd) that always shows this message.</summary>
    public DateOnly? Date { get; init; }

    public void Validate()
    {
        LocalizedText.Required(Text?.Tr, Text?.En, "text", 300);
        if (Weight is < 0 or > 1000) throw new DomainException("Weight out of range", "CONTENT_INVALID");
    }
}

/// <summary>J8 — a feature or content area that opens at a level. Workout logging is never locked.</summary>
public sealed record LockSpec
{
    public string Feature { get; init; } = string.Empty;
    public LocalizedText Name { get; init; } = new("");
    public int MinLevel { get; init; } = 1;

    public static readonly IReadOnlySet<string> NeverLocked = new HashSet<string> { "workouts", "training", "history", "profile" };

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Feature) || Feature.Length > 60) throw new DomainException("Feature key is required", "CONTENT_INVALID");
        if (NeverLocked.Contains(Feature)) throw new DomainException("Workout logging can never be locked", "CONTENT_INVALID");
        LocalizedText.Required(Name?.Tr, Name?.En, "name", 120);
        if (MinLevel is < 1 or > 1000) throw new DomainException("Level out of range", "CONTENT_INVALID");
    }
}

/// <summary>Feature keys the API enforces today; future stages add theirs.</summary>
public static class LockedFeatures
{
    public const string WeeklyQuests = "weekly-quests";
    public const string HiddenQuests = "hidden-quests";
    public const string Chains = "chains";
    public const string Goals = "goals";
    public const string Combos = "combos";
}
