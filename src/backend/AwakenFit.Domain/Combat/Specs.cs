using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Economy;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Progression;

namespace AwakenFit.Domain.Combat;

/// <summary>Hunter ranks (A5), lowest first.</summary>
public static class HunterRanks
{
    public static readonly IReadOnlyList<string> All = ["E", "D", "C", "B", "A", "S"];
    public static int Index(string? rank) => Math.Max(0, All.ToList().IndexOf(rank ?? "E"));
    public static bool IsKnown(string? rank) => rank is not null && All.Contains(rank);
    public static string? Next(string rank) => Index(rank) + 1 < All.Count ? All[Index(rank) + 1] : null;

    public static void Require(string? rank, string field)
    {
        if (!IsKnown(rank)) throw new DomainException($"{field}: rank must be one of {string.Join(", ", All)}", "CONTENT_INVALID");
    }
}

/// <summary>Dungeon classes, lowest first: F is below the lowest hunter rank (E).</summary>
public static class DungeonRanks
{
    public static readonly IReadOnlyList<string> All = ["F", "E", "D", "C", "B", "A", "S"];
    public static int Index(string? rank) => Math.Max(0, All.ToList().IndexOf(rank ?? "F"));
    public static bool IsKnown(string? rank) => rank is not null && All.Contains(rank);

    public static void Require(string? rank, string field)
    {
        if (!IsKnown(rank)) throw new DomainException($"{field}: rank must be one of {string.Join(", ", All)}", "CONTENT_INVALID");
    }
}

/// <summary>Combat numbers of an enemy. Percentages are whole numbers (85 = 85 %).</summary>
public sealed record MonsterStats
{
    public double Hp { get; init; } = 100;
    public double Damage { get; init; } = 10;
    public double Defense { get; init; }
    public double HitRate { get; init; } = 85;
    public double DodgeRate { get; init; } = 5;
    public double CritChance { get; init; } = 5;
    public double CritDamage { get; init; } = 150;
    public double AttackSpeed { get; init; } = 1;
    public double DamageReduction { get; init; }

    public void Validate(string field)
    {
        void Range(string name, double v, double min, double max)
        {
            if (double.IsNaN(v) || v < min || v > max) throw new DomainException($"{field}.{name} must be between {min} and {max}", "CONTENT_INVALID");
        }
        Range(nameof(Hp), Hp, 1, 10_000_000);
        Range(nameof(Damage), Damage, 0, 1_000_000);
        Range(nameof(Defense), Defense, 0, 1_000_000);
        Range(nameof(HitRate), HitRate, 0, 100);
        Range(nameof(DodgeRate), DodgeRate, 0, 95);
        Range(nameof(CritChance), CritChance, 0, 100);
        Range(nameof(CritDamage), CritDamage, 100, 1000);
        Range(nameof(AttackSpeed), AttackSpeed, 0.1, 10);
        Range(nameof(DamageReduction), DamageReduction, 0, 90);
    }
}

/// <summary>A monster of the codex (J6), used in gate waves and as bosses.</summary>
public sealed record MonsterSpec
{
    public LocalizedText Name { get; init; } = new("");
    public LocalizedText Description { get; init; } = new("");
    public string Icon { get; init; } = "👹";
    public string Rank { get; init; } = "E";
    public MonsterStats Stats { get; init; } = new();
    /// <summary>Below this HP share the monster enrages and hits harder (0 = never).</summary>
    public double EnrageBelow { get; init; }
    public double EnrageMultiplier { get; init; } = 1.3;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name.Tr)) throw new DomainException("Monster name is required", "CONTENT_INVALID");
        HunterRanks.Require(Rank, "rank");
        Stats.Validate("stats");
        if (EnrageBelow is < 0 or >= 1 || EnrageMultiplier is < 1 or > 5)
            throw new DomainException("Enrage: below in [0, 1), multiplier 1-5", "CONTENT_INVALID");
    }
}

/// <summary>A real-training condition: metric over the last <see cref="Days"/> local days (1 = today).</summary>
public sealed record TrainingRequirement
{
    public QuestMetric Metric { get; init; } = QuestMetric.Workouts;
    public MetricFilter Filter { get; init; } = new();
    public double Target { get; init; } = 1;
    public int Days { get; init; } = 1;

    public void Validate(string field)
    {
        if (QuestMetrics.IsStateMetric(Metric)) throw new DomainException($"{field}: needs a training metric", "CONTENT_INVALID");
        if (Target is <= 0 or > 100_000 || Days is < 1 or > 60) throw new DomainException($"{field}: target > 0, days 1-60", "CONTENT_INVALID");
    }
}

