using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Combat;
using AwakenFit.Domain.Motivation;

namespace AwakenFit.Application.Combat;

/// <summary>A fighter as shown on screen. <paramref name="Id"/> is the name used in the battle log ("hero", "w1-2").</summary>
public sealed record UnitDto(string Id, string Key, LocalizedText Name, string Icon, string? Rank, double MaxHp, double MaxMp, double Damage,
    double Defense, double HitRate, double DodgeRate, double CritChance, double AttackSpeed, bool Boss);

public sealed record SkillLabelDto(LocalizedText Name, string Icon);

/// <summary>A fought battle with everything needed to replay it.</summary>
public sealed record BattleDto(Guid Id, string Kind, string SourceKey, LocalizedText Name, string Icon, bool Won, int Turns, DateTimeOffset CreatedAt,
    UnitDto Hero, IReadOnlyList<IReadOnlyList<UnitDto>> Waves, IReadOnlyList<CombatEvent> Log, int HpPotionsUsed, int MpPotionsUsed,
    Reward? Reward, string? RankUp, IReadOnlyDictionary<string, SkillLabelDto> Skills);

public sealed record BattleSummaryDto(Guid Id, string Kind, string SourceKey, LocalizedText Name, string Icon, bool Won, int Turns,
    DateTimeOffset CreatedAt, bool Rewarded);

public sealed record RequirementDto(QuestMetric Metric, MetricFilter Filter, double Target, int Days, double Progress, bool Met);

public sealed record GateDto(string Key, LocalizedText Name, LocalizedText Description, string Icon, string Rank, int MinLevel,
    RequirementDto Requirement, IReadOnlyList<IReadOnlyList<UnitDto>> Waves, Reward Reward, int DailyClears, int ClearsToday, int AttemptsToday,
    int MaxAttempts, string? Blocked, double WinChance, int RankEntriesLeft = 0, int RankEntriesMax = 0);

public sealed record BossDto(string Key, LocalizedText Name, LocalizedText Description, string Icon, string Rank, int MinLevel, UnitDto Unit,
    IReadOnlyList<UnitDto> Minions, Reward Reward, string Week, DateOnly WeekEnds, int AttemptsToday, int AttemptsPerDay, bool WonThisWeek,
    bool WorkoutThisWeek, string? Blocked, double WinChance);

public sealed record ExamDto(string Rank, int MinLevel, RequirementDto Requirement, UnitDto Boss, Reward Reward, int AttemptsToday,
    int AttemptsPerDay, string? Blocked, double WinChance);

public sealed record CombatSkillDto(string Key, LocalizedText Name, string Icon, SkillEffect Effect, int Level, int MpCost, double Amount, int Cooldown);

public sealed record HeroDto(UnitDto Unit, double HpRegen, double MpRegen, IReadOnlyList<CombatSkillDto> Skills, int HpPotions, double HpPotionAmount,
    int MpPotions, double MpPotionAmount, int MaxPotions);

public sealed record EventDto(Guid Id, string Key, LocalizedText Name, LocalizedText Description, string Icon, DateTimeOffset StartsAt,
    DateTimeOffset EndsAt, double XpMultiplier, RequirementDto Requirement, Reward Reward, string Status, bool Seen);

public sealed record CombatOverviewDto(string Rank, string? NextRank, int Level, string? ClassKey, LocalizedText? ClassName, string? ClassIcon,
    string? ClassColor, bool CanAwaken, int AwakeningLevel, string? Title, LocalizedText? TitleName, string? TitleIcon, int SkillPoints, int BossWins,
    HeroDto Hero, IReadOnlyList<GateDto> Gates, BossDto? Boss, ExamDto? Exam, EventDto? Event, IReadOnlyList<BattleSummaryDto> Recent,
    RankPerksDto? Perks = null);

