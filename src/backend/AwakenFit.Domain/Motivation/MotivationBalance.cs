namespace AwakenFit.Domain.Motivation;

/// <summary>A2 — when the next day opens a Penalty Dungeon.</summary>
public enum PenaltyRule
{
    /// <summary>Not a single daily quest was completed.</summary>
    NoQuestCompleted,
    /// <summary>At least one daily quest was left unfinished.</summary>
    NotAllCompleted,
    /// <summary>No counted workout at all that day.</summary>
    NoWorkout,
}

/// <summary>Every Stage 4 number (spec §6), admin-editable under "Motivation balance". Stored as setting "motivation-balance".</summary>
public sealed record MotivationBalance
{
    public const string SettingKey = "motivation-balance";

    public QuestBalance Quests { get; init; } = new();
    public StreakBalance Streak { get; init; } = new();
    public DailyBonusBalance DailyBonus { get; init; } = new();
    public PenaltyBalance Penalty { get; init; } = new();
    public DifficultyBalance Difficulty { get; init; } = new();
    public EffectBalance Effects { get; init; } = new();
    public TimeOfDayBalance TimeOfDay { get; init; } = new();
    public GoalBalance Goals { get; init; } = new();

    public void Validate()
    {
        Quests.Validate();
        Streak.Validate();
        DailyBonus.Validate();
        Penalty.Validate();
        Difficulty.Validate();
        Effects.Validate();
        TimeOfDay.Validate();
        Goals.Validate();
    }

    internal static void Require(bool ok, string what)
    {
        if (!ok) throw new DomainException($"Motivation balance: {what}", "BALANCE_INVALID");
    }
}

public sealed record QuestBalance
{
    public int DailyCount { get; init; } = 3;
    public int WeeklyCount { get; init; } = 3;

    public void Validate()
    {
        MotivationBalance.Require(DailyCount is >= 1 and <= 10, "daily quest count 1-10");
        MotivationBalance.Require(WeeklyCount is >= 0 and <= 10, "weekly quest count 0-10");
    }
}

public sealed record StreakBalance
{
    /// <summary>XP multiplier grows by this much for each consecutive day after the first.</summary>
    public double XpPerDay { get; init; } = 0.02;
    public double MaxXpBonus { get; init; } = 0.2;
    /// <summary>Rest days the user can declare per ISO week; they keep the streak and skip the penalty.</summary>
    public int RestDaysPerWeek { get; init; } = 1;
    /// <summary>Stat progress for WIL every day the streak continues (spec §4.1: keeping a streak feeds WIL).</summary>
    public double WilPerDay { get; init; } = 0.5;
    public List<StreakMilestone> Milestones { get; init; } =
    [
        new() { Days = 7, Reward = new Reward { Xp = 150, Gold = 100, Stats = new() { ["WIL"] = 5 }, Items = new() { ["chest-wooden"] = 1 } } },
        new() { Days = 30, Reward = new Reward { Xp = 600, Gold = 400, Diamonds = 5, Stats = new() { ["WIL"] = 20 }, Items = new() { ["chest-iron"] = 1 } } },
        new() { Days = 100, Reward = new Reward { Xp = 2000, Gold = 1500, Diamonds = 20, Stats = new() { ["WIL"] = 60 }, BonusPoints = 3, Items = new() { ["chest-golden"] = 1 } } },
    ];

    public void Validate()
    {
        MotivationBalance.Require(XpPerDay is >= 0 and <= 0.5 && MaxXpBonus is >= 0 and <= 2, "streak XP bonus");
        MotivationBalance.Require(RestDaysPerWeek is >= 0 and <= 3, "rest days per week 0-3");
        MotivationBalance.Require(WilPerDay is >= 0 and <= 10, "WIL per day 0-10");
        MotivationBalance.Require(Milestones.All(m => m.Days is >= 2 and <= 3650), "milestone days");
        foreach (var m in Milestones) m.Reward.Validate("milestone");
    }
}

public sealed record StreakMilestone
{
    public int Days { get; init; }
    public Reward Reward { get; init; } = new();
}

/// <summary>Daily login bonus with a 7-day calendar that grows on consecutive days and restarts after a gap.</summary>
public sealed record DailyBonusBalance
{
    public List<Reward> Calendar { get; init; } =
    [
        new() { Xp = 20, Gold = 20, Stats = new() { ["LUK"] = 1 } },
        new() { Xp = 25, Gold = 30, Stats = new() { ["LUK"] = 1 } },
        new() { Xp = 30, Gold = 40, Stats = new() { ["LUK"] = 1 } },
        new() { Xp = 35, Gold = 50, Stats = new() { ["LUK"] = 1.5 } },
        new() { Xp = 40, Gold = 60, Stats = new() { ["LUK"] = 1.5 } },
        new() { Xp = 50, Gold = 80, Stats = new() { ["LUK"] = 2 } },
        new() { Xp = 80, Gold = 120, Diamonds = 3, Stats = new() { ["LUK"] = 3 }, Items = new() { ["chest-iron"] = 1 } },
    ];

    public void Validate()
    {
        MotivationBalance.Require(Calendar.Count is >= 1 and <= 31, "bonus calendar 1-31 days");
        foreach (var r in Calendar) r.Validate("daily bonus");
    }
}

