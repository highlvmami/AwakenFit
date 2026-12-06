namespace AwakenFit.Domain.Progression;

/// <summary>
/// Every number of the progression system (spec §4) in one place. Stored as SystemSettings["game-balance"],
/// edited in the admin panel and documented in docs/GAME_DESIGN.md. Defaults below are the starting balance.
/// </summary>
public sealed record GameBalance
{
    public const string SettingKey = "game-balance";

    public LevelingBalance Leveling { get; init; } = new();
    public StatGrowthBalance StatGrowth { get; init; } = new();
    public TrainingPointsBalance Points { get; init; } = new();
    public FatigueBalance Fatigue { get; init; } = new();
    public BonusBalance Bonuses { get; init; } = new();
    public AntiCheatBalance AntiCheat { get; init; } = new();
    public DerivedBalance Derived { get; init; } = new();

    public void Validate()
    {
        Leveling.Validate();
        StatGrowth.Validate();
        Points.Validate();
        Fatigue.Validate();
        Bonuses.Validate();
        AntiCheat.Validate();
        Derived.Validate();
    }

    internal static void Range(string name, double value, double min, double max)
    {
        if (double.IsNaN(value) || value < min || value > max)
            throw new DomainException($"{name} must be between {min} and {max}", "BALANCE_INVALID");
    }
}

/// <summary>§4.4 — XP to reach the next level = XpBase × level^XpExponent.</summary>
public sealed record LevelingBalance
{
    public double XpBase { get; init; } = 100;
    public double XpExponent { get; init; } = 1.5;
    /// <summary>XP per training point.</summary>
    public double XpPerPoint { get; init; } = 5;
    /// <summary>Daily XP ceiling (per local day) against cheating and over-training.</summary>
    public int DailyXpCap { get; init; } = 1500;
    /// <summary>Free stat points granted on each level up.</summary>
    public int PointsPerLevel { get; init; } = 5;
    public int MaxLevel { get; init; } = 100;

    public void Validate()
    {
        GameBalance.Range(nameof(XpBase), XpBase, 1, 100_000);
        GameBalance.Range(nameof(XpExponent), XpExponent, 1, 4);
        GameBalance.Range(nameof(XpPerPoint), XpPerPoint, 0, 1000);
        GameBalance.Range(nameof(DailyXpCap), DailyXpCap, 10, 1_000_000);
        GameBalance.Range(nameof(PointsPerLevel), PointsPerLevel, 0, 100);
        GameBalance.Range(nameof(MaxLevel), MaxLevel, 2, 1000);
    }
}

/// <summary>§4.3 — progress needed for +1 = CostBase × CostGrowth^n (n = current training value).</summary>
public sealed record StatGrowthBalance
{
    public double CostBase { get; init; } = 10;
    public double CostGrowth { get; init; } = 1.08;
    /// <summary>Stat progress per training point (split by the exercise's stat weights).</summary>
    public double ProgressPerPoint { get; init; } = 1;

    public void Validate()
    {
        GameBalance.Range(nameof(CostBase), CostBase, 0.1, 10_000);
        GameBalance.Range(nameof(CostGrowth), CostGrowth, 1, 2);
        GameBalance.Range(nameof(ProgressPerPoint), ProgressPerPoint, 0, 1000);
    }
}

/// <summary>How a workout turns into training points (≈ 1 point per minute of moderate training).</summary>
public sealed record TrainingPointsBalance
{
    public double SetBase { get; init; } = 1;
    public double PerRep { get; init; } = 0.1;
    public double PerBodyweightRep { get; init; } = 0.12;
    /// <summary>Per kg × rep of moved volume.</summary>
    public double PerVolumeKg { get; init; } = 0.001;
    public double PerSetSecond { get; init; } = 1.0 / 30;
    public double PerSetMinute { get; init; } = 0.8;
    public double PerKm { get; init; } = 0.5;
    /// <summary>Warm-up sets count for this share only.</summary>
    public double WarmupSetFactor { get; init; } = 0.3;
    public double SessionPerMinute { get; init; } = 1;
    public double EasyFactor { get; init; } = 0.6;
    public double ModerateFactor { get; init; } = 1;
    public double HardFactor { get; init; } = 1.4;
    /// <summary>RPE factor = RpeBase + RPE × RpePerPoint (RPE 5 → 1.0, RPE 10 → 1.2). No RPE → 1.</summary>
    public double RpeBase { get; init; } = 0.8;
    public double RpePerPoint { get; init; } = 0.04;

