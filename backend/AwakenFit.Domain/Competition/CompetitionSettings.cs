using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Motivation;

namespace AwakenFit.Domain.Competition;

/// <summary>What a guild weekly quest counts (D2).</summary>
public enum GuildQuestMetric { Workouts, Minutes, Xp, DistanceKm }

/// <summary>D2 — a shared weekly goal of a guild. The target grows with the number of members.</summary>
public sealed record GuildQuestSpec
{
    public string Key { get; init; } = "";
    public LocalizedText Name { get; init; } = new("");
    public string Icon { get; init; } = "🎯";
    public GuildQuestMetric Metric { get; init; } = GuildQuestMetric.Workouts;
    public double PerMember { get; init; } = 3;
    /// <summary>Paid to every member who added something to the goal that week.</summary>
    public Reward Reward { get; init; } = new();
}

/// <summary>D5 — a boss a guild can summon. HP is per member at the moment the raid starts.</summary>
public sealed record RaidBossSpec
{
    public string Key { get; init; } = "";
    public LocalizedText Name { get; init; } = new("");
    public string Icon { get; init; } = "🐉";
    public int MinGuildLevel { get; init; } = 1;
    public double HpPerMember { get; init; } = 1500;
    public int DurationHours { get; init; } = 72;
    /// <summary>Base reward; each contributor gets it scaled by their share (see <see cref="RaidRules.Scale"/>).</summary>
    public Reward Reward { get; init; } = new();
}

public sealed record GuildSettings
{
    public int MinLevelToCreate { get; init; } = 5;
    public long CreateCostGold { get; init; } = 500;
    public int MaxMembers { get; init; } = 30;
    public int MaxOfficers { get; init; } = 4;
    public int MaxPendingRequests { get; init; } = 50;
    /// <summary>Guild level n needs <c>LevelBaseXp × n^LevelExponent</c> more XP than level n-1.</summary>
    public double LevelBaseXp { get; init; } = 2000;
    public double LevelExponent { get; init; } = 1.4;
    /// <summary>Every guild level adds this many member slots.</summary>
    public int MembersPerLevel { get; init; } = 2;
    public int MaxLevel { get; init; } = 30;
    /// <summary>A member who leaves cannot join another guild for this many hours (guild hopping for rewards).</summary>
    public int RejoinCooldownHours { get; init; } = 24;
    public List<GuildQuestSpec> Quests { get; init; } =
    [
        new() { Key = "guild-workouts", Name = new("Ortak antrenman", "Shared training"), Icon = "🏋️", Metric = GuildQuestMetric.Workouts,
            PerMember = 3, Reward = new() { Xp = 120, Gold = 150, Stats = new() { ["CHA"] = 4 } } },
        new() { Key = "guild-minutes", Name = new("Ter dökülen dakikalar", "Sweat minutes"), Icon = "⏱️", Metric = GuildQuestMetric.Minutes,
            PerMember = 120, Reward = new() { Xp = 150, Gold = 200, Stats = new() { ["CHA"] = 4, ["END"] = 2 } } },
    ];
}

public sealed record RaidSettings
{
    /// <summary>Boss damage per workout XP point.</summary>
    public double DamagePerXp { get; init; } = 1;
    /// <summary>Contributors get between these multiples of the base reward, by their share of the damage.</summary>
    public double MinRewardScale { get; init; } = 0.5;
    public double MaxRewardScale { get; init; } = 2;
    /// <summary>Hours a guild waits after a raid ends before starting the next one.</summary>
    public int CooldownHours { get; init; } = 24;
    public List<RaidBossSpec> Bosses { get; init; } =
    [
        new() { Key = "raid-stone-golem", Name = new("Taş Golem", "Stone Golem"), Icon = "🗿", MinGuildLevel = 1, HpPerMember = 1200, DurationHours = 72,
            Reward = new() { Xp = 300, Gold = 400, Diamonds = 5, Stats = new() { ["STR"] = 4, ["CHA"] = 3 } } },
        new() { Key = "raid-frost-wyrm", Name = new("Buz Ejderi", "Frost Wyrm"), Icon = "🐉", MinGuildLevel = 3, HpPerMember = 2200, DurationHours = 96,
            Reward = new() { Xp = 500, Gold = 700, Diamonds = 10, Stats = new() { ["END"] = 5, ["CHA"] = 4 } } },
        new() { Key = "raid-shadow-monarch", Name = new("Gölge Hükümdarı", "Shadow Monarch"), Icon = "👑", MinGuildLevel = 6, HpPerMember = 3500,
            DurationHours = 120, Reward = new() { Xp = 900, Gold = 1200, Diamonds = 20, Stats = new() { ["STR"] = 5, ["AGI"] = 5, ["CHA"] = 5 } } },
    ];
}

