using AwakenFit.Application.Chat;
using AwakenFit.Application.Combat;
using AwakenFit.Application.Social;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Competition;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Workouts;

namespace AwakenFit.Application.Competition;

// ===================================================================================================== guilds (D2, L4, D5)

public sealed record GuildSummaryDto(Guid Id, string Name, string Tag, string Icon, string? Description, GuildJoinPolicy JoinPolicy, int MinLevel,
    int Level, long TotalXp, int Members, int MemberLimit, string? LeaderName);

public sealed record GuildMemberDto(UserCardDto User, GuildRole Role, DateTimeOffset JoinedAt, long ContributedXp, long WeekXp);

public sealed record GuildRequestDto(Guid Id, UserCardDto User, DateTimeOffset CreatedAt);

public sealed record GuildQuestDto(string Key, LocalizedText Name, string Icon, GuildQuestMetric Metric, double Target, double Progress, bool Completed,
    Reward Reward, bool Contributed, bool Rewarded);

public sealed record RaidContributorDto(UserCardDto User, double Damage, int Workouts);

public sealed record GuildRaidDto(Guid Id, string BossKey, LocalizedText Name, string Icon, double MaxHp, double Hp, double Damage,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, BossFightStatus Status, Reward Reward, IReadOnlyList<RaidContributorDto> Contributors, double MyDamage);

public sealed record RaidBossOptionDto(string Key, LocalizedText Name, string Icon, int MinGuildLevel, double Hp, int DurationHours, Reward Reward,
    bool Unlocked);

public sealed record GuildDetailDto(
    GuildSummaryDto Guild,
    long XpIntoLevel,
    long XpForNext,
    GuildRole? MyRole,
    IReadOnlyList<GuildMemberDto> Members,
    IReadOnlyList<GuildRequestDto> Requests,
    IReadOnlyList<GuildQuestDto> Quests,
    string Week,
    GuildRaidDto? Raid,
    IReadOnlyList<GuildRaidDto> PastRaids,
    IReadOnlyList<RaidBossOptionDto> RaidBosses,
    DateTimeOffset? NextRaidAt,
    Guid? ConversationId,
    bool RequestPending,
    DateTimeOffset CreatedAt);

/// <summary>The guild screen: your guild, or what you need to create or find one.</summary>
public sealed record MyGuildDto(GuildDetailDto? Guild, int MinLevelToCreate, long CreateCostGold, int MyLevel, long MyGold,
    IReadOnlyList<Guid> PendingRequestGuildIds, DateTimeOffset? CanJoinAt);

public sealed record SaveGuildRequest(string Name, string Tag, string? Description, string? Icon, GuildJoinPolicy JoinPolicy, int MinLevel = 1);

public sealed record GuildRoleRequest(GuildRole Role);

public sealed record StartRaidRequest(string BossKey);

public sealed record PinMessageRequest(Guid? MessageId);

/// <summary>L4 — the guild room: messages, the pinned one and the names of everyone who wrote.</summary>
public sealed record GuildChatDto(Guid ConversationId, MessageDto? Pinned, IReadOnlyList<MessageDto> Items, bool HasMore,
    IReadOnlyDictionary<Guid, string> Names, bool CanPin, int MaxLength);

// ===================================================================================================== leaderboards (D3, L6)

public sealed record LeaderboardRowDto(int Rank, UserCardDto User, double Value, string? TierKey);

public sealed record LeaderboardDto(LeaderboardCategory Category, LeaderboardPeriod Period, LeaderboardScope Scope, Guid? LeagueId, string? LeagueName,
    DateTimeOffset? From, DateTimeOffset? To, IReadOnlyList<LeaderboardRowDto> Rows, LeaderboardRowDto? Me, int Participants);

public sealed record LeaderboardQuery(LeaderboardCategory Category = LeaderboardCategory.Xp, LeaderboardPeriod Period = LeaderboardPeriod.Week,
    LeaderboardScope Scope = LeaderboardScope.Global, Guid? LeagueId = null);

public sealed record GuildBoardRowDto(int Rank, GuildSummaryDto Guild);

public sealed record LeagueDto(Guid Id, LeagueKind Kind, string Name, Guid? CityId, bool IsActive);

public sealed record AffiliationDto(LeagueDto? School, LeagueDto? City);

public sealed record LeagueOptionsDto(IReadOnlyList<LeagueDto> Schools, IReadOnlyList<LeagueDto> Cities, AffiliationDto Mine);