    public void Validate()
    {
        foreach (var (n, v) in new[] { (nameof(SetBase), SetBase), (nameof(PerRep), PerRep), (nameof(PerBodyweightRep), PerBodyweightRep),
                     (nameof(PerVolumeKg), PerVolumeKg), (nameof(PerSetSecond), PerSetSecond), (nameof(PerSetMinute), PerSetMinute),
                     (nameof(PerKm), PerKm), (nameof(SessionPerMinute), SessionPerMinute) })
            GameBalance.Range(n, v, 0, 100);
        GameBalance.Range(nameof(WarmupSetFactor), WarmupSetFactor, 0, 1);
        GameBalance.Range(nameof(EasyFactor), EasyFactor, 0, 5);
        GameBalance.Range(nameof(ModerateFactor), ModerateFactor, 0, 5);
        GameBalance.Range(nameof(HardFactor), HardFactor, 0, 5);
        GameBalance.Range(nameof(RpeBase), RpeBase, 0, 2);
        GameBalance.Range(nameof(RpePerPoint), RpePerPoint, 0, 0.2);
    }
}

/// <summary>B6 — per muscle group fatigue 0-100, halving every HalfLifeHours.</summary>
public sealed record FatigueBalance
{
    public double HalfLifeHours { get; init; } = 24;
    /// <summary>Fatigue added to a primary muscle per training point.</summary>
    public double PerPoint { get; init; } = 3;
    public double SecondaryShare { get; init; } = 0.5;
    /// <summary>Fatigue per point for each muscle of a session sport (running → legs).</summary>
    public double SessionPerPoint { get; init; } = 1.5;
    /// <summary>XP multiplier = 1 − fatigue / XpDivisor (spec: 200).</summary>
    public double XpDivisor { get; init; } = 200;
    public int LookbackDays { get; init; } = 7;

    public void Validate()
    {
        GameBalance.Range(nameof(HalfLifeHours), HalfLifeHours, 1, 240);
        GameBalance.Range(nameof(PerPoint), PerPoint, 0, 100);
        GameBalance.Range(nameof(SecondaryShare), SecondaryShare, 0, 1);
        GameBalance.Range(nameof(SessionPerPoint), SessionPerPoint, 0, 100);
        GameBalance.Range(nameof(XpDivisor), XpDivisor, 100, 10_000);
        GameBalance.Range(nameof(LookbackDays), LookbackDays, 1, 30);
    }
}

public sealed record BonusBalance
{
    /// <summary>B6 "Toparlanma bonusu": first workout after at least one full rest day.</summary>
    public double RecoveryMultiplier { get; init; } = 1.1;
    /// <summary>Only when the previous workout was at most this many days ago (no reward for quitting).</summary>
    public int RecoveryMaxGapDays { get; init; } = 3;
    /// <summary>B8 — flat XP for a done warm-up / cool-down, plus INT/FLX progress.</summary>
    public int WarmupXp { get; init; } = 10;
    public int CooldownXp { get; init; } = 10;
    public double RoutineStatProgress { get; init; } = 2;
    /// <summary>B5 — bonus XP per broken personal record.</summary>
    public int PersonalRecordXp { get; init; } = 25;
    public int MaxRecordBonusesPerWorkout { get; init; } = 3;
    /// <summary>E1 — gold per XP earned by training (0.2 → 100 XP gives 20 gold).</summary>
    public double GoldPerXp { get; init; } = 0.2;

    public void Validate()
    {
        GameBalance.Range(nameof(GoldPerXp), GoldPerXp, 0, 10);
        GameBalance.Range(nameof(RecoveryMultiplier), RecoveryMultiplier, 1, 3);
        GameBalance.Range(nameof(RecoveryMaxGapDays), RecoveryMaxGapDays, 2, 30);
        GameBalance.Range(nameof(WarmupXp), WarmupXp, 0, 1000);
        GameBalance.Range(nameof(CooldownXp), CooldownXp, 0, 1000);
        GameBalance.Range(nameof(RoutineStatProgress), RoutineStatProgress, 0, 100);
        GameBalance.Range(nameof(PersonalRecordXp), PersonalRecordXp, 0, 10_000);
        GameBalance.Range(nameof(MaxRecordBonusesPerWorkout), MaxRecordBonusesPerWorkout, 0, 50);
    }
}