public sealed record WorldBossSettings
{
    public double DamagePerXp { get; init; } = 1;
    /// <summary>Anyone who dealt damage gets this.</summary>
    public Reward ParticipationReward { get; init; } = new() { Xp = 150, Gold = 250, Stats = new() { ["WIL"] = 2 } };
    /// <summary>Extra for the top damage dealers.</summary>
    public int TopCount { get; init; } = 10;
    public Reward TopReward { get; init; } = new() { Xp = 300, Gold = 500, Diamonds = 15 };
    /// <summary>Extra for everyone when the boss falls before the time runs out.</summary>
    public Reward VictoryReward { get; init; } = new() { Gold = 200, Diamonds = 5 };
}

public sealed record PvpTier
{
    public string Key { get; init; } = "";
    public LocalizedText Name { get; init; } = new("");
    public string Icon { get; init; } = "🥉";
    public int MinRating { get; init; }
}

public sealed record PvpSettings
{
    public int MinLevel { get; init; } = 5;
    public int StartRating { get; init; } = 1000;
    public int MinRating { get; init; } = 100;
    /// <summary>Elo K factor.</summary>
    public double KFactor { get; init; } = 32;
    public int AttacksPerDay { get; init; } = 5;
    /// <summary>Attacks against the same opponent per day.</summary>
    public int SameOpponentPerDay { get; init; } = 1;
    /// <summary>Rating window of the suggested opponents.</summary>
    public int MatchRange { get; init; } = 200;
    public int Suggestions { get; init; } = 3;
    /// <summary>Paid to the attacker for a win, at most <see cref="RewardedWinsPerDay"/> times a day.</summary>
    public Reward WinReward { get; init; } = new() { Xp = 40, Gold = 60, Stats = new() { ["AGI"] = 0.5 } };
    public int RewardedWinsPerDay { get; init; } = 3;
    public List<PvpTier> Tiers { get; init; } =
    [
        new() { Key = "bronze", Name = new("Bronz", "Bronze"), Icon = "🥉", MinRating = 0 },
        new() { Key = "silver", Name = new("Gümüş", "Silver"), Icon = "🥈", MinRating = 1100 },
        new() { Key = "gold", Name = new("Altın", "Gold"), Icon = "🥇", MinRating = 1250 },
        new() { Key = "platinum", Name = new("Platin", "Platinum"), Icon = "💠", MinRating = 1400 },
        new() { Key = "diamond", Name = new("Elmas", "Diamond"), Icon = "💎", MinRating = 1600 },
        new() { Key = "monarch", Name = new("Hükümdar", "Monarch"), Icon = "👑", MinRating = 1850 },
    ];
}

public sealed record ChallengeSettings
{
    public List<int> DurationDays { get; init; } = [1, 3, 7];
    public int MaxActivePerUser { get; init; } = 5;
    /// <summary>An unanswered challenge expires after this many hours.</summary>
    public int ExpireHours { get; init; } = 48;
    public Reward WinReward { get; init; } = new() { Xp = 120, Gold = 150, Stats = new() { ["WIL"] = 2, ["CHA"] = 1 } };
    public Reward TieReward { get; init; } = new() { Xp = 50, Gold = 50 };
    /// <summary>The loser still gets something for showing up (scored above zero).</summary>
    public Reward LoserReward { get; init; } = new() { Xp = 20 };
}

