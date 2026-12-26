using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Motivation;

namespace AwakenFit.Application.Motivation;

public sealed record QuestDto(Guid Id, string Kind, LocalizedText Name, LocalizedText Description, string Icon, QuestMetric Metric,
    MetricFilter Filter, double Target, double Progress, string Status, Reward Reward, DateOnly PeriodStart, DateOnly PeriodEnd, Guid? GoalId)
{
    public static QuestDto From(UserQuest q) => new(q.Id, q.Kind.ToString(), q.Name, q.Description, q.Icon, q.Metric, q.Filter, q.Target,
        q.Progress, q.Status.ToString(), q.Reward, q.PeriodStart, q.PeriodEnd, q.GoalId);
}

/// <summary>A10 — the condition stays secret until the quest is done; only the hint is shown.</summary>
public sealed record HiddenQuestDto(Guid Id, bool Done, LocalizedText? Name, LocalizedText? Description, LocalizedText? Hint, string Icon, Reward? Reward);

public sealed record DailyBonusDto(bool Available, int NextDay, int ClaimedDay, IReadOnlyList<Reward> Calendar, DateOnly? LastClaim);

public sealed record StreakDto(int Current, int Longest, double XpMultiplier, double ProtectChance, bool TrainedToday, bool RestToday,
    int RestDaysLeft, int? NextMilestone);

public sealed record EffectDto(string Key, string Kind, double XpMultiplier, double StatMultiplier, double DamageMultiplier, DateTimeOffset? ExpiresAt)
{
    public static EffectDto From(StatusEffect e) => new(e.Key, e.Kind.ToString(), e.XpMultiplier, e.StatMultiplier, e.DamageMultiplier, e.ExpiresAt);
}

public sealed record LockDto(string Feature, LocalizedText Name, int MinLevel, bool Unlocked);

public sealed record TodayDto(
    DateOnly Date,
    int Level,
    double Difficulty,
    long Gold,
    long Diamonds,
    LocalizedText? Message,
    DailyBonusDto Bonus,
    StreakDto Streak,
    IReadOnlyList<QuestDto> Daily,
    IReadOnlyList<QuestDto> Weekly,
    QuestDto? Penalty,
    IReadOnlyList<QuestDto> GoalQuests,
    IReadOnlyList<HiddenQuestDto> Hidden,
    IReadOnlyList<EffectDto> Effects,
    IReadOnlyList<LockDto> Locks,
    double? SleepHours);

public sealed record ClaimBonusResult(int Day, Reward Reward, TodayDto Today);

public sealed record SleepRequest(double Hours);

public sealed record AchievementTierDto(string Tier, double Threshold, Reward Reward, bool Unlocked, DateTimeOffset? UnlockedAt);

public sealed record AchievementDto(Guid Id, string Key, LocalizedText Name, LocalizedText Description, string Icon, string Category,
    QuestMetric Metric, MetricFilter Filter, double Value, bool Secret, IReadOnlyList<AchievementTierDto> Tiers);

public sealed record ChainStepDto(LocalizedText Name, QuestMetric Metric, MetricFilter Filter, double Target, double Value, Reward Reward, bool Done);

public sealed record ChainDto(Guid Id, string Key, LocalizedText Name, LocalizedText Description, string Icon, int MinLevel, bool Locked,
    int CurrentStep, IReadOnlyList<ChainStepDto> Steps);

public sealed record GoalDto(Guid Id, string Title, QuestMetric Metric, MetricFilter Filter, double Target, double Progress, DateOnly StartDay,
    DateOnly Deadline, string Status, DateTimeOffset? CompletedAt)
{
    public static GoalDto From(UserGoal g) => new(g.Id, g.Title, g.Metric, g.Filter, g.Target, g.Progress, g.StartDay, g.Deadline,
        g.Status.ToString(), g.CompletedAt);
}

public sealed record CreateGoalRequest(string Title, QuestMetric Metric, MetricFilter? Filter, double Target, DateOnly Deadline);

public sealed record WeekNumbers(int Workouts, double Minutes, double VolumeKg, double DistanceKm, long Xp, int ActiveDays, int QuestsCompleted);

/// <summary>F3 — "3 workouts this week, +7 STR, legs most, 12% more volume than last week".</summary>
public sealed record WeeklyReportDto(
    DateOnly WeekStart,
    DateOnly WeekEnd,
    WeekNumbers This,
    WeekNumbers Previous,
    IReadOnlyDictionary<string, int> StatGains,
    string? TopMuscle,
    IReadOnlyDictionary<Guid, int> Sports,
    int StreakAtEnd,
    int Records);

public sealed record CalendarDayDto(DateOnly Date, int Workouts, double Minutes, long Xp, int Level);

/// <summary>H7 — contribution calendar.</summary>
public sealed record CalendarDto(DateOnly From, DateOnly To, IReadOnlyList<CalendarDayDto> Days, IReadOnlyList<DateOnly> RestDays);

public sealed record EarnedListDto(IReadOnlyList<EarnedDto> Earned);

// Admin

public sealed record AdminMotivationDto(Guid UserId, double Difficulty, int Rerolls, long Gold, long Diamonds, IReadOnlyList<QuestDto> OpenQuests,
    IReadOnlyList<GoalDto> Goals, int Achievements, int Streak, int LongestStreak);

public sealed record AdminGrantRequest(long Xp, long Gold, long Diamonds, string? Reason);

public sealed record AdminDifficultyRequest(double Difficulty);