/// <summary>A3 — a gate: real training opens it, waves of monsters are fought automatically with the hunter's stats.</summary>
public sealed record GateSpec
{
    public LocalizedText Name { get; init; } = new("");
    public LocalizedText Description { get; init; } = new("");
    public string Icon { get; init; } = "🌀";
    public string Rank { get; init; } = "E";
    public int MinLevel { get; init; } = 1;
    public TrainingRequirement Requirement { get; init; } = new();
    /// <summary>Monster keys per wave; HP and MP carry over between waves.</summary>
    public List<List<string>> Waves { get; init; } = [];
    public Reward Reward { get; init; } = new();
    /// <summary>How many times it can be cleared per day.</summary>
    public int DailyClears { get; init; } = 1;
    /// <summary>Monster key of the dungeon boss; fought alone as the final wave (empty = no boss wave).</summary>
    public string Boss { get; init; } = "";

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name.Tr)) throw new DomainException("Gate name is required", "CONTENT_INVALID");
        DungeonRanks.Require(Rank, "rank");
        Requirement.Validate("requirement");
        if (Waves.Count is < 1 or > 10 || Waves.Any(w => w.Count is < 1 or > 5 || w.Any(string.IsNullOrWhiteSpace)))
            throw new DomainException("1-10 waves of 1-5 monsters", "CONTENT_INVALID");
        if (MinLevel is < 1 or > 1000 || DailyClears is < 1 or > 10) throw new DomainException("Min level 1-1000, daily clears 1-10", "CONTENT_INVALID");
        Reward.Validate("reward");
    }
}

/// <summary>A4 — a weekly boss. The boss of the week rotates through the active ones.</summary>
public sealed record BossSpec
{
    public LocalizedText Name { get; init; } = new("");
    public LocalizedText Description { get; init; } = new("");
    public string Icon { get; init; } = "🐉";
    public string Rank { get; init; } = "C";
    public MonsterStats Stats { get; init; } = new();
    public double EnrageBelow { get; init; } = 0.3;
    public double EnrageMultiplier { get; init; } = 1.3;
    /// <summary>Minions that fight first.</summary>
    public List<string> Minions { get; init; } = [];
    public Reward Reward { get; init; } = new();
    public int MinLevel { get; init; } = 1;
    /// <summary>Weight in the weekly rotation.</summary>
    public int Weight { get; init; } = 10;

    public MonsterSpec AsMonster() => new()
    {
        Name = Name, Description = Description, Icon = Icon, Rank = Rank, Stats = Stats, EnrageBelow = EnrageBelow, EnrageMultiplier = EnrageMultiplier,
    };

    public void Validate()
    {
        AsMonster().Validate();
        if (Minions.Count > 5 || Minions.Any(string.IsNullOrWhiteSpace)) throw new DomainException("At most 5 minions", "CONTENT_INVALID");
        if (Weight is < 0 or > 1000 || MinLevel is < 1 or > 1000) throw new DomainException("Weight 0-1000, min level 1-1000", "CONTENT_INVALID");
        Reward.Validate("reward");
    }
}

/// <summary>A6 — a class chosen at the awakening. Its stats count under the "class" source.</summary>
public sealed record ClassSpec
{
    public LocalizedText Name { get; init; } = new("");
    public LocalizedText Description { get; init; } = new("");
    public string Icon { get; init; } = "⚔️";
    public string Color { get; init; } = "#38bdf8";
    /// <summary>Stats that make this class a good fit (used for the recommendation).</summary>
    public List<string> Primary { get; init; } = [];
    /// <summary>Passive bonuses: flat stats and derived values.</summary>
    public Dictionary<string, int> Stats { get; init; } = new();
    public Dictionary<string, double> Bonuses { get; init; } = new();

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name.Tr)) throw new DomainException("Class name is required", "CONTENT_INVALID");
        if (Primary.Count is < 1 or > 3) throw new DomainException("1-3 primary stats", "CONTENT_INVALID");
        foreach (var p in Primary) StatMap.Code(p);
        BonusRules.Validate(Stats, Bonuses, "class");
    }
}

public enum SkillKind { Active, Passive }
public enum SkillEffect { Damage, Heal, Drain }