/// <summary>H5 — two friends training at the same time.</summary>
public sealed record PartnerSettings
{
    /// <summary>Start times and end times may each differ by at most this many minutes.</summary>
    public int ToleranceMinutes { get; init; } = 15;
    public int MinMinutes { get; init; } = 15;
    public int MaxBonusesPerDay { get; init; } = 2;
    public Reward Reward { get; init; } = new() { Xp = 60, Stats = new() { ["CHA"] = 3 } };
}

/// <summary>Halı saha with tagged friends: a small, flat bonus that does not grow with the number of people.</summary>
public sealed record TeamSettings
{
    public int MaxTagsPerWorkout { get; init; } = 20;
    /// <summary>A tag left unanswered this long expires.</summary>
    public int ExpireDays { get; init; } = 7;
    public Reward Reward { get; init; } = new() { Xp = 40, Stats = new() { ["CHA"] = 3 } };
}

public sealed record LeaderboardSettings
{
    public int Size { get; init; } = 100;
    /// <summary>Exercise whose reps make the push-up board.</summary>
    public string PushUpExerciseKey { get; init; } = "push-up";
}

/// <summary>Stage 10 numbers (setting "competition", Admin → Rekabet). Every value is editable without code.</summary>
public sealed class CompetitionSettings
{
    public const string SettingKey = "competition";

    public GuildSettings Guild { get; init; } = new();
    public RaidSettings Raid { get; init; } = new();
    public WorldBossSettings WorldBoss { get; init; } = new();
    public PvpSettings Pvp { get; init; } = new();
    public ChallengeSettings Challenge { get; init; } = new();
    public PartnerSettings Partner { get; init; } = new();
    public TeamSettings Team { get; init; } = new();
    public LeaderboardSettings Leaderboard { get; init; } = new();