public sealed record PenaltyBalance
{
    public PenaltyRule Rule { get; init; } = PenaltyRule.NoQuestCompleted;
    /// <summary>Stat totals are multiplied by this while the Penalty Dungeon is open (0.95 = −5%).</summary>
    public double StatMultiplier { get; init; } = 0.95;
    /// <summary>An unfinished dungeon closes after this many days so the debuff never sticks forever.</summary>
    public int MaxDays { get; init; } = 3;
    public double BaseMinutes { get; init; } = 15;
    public double MinutesPerLevel { get; init; } = 0.02;
    public Reward ClearReward { get; init; } = new() { Xp = 40, Stats = new() { ["WIL"] = 3 } };

    public void Validate()
    {
        MotivationBalance.Require(StatMultiplier is >= 0.5 and <= 1, "penalty stat multiplier 0.5-1");
        MotivationBalance.Require(MaxDays is >= 1 and <= 14, "penalty max days 1-14");
        MotivationBalance.Require(BaseMinutes is >= 1 and <= 180 && MinutesPerLevel is >= 0 and <= 1, "penalty minutes");
        ClearReward.Validate("penalty reward");
    }
}

/// <summary>H10 — each user has a difficulty factor that follows how they actually do.</summary>
public sealed record DifficultyBalance
{
    public double Min { get; init; } = 0.5;
    public double Max { get; init; } = 2.0;
    public double StepUp { get; init; } = 0.05;
    public double StepDown { get; init; } = 0.1;
    /// <summary>Completion rate at or above which quests get harder.</summary>
    public double RaiseAt { get; init; } = 0.8;
    /// <summary>Completion rate below which quests get easier.</summary>
    public double LowerBelow { get; init; } = 0.34;
    /// <summary>I7 — an average RPE above this blocks raising difficulty.</summary>
    public double HighRpe { get; init; } = 8.5;

    public void Validate()
    {
        MotivationBalance.Require(Min is > 0 and <= 1 && Max is >= 1 and <= 5, "difficulty range");
        MotivationBalance.Require(StepUp is >= 0 and <= 0.5 && StepDown is >= 0 and <= 0.5, "difficulty steps");
        MotivationBalance.Require(RaiseAt is > 0 and <= 1 && LowerBelow is >= 0 and < 1 && LowerBelow < RaiseAt, "difficulty thresholds");
        MotivationBalance.Require(HighRpe is >= 1 and <= 10, "high RPE 1-10");
    }
}

/// <summary>J3 — buffs and debuffs.</summary>
public sealed record EffectBalance
{
    public double RestedSleepHours { get; init; } = 7;
    public double RestedXpBonus { get; init; } = 0.05;
    public double TiredSleepHours { get; init; } = 5;
    public double TiredXpPenalty { get; init; } = 0.05;
    /// <summary>Average fatigue of the trained muscles above which the user is Exhausted.</summary>
    public double ExhaustedFatigue { get; init; } = 60;
    public double ExhaustedDamagePenalty { get; init; } = 0.1;
    public int StreakFireDays { get; init; } = 7;

    public void Validate()
    {
        MotivationBalance.Require(RestedSleepHours is >= 4 and <= 12 && TiredSleepHours is >= 0 and < 8 && TiredSleepHours < RestedSleepHours, "sleep hours");
        MotivationBalance.Require(RestedXpBonus is >= 0 and <= 0.5 && TiredXpPenalty is >= 0 and <= 0.5, "sleep XP effects");
        MotivationBalance.Require(ExhaustedFatigue is >= 10 and <= 100 && ExhaustedDamagePenalty is >= 0 and <= 0.5, "exhausted effect");
        MotivationBalance.Require(StreakFireDays is >= 2 and <= 365, "streak fire days");
    }
}

/// <summary>I12 — dawn and night hunters.</summary>
public sealed record TimeOfDayBalance
{
    public int DawnHour { get; init; } = 6;
    public int NightHour { get; init; } = 23;
    public int BonusXp { get; init; } = 10;
    public double WilProgress { get; init; } = 1;

    public void Validate()
    {
        MotivationBalance.Require(DawnHour is >= 1 and <= 12 && NightHour is >= 18 and <= 23, "dawn/night hours");
        MotivationBalance.Require(BonusXp is >= 0 and <= 500 && WilProgress is >= 0 and <= 20, "dawn/night bonus");
    }
}

/// <summary>F5 — personal goals.</summary>
public sealed record GoalBalance
{
    public int MaxActive { get; init; } = 3;
    public int MaxDays { get; init; } = 365;
    public Reward CompleteReward { get; init; } = new() { Xp = 150, Gold = 100, Stats = new() { ["WIL"] = 5 } };
    public Reward HelperQuestReward { get; init; } = new() { Xp = 25, Gold = 15 };

    public void Validate()
    {
        MotivationBalance.Require(MaxActive is >= 1 and <= 10 && MaxDays is >= 7 and <= 730, "goal limits");
        CompleteReward.Validate("goal reward");
        HelperQuestReward.Validate("goal quest reward");
    }
}