/// <summary>A7 — one node of a skill tree. Class null = common skill everyone can learn.</summary>
public sealed record SkillSpec
{
    public LocalizedText Name { get; init; } = new("");
    public LocalizedText Description { get; init; } = new("");
    public string Icon { get; init; } = "✨";
    public string? Class { get; init; }
    public SkillKind Kind { get; init; }
    /// <summary>Row of the tree; a skill of tier n needs one of tier n-1 of the same tree learned.</summary>
    public int Tier { get; init; } = 1;
    public string? Requires { get; init; }
    public int MaxLevel { get; init; } = 5;
    public int MinLevel { get; init; } = 1;
    // Active
    public SkillEffect Effect { get; init; }
    public int MpCost { get; init; } = 10;
    /// <summary>Damage or heal = Power + PowerPerLevel × (level − 1) + skill damage × SkillScale + physical × PhysicalScale.</summary>
    public double Power { get; init; } = 20;
    public double PowerPerLevel { get; init; } = 8;
    public double SkillScale { get; init; } = 1;
    public double PhysicalScale { get; init; }
    public int Cooldown { get; init; } = 2;
    // Passive: per skill level.
    public Dictionary<string, int> Stats { get; init; } = new();
    public Dictionary<string, double> Bonuses { get; init; } = new();

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name.Tr)) throw new DomainException("Skill name is required", "CONTENT_INVALID");
        if (Tier is < 1 or > 10 || MaxLevel is < 1 or > 20 || MinLevel is < 1 or > 1000) throw new DomainException("Tier 1-10, max level 1-20", "CONTENT_INVALID");
        if (Kind == SkillKind.Active)
        {
            if (MpCost is < 0 or > 10_000 || Cooldown is < 0 or > 20 || Power < 0 || PowerPerLevel < 0 || SkillScale is < 0 or > 10 || PhysicalScale is < 0 or > 10)
                throw new DomainException("Active skill: mp 0-10000, cooldown 0-20, power and scales ≥ 0", "CONTENT_INVALID");
        }
        else BonusRules.Validate(Stats, Bonuses, "skill");
    }
}

public enum TitleUnlockKind { Achievement, Rank, Level, Boss, Codex, Prestige, SeasonChampion }

/// <summary>A9 — a title. Unlocked by an achievement tier, a rank, a level, boss wins or codex completion; one is active.</summary>
public sealed record TitleSpec
{
    public LocalizedText Name { get; init; } = new("");
    public LocalizedText Description { get; init; } = new("");
    public string Icon { get; init; } = "👑";
    public TitleUnlockKind Unlock { get; init; }
    /// <summary>Achievement key (Achievement), rank letter (Rank), or a number as text (Level, Boss wins, Codex %).</summary>
    public string Value { get; init; } = "";
    /// <summary>Achievement tier needed (Bronze, Silver, Gold); empty = any.</summary>
    public string? Tier { get; init; }
    public Dictionary<string, int> Stats { get; init; } = new();
    public Dictionary<string, double> Bonuses { get; init; } = new();

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name.Tr)) throw new DomainException("Title name is required", "CONTENT_INVALID");
        if (string.IsNullOrWhiteSpace(Value)) throw new DomainException("Title unlock value is required", "CONTENT_INVALID");
        if (Unlock is TitleUnlockKind.Rank or TitleUnlockKind.SeasonChampion) HunterRanks.Require(Value, "value");
        if (Unlock is TitleUnlockKind.Level or TitleUnlockKind.Boss or TitleUnlockKind.Codex or TitleUnlockKind.Prestige && !int.TryParse(Value, out _))
            throw new DomainException("Title unlock value must be a number", "CONTENT_INVALID");
        BonusRules.Validate(Stats, Bonuses, "title");
    }
}

/// <summary>J2 — a random event: for a few hours, a matching workout pays more and finishing the target gives a prize.</summary>
public sealed record EventSpec
{
    public LocalizedText Name { get; init; } = new("");
    public LocalizedText Description { get; init; } = new("");
    public string Icon { get; init; } = "🔴";
    public int Weight { get; init; } = 10;
    public double Hours { get; init; } = 2;
    public TrainingRequirement Requirement { get; init; } = new();
    /// <summary>XP multiplier of matching workouts started inside the window.</summary>
    public double XpMultiplier { get; init; } = 2;
    public Reward Reward { get; init; } = new();
    public int MinLevel { get; init; } = 1;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name.Tr)) throw new DomainException("Event name is required", "CONTENT_INVALID");
        if (Weight is < 0 or > 1000 || Hours is < 0.25 or > 48 || XpMultiplier is < 1 or > 5 || MinLevel is < 1 or > 1000)
            throw new DomainException("Weight 0-1000, hours 0.25-48, multiplier 1-5", "CONTENT_INVALID");
        Requirement.Validate("requirement");
        Reward.Validate("reward");
    }
}

public static class BonusRules
{
    public static void Validate(IReadOnlyDictionary<string, int> stats, IReadOnlyDictionary<string, double> bonuses, string field)
    {
        foreach (var (k, v) in stats)
        {
            StatMap.Code(k);
            if (v is < -100 or > 1000) throw new DomainException($"{field}: stat bonus out of range", "CONTENT_INVALID");
        }
        foreach (var (k, v) in bonuses)
        {
            if (!GearBonusKeys.All.Contains(k)) throw new DomainException($"{field}: unknown bonus '{k}'", "CONTENT_INVALID");
            if (double.IsNaN(v) || v is < -1000 or > 100_000) throw new DomainException($"{field}: bonus out of range", "CONTENT_INVALID");
        }
    }
}