/// <summary>B7 — suspicious entries go to the review queue and earn nothing until approved.</summary>
public sealed record AntiCheatBalance
{
    public int MaxDailyRepsPerExercise { get; init; } = 2000;
    public int MaxDailySetsPerExercise { get; init; } = 60;
    /// <summary>Best e1RM / max reps more than this × the previous best is a sudden jump.</summary>
    public double JumpRatio { get; init; } = 1.5;
    /// <summary>Jump detection needs this many earlier sessions of the exercise.</summary>
    public int MinHistoryForJump { get; init; } = 3;
    /// <summary>Used when a distance sport has no own speed limit.</summary>
    public double DefaultMaxSpeedKmh { get; init; } = 40;

    public void Validate()
    {
        GameBalance.Range(nameof(MaxDailyRepsPerExercise), MaxDailyRepsPerExercise, 10, 100_000);
        GameBalance.Range(nameof(MaxDailySetsPerExercise), MaxDailySetsPerExercise, 1, 1000);
        GameBalance.Range(nameof(JumpRatio), JumpRatio, 1.05, 10);
        GameBalance.Range(nameof(MinHistoryForJump), MinHistoryForJump, 1, 100);
        GameBalance.Range(nameof(DefaultMaxSpeedKmh), DefaultMaxSpeedKmh, 1, 200);
    }
}

/// <summary>§4.1 / §4.2 — effect of one stat point and the caps of percentage values.</summary>
public sealed record DerivedBalance
{
    public double HpBase { get; init; } = 100;
    public double HpPerEnd { get; init; } = 10;
    public double HpPerStr { get; init; } = 1;
    public double HpPerLevel { get; init; } = 5;
    public double MpBase { get; init; } = 50;
    public double MpPerInt { get; init; } = 5;
    public double MpPerLevel { get; init; } = 2;
    public double PhysicalBase { get; init; } = 10;
    public double PhysicalPerStr { get; init; } = 2;
    public double SkillPerInt { get; init; } = 1.5;
    public double DefensePerEnd { get; init; } = 0.5;
    public double HitBase { get; init; } = 85;
    public double HitPerPre { get; init; } = 0.4;
    public double HitCap { get; init; } = 99;
    public double DodgeBase { get; init; } = 5;
    public double DodgePerAgi { get; init; } = 0.3;
    public double DodgeCap { get; init; } = 60;
    public double CritBase { get; init; } = 5;
    public double CritPerLuk { get; init; } = 0.2;
    public double CritCap { get; init; } = 75;
    public double CritDamageBase { get; init; } = 150;
    public double CritDamagePerPre { get; init; } = 1;
    public double AttackSpeedBase { get; init; } = 1;
    public double AttackSpeedPerAgi { get; init; } = 0.005;
    public double DamageReductionPerEnd { get; init; } = 0.3;
    public double DamageReductionCap { get; init; } = 70;
    public double HpRegenPerFlx { get; init; } = 0.5;
    public double MpRegenPerWil { get; init; } = 1;
    public double DebuffResistPerFlx { get; init; } = 1;
    public double DebuffResistCap { get; init; } = 75;
    public double StreakProtectPerWil { get; init; } = 1;
    public double StreakProtectCap { get; init; } = 50;
    public double DiscountPerCha { get; init; } = 0.5;
    public double DiscountCap { get; init; } = 30;
    public double QuestRewardPerCha { get; init; } = 1;
    public double QuestRewardCap { get; init; } = 100;
    public double LootPerLuk { get; init; } = 0.5;
    public double LootCap { get; init; } = 100;

    public void Validate()
    {
        foreach (var p in typeof(DerivedBalance).GetProperties())
            GameBalance.Range(p.Name, Convert.ToDouble(p.GetValue(this)), 0, 100_000);
        foreach (var (n, v) in new[] { (nameof(HitCap), HitCap), (nameof(DodgeCap), DodgeCap), (nameof(CritCap), CritCap),
                     (nameof(DamageReductionCap), DamageReductionCap), (nameof(DebuffResistCap), DebuffResistCap),
                     (nameof(StreakProtectCap), StreakProtectCap), (nameof(DiscountCap), DiscountCap) })
            GameBalance.Range(n, v, 0, 100);
    }
}