public sealed record AffiliationRequest(Guid? SchoolId, Guid? CityId);

public sealed record SaveLeagueRequest(LeagueKind Kind, string Name, Guid? CityId, bool IsActive = true);

// ===================================================================================================== PvP (D4)

public sealed record PvpProfileDto(int Rating, int PeakRating, int Wins, int Losses, int Draws, PvpTier Tier, PvpTier? NextTier, int AttacksLeft,
    int RewardedWinsLeft, int MinLevel, bool Eligible, int? LadderRank);

public sealed record PvpOpponentDto(UserCardDto User, int Rating, PvpTier Tier, bool AttackedToday);

public sealed record PvpMatchDto(Guid Id, Guid BattleId, bool Attacking, UserCardDto Opponent, DuelResult Result, int Delta, int RatingAfter, bool Rewarded,
    DateTimeOffset At);

public sealed record PvpOverviewDto(PvpProfileDto Me, IReadOnlyList<PvpOpponentDto> Suggestions, IReadOnlyList<PvpMatchDto> History,
    IReadOnlyList<PvpTier> Tiers, Reward WinReward);

public sealed record DuelRequest(Guid? UserId, string? UserName);

public sealed record DuelResultDto(BattleDto Battle, PvpMatchDto Match, PvpProfileDto Me);

// ===================================================================================================== challenges (D7)

public sealed record ChallengeDto(Guid Id, UserCardDto Challenger, UserCardDto Opponent, ChallengeMetric Metric, Guid? ExerciseId, LocalizedText? ExerciseName,
    int DurationDays, string? Message, ChallengeStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? StartsAt, DateTimeOffset? EndsAt,
    double MyScore, double TheirScore, Guid? WinnerId, bool SentByMe);

public sealed record ChallengesDto(IReadOnlyList<ChallengeDto> Incoming, IReadOnlyList<ChallengeDto> Outgoing, IReadOnlyList<ChallengeDto> Active,
    IReadOnlyList<ChallengeDto> Finished, IReadOnlyList<int> Durations, Reward WinReward, Reward TieReward, int MaxActive);

public sealed record CreateChallengeRequest(Guid? UserId, string? UserName, ChallengeMetric Metric, Guid? ExerciseId, int DurationDays, string? Message);

// ===================================================================================================== world boss (J7)

public sealed record WorldBossDto(Guid Id, LocalizedText Name, LocalizedText Description, string Icon, double MaxHp, double Hp, double Damage,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, BossFightStatus Status, int Participants, double MyDamage, int? MyRank,
    IReadOnlyList<RaidContributorDto> Top, Reward ParticipationReward, Reward TopReward, Reward VictoryReward, int TopCount);

public sealed record CreateWorldBossRequest(LocalizedText Name, LocalizedText? Description, string? Icon, double MaxHp, DateTimeOffset? StartsAt,
    DateTimeOffset EndsAt, double? DamagePerXp);

// ===================================================================================================== halı saha tags

public sealed record TaggedFriendDto(UserCardDto User, TagStatus Status);

public sealed record WorkoutTagsDto(Guid WorkoutId, bool CanTag, IReadOnlyList<TaggedFriendDto> Tags, int MaxTags, Reward TeamReward);

public sealed record TagFriendsRequest(List<Guid> UserIds);

/// <summary>A tag waiting for the tagged user's answer.</summary>
public sealed record IncomingTagDto(Guid Id, UserCardDto Owner, Guid WorkoutId, Guid SportId, DateTimeOffset StartedAt, int DurationSeconds,
    Intensity? Intensity, Guid? PhotoId, TagStatus Status, DateTimeOffset CreatedAt);

// ===================================================================================================== admin

public sealed record CompetitionDashboardDto(int Guilds, int GuildMembers, int ActiveRaids, int RaidsWon, int PvpPlayers, int PvpMatchesToday,
    int ActiveChallenges, int PendingTags, int PartnerBonusesWeek, WorldBossDto? WorldBoss);

public sealed record AdminGuildDto(GuildSummaryDto Guild, DateTimeOffset CreatedAt, bool RaidRunning);

public sealed record AdminGuildUpdate(string Name, string Tag, string? Description, string? Icon);

public sealed record AdminPvpUpdate(int Rating);

public sealed record AdminPvpDto(Guid UserId, string UserName, int Rating, int Wins, int Losses, int Draws, string Tier);
