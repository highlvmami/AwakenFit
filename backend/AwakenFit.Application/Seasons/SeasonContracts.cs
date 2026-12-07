using AwakenFit.Application.Competition;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Seasons;

namespace AwakenFit.Application.Seasons;

public sealed record SeasonDto(Guid Id, string Key, LocalizedText Name, LocalizedText Description, string Icon, string Color, DateTimeOffset StartsAt,
    DateTimeOffset EndsAt, int XpPerTier, IReadOnlyList<SeasonPassTier> Tiers, Reward? RepeatReward)
{
    public static SeasonDto From(Season s) => new(s.Id, s.Key, s.Name, s.Description, s.Icon, s.Color, s.StartsAt, s.EndsAt, s.XpPerTier, s.Tiers, s.RepeatReward);
}

/// <summary>E4 — where the hunter stands on a season's free pass.</summary>
public sealed record SeasonProgressDto(SeasonDto Season, long SeasonXp, int Tier, int Repeats, long XpIntoTier, IReadOnlyList<string> Claimed,
    IReadOnlyList<string> Claimable, DateTimeOffset ClaimUntil, int MaxRepeats);

public sealed record EventQuestProgressDto(string Key, LocalizedText Name, string Icon, EventQuestMetric Metric, double Target, double Progress,
    bool Completed, Reward Reward);

public enum SeasonEventStatus { Upcoming, Running, Ended }

public sealed record SeasonEventDto(Guid Id, string Key, Guid? SeasonId, LocalizedText Name, LocalizedText Description, string Icon, string Color,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, double XpMultiplier, SeasonEventStatus Status, IReadOnlyList<EventQuestProgressDto> Quests, bool Participated);

/// <summary>J5 — the prestige screen.</summary>
public sealed record PrestigeDto(int Prestige, int Level, int RequiredLevel, int MaxPrestige, bool CanPrestige, double XpBonus, double NextXpBonus,
    Reward Reward, long LifetimeXp, IReadOnlyList<PrestigeRecord> History);

public sealed record SeasonsOverviewDto(SeasonProgressDto? Current, IReadOnlyList<SeasonProgressDto> Unclaimed, IReadOnlyList<SeasonEventDto> Events,
    PrestigeDto Prestige);

public sealed record ClaimResultDto(IReadOnlyList<string> Claimed, Reward Total, SeasonProgressDto Season);

public sealed record EventLeaderboardDto(string EventKey, IReadOnlyList<LeaderboardRowDto> Rows, LeaderboardRowDto? Me, int Participants);

public sealed record SaveSeasonRequest(string Key, LocalizedText Name, LocalizedText? Description, string? Icon, string? Color, DateTimeOffset StartsAt,
    DateTimeOffset EndsAt, int XpPerTier, List<SeasonPassTier> Tiers, Reward? RepeatReward);

public sealed record SaveEventRequest(string Key, Guid? SeasonId, LocalizedText Name, LocalizedText? Description, string? Icon, string? Color,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, double XpMultiplier, List<EventQuestSpec> Quests);
