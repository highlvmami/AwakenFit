using AwakenFit.Application.Motivation;
using AwakenFit.Domain.Progression;

namespace AwakenFit.Application.Progression;

public sealed record StatDto(string Code, int Total, int Training, int Allocated, int Equipment, int Title, int Class, int Companion,
    double ProgressInto, double CostForNext, int Effects = 0);

public sealed record DerivedPartDto(string Source, double Amount);

public sealed record DerivedValueDto(string Key, double Value, string Unit, double? Cap, bool Capped, IReadOnlyList<DerivedPartDto> Parts)
{
    public static DerivedValueDto From(DerivedValue d) =>
        new(d.Key, d.Value, d.Unit, d.Cap, d.Capped, d.Parts.Select(p => new DerivedPartDto(p.Source, p.Amount)).ToList());
}

public sealed record ProgressDto(
    Guid UserId,
    int Level,
    long TotalXp,
    long XpIntoLevel,
    long XpForNext,
    bool IsMaxLevel,
    int FreePoints,
    int PointsPerLevel,
    int AcknowledgedLevel,
    long XpToday,
    int DailyXpCap,
    long HeldXp,
    int HeldWorkouts,
    IReadOnlyList<StatDto> Stats,
    IReadOnlyDictionary<string, int> StatsMonthAgo,
    IReadOnlyList<DerivedValueDto> Derived,
    IReadOnlyDictionary<string, IReadOnlyList<StatEffectDto>> PointEffects,
    DateTimeOffset? ResetAt,
    long Gold = 0,
    long Diamonds = 0,
    double StatMultiplier = 1,
    int Prestige = 0,
    long LifetimeXp = 0);

public sealed record RecordHitDto(string Kind, Guid SourceId, string Type, double Value, double Previous);

/// <summary>What a saved workout earned (shown after saving, H3 cinematic and B5 notifications).</summary>
public sealed record RewardSummaryDto(
    bool Counted,
    string? HeldReason,
    double Points,
    long Xp,
    long XpBeforeCap,
    double FatigueMultiplier,
    double RecoveryMultiplier,
    int BonusXp,
    IReadOnlyDictionary<string, double> StatProgress,
    IReadOnlyList<RecordHitDto> Records,
    int LevelBefore,
    int LevelAfter,
    IReadOnlyDictionary<string, int> StatGains,
    int FreePoints,
    double StreakMultiplier = 1,
    double EffectMultiplier = 1,
    IReadOnlyList<EarnedDto>? Earned = null)
{
    public static RewardSummaryDto From(WorkoutReward r, ProgressChange? change) => new(
        r.Counted, r.HeldReason, r.Points, r.Xp, r.XpBeforeCap, r.FatigueMultiplier, r.RecoveryMultiplier, r.BonusXp,
        r.StatProgress, r.Records.Select(h => new RecordHitDto(h.Kind, h.SourceId, h.Type, h.Value, h.Previous)).ToList(),
        change?.LevelBefore ?? 0, change?.LevelAfter ?? 0, change?.StatGains ?? new Dictionary<string, int>(), change?.FreePoints ?? 0,
        r.StreakMultiplier, r.EffectMultiplier, change?.Earned ?? []);
}

public sealed record ProgressChange(int LevelBefore, int LevelAfter, IReadOnlyDictionary<string, int> StatGains, int FreePoints,
    IReadOnlyList<EarnedDto>? Earned = null);

public sealed record AllocateRequest(Dictionary<string, int> Points);

public sealed record AcknowledgeLevelRequest(int Level);

public sealed record StatSourceDto(string Kind, Guid? SourceId, double Amount);

public sealed record StatHistoryPoint(DateOnly Date, int Value);

public sealed record StatEffectDto(string Key, double Delta);

public sealed record StatDetailDto(StatDto Stat, IReadOnlyList<StatEffectDto> EffectPerPoint, IReadOnlyList<StatSourceDto> TopSources,
    IReadOnlyList<StatHistoryPoint> History, double TotalProgress);

public sealed record PersonalRecordDto(string Kind, Guid SourceId, string Type, double Value, DateTimeOffset AchievedAt, Guid WorkoutId);

public sealed record BodyStatusDto(IReadOnlyDictionary<string, double> Fatigue, IReadOnlyDictionary<string, double> WeeklyLoad,
    IReadOnlyDictionary<string, int> WeeklySets, double HalfLifeHours);

public sealed record AdminProgressUpdate(long? TotalXp, Dictionary<string, int>? TrainingStats, int? BonusPoints, string? Reason);

public enum ResetMode { GameOnly, Everything }

public sealed record ResetProgressRequest(ResetMode Mode, string ConfirmUserName);

public sealed record ActivitySnapshot(
    IReadOnlyList<AwakenFit.Domain.Motivation.ActivityFact> Facts,
    AwakenFit.Domain.Motivation.StreakState Streak,
    int Level,
    string? TimeZone,
    DateOnly Today,
    double StreakProtectChance,
    long Gold,
    long Diamonds,
    IReadOnlyList<WorkoutReward> Rewards);