    public void Validate()
    {
        static void Range(string name, double v, double min, double max)
        {
            if (double.IsNaN(v) || v < min || v > max) throw new DomainException($"{name} must be between {min} and {max}", "COMPETITION_INVALID");
        }
        static void KeyOk(string field, string key)
        {
            if (key.Length is < 2 or > 40 || !key.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-'))
                throw new DomainException($"{field}: keys are 2-40 characters of a-z, 0-9 and '-'", "COMPETITION_INVALID");
        }

        var g = Guild;
        Range("guild.minLevelToCreate", g.MinLevelToCreate, 1, 500);
        Range("guild.createCostGold", g.CreateCostGold, 0, 1_000_000);
        Range("guild.maxMembers", g.MaxMembers, 2, 500);
        Range("guild.maxOfficers", g.MaxOfficers, 0, 50);
        Range("guild.maxPendingRequests", g.MaxPendingRequests, 1, 500);
        Range("guild.levelBaseXp", g.LevelBaseXp, 1, 10_000_000);
        Range("guild.levelExponent", g.LevelExponent, 1, 3);
        Range("guild.membersPerLevel", g.MembersPerLevel, 0, 50);
        Range("guild.maxLevel", g.MaxLevel, 1, 200);
        Range("guild.rejoinCooldownHours", g.RejoinCooldownHours, 0, 720);
        if (g.Quests.Count > 10) throw new DomainException("At most 10 guild quests", "COMPETITION_INVALID");
        foreach (var q in g.Quests)
        {
            KeyOk("guild.quests", q.Key);
            Range($"guild.quests[{q.Key}].perMember", q.PerMember, 0.1, 100_000);
            q.Reward.Validate($"guild.quests[{q.Key}].reward");
        }
        if (g.Quests.Select(q => q.Key).Distinct().Count() != g.Quests.Count) throw new DomainException("Guild quest keys must be unique", "COMPETITION_INVALID");

        var r = Raid;
        Range("raid.damagePerXp", r.DamagePerXp, 0.01, 1000);
        Range("raid.minRewardScale", r.MinRewardScale, 0, 10);
        Range("raid.maxRewardScale", r.MaxRewardScale, r.MinRewardScale, 10);
        Range("raid.cooldownHours", r.CooldownHours, 0, 720);
        if (r.Bosses.Count is < 1 or > 20) throw new DomainException("1-20 raid bosses", "COMPETITION_INVALID");
        foreach (var b in r.Bosses)
        {
            KeyOk("raid.bosses", b.Key);
            Range($"raid.bosses[{b.Key}].minGuildLevel", b.MinGuildLevel, 1, 200);
            Range($"raid.bosses[{b.Key}].hpPerMember", b.HpPerMember, 1, 10_000_000);
            Range($"raid.bosses[{b.Key}].durationHours", b.DurationHours, 1, 24 * 30);
            b.Reward.Validate($"raid.bosses[{b.Key}].reward");
        }
        if (r.Bosses.Select(b => b.Key).Distinct().Count() != r.Bosses.Count) throw new DomainException("Raid boss keys must be unique", "COMPETITION_INVALID");

        var w = WorldBoss;
        Range("worldBoss.damagePerXp", w.DamagePerXp, 0.01, 1000);
        Range("worldBoss.topCount", w.TopCount, 0, 1000);
        w.ParticipationReward.Validate("worldBoss.participationReward");
        w.TopReward.Validate("worldBoss.topReward");
        w.VictoryReward.Validate("worldBoss.victoryReward");

        var p = Pvp;
        Range("pvp.minLevel", p.MinLevel, 1, 500);
        Range("pvp.startRating", p.StartRating, 100, 5000);
        Range("pvp.minRating", p.MinRating, 0, p.StartRating);
        Range("pvp.kFactor", p.KFactor, 1, 200);
        Range("pvp.attacksPerDay", p.AttacksPerDay, 1, 100);
        Range("pvp.sameOpponentPerDay", p.SameOpponentPerDay, 1, 100);
        Range("pvp.matchRange", p.MatchRange, 10, 5000);
        Range("pvp.suggestions", p.Suggestions, 1, 10);
        Range("pvp.rewardedWinsPerDay", p.RewardedWinsPerDay, 0, 100);
        p.WinReward.Validate("pvp.winReward");
        if (p.Tiers.Count is < 1 or > 12 || p.Tiers.All(t => t.MinRating > 0))
            throw new DomainException("1-12 PvP tiers, one starting at 0", "COMPETITION_INVALID");
        foreach (var t in p.Tiers) KeyOk("pvp.tiers", t.Key);
        if (p.Tiers.Select(t => t.Key).Distinct().Count() != p.Tiers.Count || p.Tiers.Select(t => t.MinRating).Distinct().Count() != p.Tiers.Count)
            throw new DomainException("PvP tier keys and ratings must be unique", "COMPETITION_INVALID");

        var c = Challenge;
        if (c.DurationDays.Count is < 1 or > 6 || c.DurationDays.Any(d => d is < 1 or > 31))
            throw new DomainException("1-6 challenge lengths of 1-31 days", "COMPETITION_INVALID");
        Range("challenge.maxActivePerUser", c.MaxActivePerUser, 1, 50);
        Range("challenge.expireHours", c.ExpireHours, 1, 24 * 14);
        c.WinReward.Validate("challenge.winReward");
        c.TieReward.Validate("challenge.tieReward");
        c.LoserReward.Validate("challenge.loserReward");

        Range("partner.toleranceMinutes", Partner.ToleranceMinutes, 1, 120);
        Range("partner.minMinutes", Partner.MinMinutes, 1, 600);
        Range("partner.maxBonusesPerDay", Partner.MaxBonusesPerDay, 0, 20);
        Partner.Reward.Validate("partner.reward");

        Range("team.maxTagsPerWorkout", Team.MaxTagsPerWorkout, 1, 100);
        Range("team.expireDays", Team.ExpireDays, 1, 60);
        Team.Reward.Validate("team.reward");

        Range("leaderboard.size", Leaderboard.Size, 10, 1000);
        if (string.IsNullOrWhiteSpace(Leaderboard.PushUpExerciseKey) || Leaderboard.PushUpExerciseKey.Length > 60)
            throw new DomainException("leaderboard.pushUpExerciseKey is required", "COMPETITION_INVALID");
    }
}