public sealed record RankPerksDto(RankPerk Current, RankPerk? Next, IReadOnlyList<RankPerk> All, string? BoostKind, DateTimeOffset? BoostEndsAt, double BoostFactor);

public sealed record ClassDto(string Key, LocalizedText Name, LocalizedText Description, string Icon, string Color, IReadOnlyList<string> Primary,
    IReadOnlyDictionary<string, int> Stats, IReadOnlyDictionary<string, double> Bonuses, double Score, bool Recommended);

public sealed record ClassesDto(string? Current, bool CanChoose, int AwakeningLevel, int Level, long ChangeCost, long Diamonds,
    IReadOnlyList<ClassDto> Classes);

public sealed record SkillDto(string Key, LocalizedText Name, LocalizedText Description, string Icon, string? Class, SkillKind Kind, int Tier,
    string? Requires, int MaxLevel, int MinLevel, SkillEffect Effect, int MpCost, int Cooldown, int Level, double Amount, double NextAmount,
    IReadOnlyDictionary<string, int> Stats, IReadOnlyDictionary<string, double> Bonuses, string? Blocked, bool Equipped);

public sealed record SkillPointSourcesDto(int Level, int Rank, int Boss);

public sealed record SkillTreeDto(string? ClassKey, int Earned, int Spent, int Free, SkillPointSourcesDto Sources, int MaxEquipped,
    IReadOnlyList<string> Equipped, IReadOnlyList<SkillDto> Skills);

public sealed record TitleDto(string Key, LocalizedText Name, LocalizedText Description, string Icon, TitleUnlockKind Unlock, string Value,
    string? Tier, IReadOnlyDictionary<string, int> Stats, IReadOnlyDictionary<string, double> Bonuses, bool Unlocked, bool Active);

public sealed record TitlesDto(string? Active, IReadOnlyList<TitleDto> Titles);

public sealed record CodexEntryDto(string Key, LocalizedText Name, string Icon, string? Grade, bool Found, DateTimeOffset? FoundAt);

public sealed record CodexCategoryDto(string Kind, int Found, int Total, double Percent, IReadOnlyList<int> Milestones, IReadOnlyList<int> Reached,
    IReadOnlyList<CodexEntryDto> Entries);

public sealed record CodexDto(IReadOnlyList<CodexCategoryDto> Categories, Reward MilestoneReward);

public sealed record AwakenRequest(string ClassKey);
public sealed record EquipSkillsRequest(List<string> Skills);
public sealed record SetTitleRequest(string? Key);

// ---------------------------------------------------------------------------------------------------- admin

public sealed record AdminCombatDto(Guid UserId, string Rank, string? ClassKey, string? Title, IReadOnlyDictionary<string, int> Skills,
    IReadOnlyList<string> Equipped, int SkillPoints, int Wins, int Losses, int CodexFound, IReadOnlyList<BattleSummaryDto> Battles);

public sealed record AdminCombatUpdate(string? Rank, string? ClassKey, bool ClearClass, string? Title, bool ClearTitle, bool ResetSkills, string? Reason);

/// <summary>Balance tester: a real user's hero, or a made-up one with every stat at <paramref name="Stat"/>.</summary>
public sealed record SimulateRequest(string Kind, string? Key, Guid? UserId, int Level = 10, int Stat = 10, int Runs = 200, int Potions = 0);

public sealed record SimulationDto(double WinRate, int Runs, double AverageTurns, double AverageHpLeft, UnitDto Hero,
    IReadOnlyList<IReadOnlyList<UnitDto>> Waves);

public sealed record CombatSourceStatDto(string Kind, string Key, int Fights, int Wins, double WinRate);

/// <summary>Combat activity of the last days for the admin page.</summary>
public sealed record CombatDashboardDto(int Fights, int Wins, IReadOnlyList<CombatSourceStatDto> Sources, IReadOnlyDictionary<string, int> Ranks,
    IReadOnlyDictionary<string, int> Classes, int Events, int EventsCompleted);
