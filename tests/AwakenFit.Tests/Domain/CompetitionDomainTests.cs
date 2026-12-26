using AwakenFit.Domain;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Competition;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Workouts;

namespace AwakenFit.Tests.Domain;

public sealed class CompetitionDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero); // a Wednesday
    private static readonly CompetitionSettings S = new();

    [Fact]
    public void Default_settings_are_valid_and_bad_values_are_refused()
    {
        new CompetitionSettings().Validate();
        var bad = new CompetitionSettings { Pvp = new PvpSettings { KFactor = 0 } };
        Assert.Equal("COMPETITION_INVALID", Assert.Throws<DomainException>(() => bad.Validate()).Code);
        var noBase = new CompetitionSettings { Pvp = new PvpSettings { Tiers = [new PvpTier { Key = "gold", MinRating = 1200 }] } };
        Assert.Throws<DomainException>(() => noBase.Validate());
        var dupQuest = new CompetitionSettings
        {
            Guild = new GuildSettings { Quests = [new GuildQuestSpec { Key = "same" }, new GuildQuestSpec { Key = "same" }] },
        };
        Assert.Throws<DomainException>(() => dupQuest.Validate());
    }

    // ------------------------------------------------------------------------------------------------ guilds (D2)

    [Fact]
    public void Guild_names_and_tags_are_validated_and_normalized()
    {
        var g = Guild.Create(Guid.NewGuid(), "  Gölge Avcıları ", "glg", null, null, GuildJoinPolicy.Open, 1, Now);
        Assert.Equal("Gölge Avcıları", g.Name);
        Assert.Equal("GÖLGE AVCILARI", g.NormalizedName);
        Assert.Equal("GLG", g.Tag);
        Assert.Equal("GUILD_NAME_INVALID", Assert.Throws<DomainException>(() =>
            Guild.Create(Guid.NewGuid(), "ab", "TAG", null, null, GuildJoinPolicy.Open, 1, Now)).Code);
        Assert.Equal("GUILD_TAG_INVALID", Assert.Throws<DomainException>(() =>
            Guild.Create(Guid.NewGuid(), "Valid name", "T!", null, null, GuildJoinPolicy.Open, 1, Now)).Code);
    }

    [Fact]
    public void Guild_levels_grow_with_xp_and_raise_the_member_limit()
    {
        var gs = S.Guild;
        Assert.Equal(0, GuildRules.XpForLevel(1, gs));
        Assert.Equal(2000, GuildRules.XpForLevel(2, gs));
        Assert.Equal(1, GuildRules.Level(1999, gs).Level);
        var (level, into, next) = GuildRules.Level(2500, gs);
        Assert.Equal((2, 500L), (level, into));
        Assert.Equal(GuildRules.XpForLevel(3, gs) - 2000, next);
        Assert.Equal(gs.MaxLevel, GuildRules.Level(long.MaxValue / 4, gs).Level);
        Assert.Equal(gs.MaxMembers, GuildRules.MemberLimit(1, gs));
        Assert.Equal(gs.MaxMembers + 2 * gs.MembersPerLevel, GuildRules.MemberLimit(3, gs));
    }

    [Fact]
    public void Leaders_rule_officers_and_officers_rule_members()
    {
        Assert.True(GuildRules.CanActOn(GuildRole.Leader, GuildRole.Officer));
        Assert.True(GuildRules.CanActOn(GuildRole.Officer, GuildRole.Member));
        Assert.False(GuildRules.CanActOn(GuildRole.Officer, GuildRole.Officer));
        Assert.False(GuildRules.CanActOn(GuildRole.Member, GuildRole.Member));
        Assert.False(GuildRules.CanActOn(GuildRole.Leader, GuildRole.Leader));

        var gid = Guid.NewGuid();
        var oldMember = GuildMember.Create(gid, Guid.NewGuid(), GuildRole.Member, Now.AddDays(-30));
        var newOfficer = GuildMember.Create(gid, Guid.NewGuid(), GuildRole.Officer, Now.AddDays(-2));
        var oldOfficer = GuildMember.Create(gid, Guid.NewGuid(), GuildRole.Officer, Now.AddDays(-10));
        Assert.Same(oldOfficer, GuildRules.Successor([oldMember, newOfficer, oldOfficer]));
        Assert.Same(oldMember, GuildRules.Successor([oldMember]));
        Assert.Null(GuildRules.Successor([]));
    }

    [Fact]
    public void Guild_keeps_the_xp_of_members_who_left()
    {
        var g = Guild.Create(Guid.NewGuid(), "Keepers", "KEEP", null, null, GuildJoinPolicy.Request, 1, Now);
        g.SetTotal(1000);
        g.Archive(400);
        g.SetTotal(600);
        Assert.Equal(1000, g.TotalXp);
        Assert.Equal(30, GuildRules.QuestTarget(new GuildQuestSpec { PerMember = 3 }, 10));
    }

    [Fact]
    public void Join_requests_are_answered_once()
    {
        var r = GuildJoinRequest.Create(Guid.NewGuid(), Guid.NewGuid(), Now);
        r.Decide(GuildRequestStatus.Accepted, Guid.NewGuid(), Now);
        Assert.Equal("GUILD_REQUEST_CLOSED", Assert.Throws<DomainException>(() => r.Decide(GuildRequestStatus.Declined, null, Now)).Code);
    }

    // ------------------------------------------------------------------------------------------------ raids (D5) and world boss (J7)

    [Fact]
    public void Raid_hp_scales_with_members_and_ends_by_damage_or_time()
    {
        var boss = new RaidBossSpec { Key = "golem", Name = new("Golem"), HpPerMember = 100, DurationHours = 24, Reward = new Reward { Gold = 100 } };
        var raid = GuildRaid.Start(Guid.NewGuid(), boss, 3, 1, Guid.NewGuid(), Now);
        Assert.Equal(300, raid.MaxHp);
        Assert.False(raid.Track(120, Now.AddHours(1)));
        Assert.Equal(180, raid.Hp);
        Assert.True(raid.Track(300, Now.AddHours(2)));
        Assert.Equal(BossFightStatus.Defeated, raid.Status);
        Assert.False(raid.Track(999, Now.AddHours(3))); // finished raids do not change

        var late = GuildRaid.Start(Guid.NewGuid(), boss, 1, 1, Guid.NewGuid(), Now);
        Assert.False(late.Expire(Now.AddHours(23)));
        Assert.True(late.Track(10, Now.AddHours(25)));
        Assert.Equal(BossFightStatus.Expired, late.Status);
    }

    [Fact]
    public void Raid_rewards_follow_the_share_of_damage_within_limits()
    {
        double[] all = [100, 100, 400, 0];
        Assert.Equal(0.5, RaidRules.Scale(100, all, 0.5, 2)); // avg of dealers = 200
        Assert.Equal(2, RaidRules.Scale(400, all, 0.5, 2));
        Assert.Equal(0, RaidRules.Scale(0, all, 0.5, 2));
        Assert.Equal(1, RaidRules.Scale(50, [50, 50], 0.5, 2));
        Assert.Equal(30, RaidRules.DamageOf(30, 1));
        Assert.Equal(15, RaidRules.DamageOf(30, 0.5));

        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        var top = RaidRules.Top([(a, 50, Now.AddMinutes(2)), (b, 80, Now), (c, 50, Now.AddMinutes(1))], 2);
        Assert.Equal(new[] { b, c }, top);
    }

    [Fact]
    public void World_boss_validates_its_window_and_can_be_cancelled()
    {
        Assert.Equal("WORLD_BOSS_INVALID", Assert.Throws<DomainException>(() =>
            WorldBoss.Create(new("Titan"), new(""), "🌋", 1000, 1, Now, Now.AddDays(40), Now)).Code);
        var boss = WorldBoss.Create(new("Titan"), new(""), "🌋", 1000, 1, Now, Now.AddDays(2), Now);
        Assert.True(boss.IsRunning(Now.AddHours(1)));
        boss.Cancel(Now.AddHours(1));
        Assert.Equal(BossFightStatus.Expired, boss.Status);
        Assert.False(boss.IsRunning(Now.AddHours(2)));
    }

    // ------------------------------------------------------------------------------------------------ PvP (D4)

    [Fact]
    public void Elo_is_zero_sum_and_favors_the_underdog()
    {
        Assert.Equal((16, -16), Elo.Deltas(1000, 1000, DuelResult.Win, 32));
        Assert.Equal((0, 0), Elo.Deltas(1000, 1000, DuelResult.Draw, 32));
        var (upset, _) = Elo.Deltas(1000, 1400, DuelResult.Win, 32);
        var (expected, _) = Elo.Deltas(1400, 1000, DuelResult.Win, 32);
        Assert.True(upset > expected);
        Assert.Equal(0.5, Elo.Expected(1200, 1200), 6);
    }

    [Fact]
    public void Pvp_profile_records_results_and_keeps_the_rating_floor()
    {
        var p = PvpProfile.Create(Guid.NewGuid(), 120, Now);
        p.Record(DuelResult.Loss, -40, 100, Now);
        Assert.Equal(100, p.Rating);
        p.Record(DuelResult.Win, 30, 100, Now);
        p.Record(DuelResult.Draw, 0, 100, Now);
        Assert.Equal((1, 1, 1, 3), (p.Wins, p.Losses, p.Draws, p.Played));
        Assert.Equal(130, p.PeakRating);
    }

    [Fact]
    public void Tiers_and_duel_outcomes()
    {
        var tiers = S.Pvp.Tiers;
        Assert.Equal("bronze", PvpTiers.For(1000, tiers).Key);
        Assert.Equal("gold", PvpTiers.For(1250, tiers).Key);
        Assert.Equal("monarch", PvpTiers.For(5000, tiers).Key);
        Assert.Equal(DuelResult.Win, PvpTiers.Outcome(true, 10));
        Assert.Equal(DuelResult.Draw, PvpTiers.Outcome(false, 10)); // turn limit, both standing
        Assert.Equal(DuelResult.Loss, PvpTiers.Outcome(false, 0));
    }

    // ------------------------------------------------------------------------------------------------ challenges (D7)

    [Fact]
    public void Challenge_runs_from_acceptance_and_picks_a_winner()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        Assert.Equal("CHALLENGE_SELF", Assert.Throws<DomainException>(() => Challenge.Create(a, a, ChallengeMetric.Xp, null, 3, null, Now)).Code);
        Assert.Equal("CHALLENGE_INVALID", Assert.Throws<DomainException>(() => Challenge.Create(a, b, ChallengeMetric.ExerciseReps, null, 3, null, Now)).Code);

        var c = Challenge.Create(a, b, ChallengeMetric.Workouts, null, 3, " hadi ", Now);
        Assert.Equal("hadi", c.Message);
        Assert.Equal("CHALLENGE_NOT_OPPONENT", Assert.Throws<DomainException>(() => c.Accept(a, Now)).Code);
        c.Accept(b, Now.AddHours(1));
        Assert.Equal(Now.AddHours(1).AddDays(3), c.EndsAt);
        c.SetScores(2, 5);
        Assert.False(c.FinishIfDue(Now.AddDays(2)));
        Assert.True(c.FinishIfDue(Now.AddDays(4)));
        Assert.Equal(b, c.WinnerId);
        Assert.Equal(2, c.ScoreOf(a));

        var tie = Challenge.Create(a, b, ChallengeMetric.Xp, null, 1, null, Now);
        tie.Accept(b, Now);
        tie.SetScores(10, 10);
        tie.FinishIfDue(Now.AddDays(2));
        Assert.Null(tie.WinnerId);

        var stale = Challenge.Create(a, b, ChallengeMetric.Xp, null, 1, null, Now);
        Assert.False(stale.ExpireIfStale(Now.AddHours(47), 48));
        Assert.True(stale.ExpireIfStale(Now.AddHours(49), 48));
        Assert.Equal("CHALLENGE_CLOSED", Assert.Throws<DomainException>(() => stale.Accept(b, Now.AddHours(50))).Code);
    }

    [Fact]
    public void Sender_cancels_and_opponent_declines()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c1 = Challenge.Create(a, b, ChallengeMetric.Minutes, null, 1, null, Now);
        c1.Decline(a, Now);
        Assert.Equal(ChallengeStatus.Cancelled, c1.Status);
        var c2 = Challenge.Create(a, b, ChallengeMetric.Minutes, null, 1, null, Now);
        c2.Decline(b, Now);
        Assert.Equal(ChallengeStatus.Declined, c2.Status);
    }

    // ------------------------------------------------------------------------------------------------ partners (H5), tags, boards

    [Fact]
    public void Partners_start_and_finish_within_the_tolerance()
    {
        var p = S.Partner; // 15 minutes
        Assert.True(PartnerRules.Together(Now, 3600, Now.AddMinutes(10), 3600, p));
        Assert.True(PartnerRules.Together(Now, 3600, Now, 2700, p));   // ended exactly 15 minutes apart
        Assert.False(PartnerRules.Together(Now, 3600, Now, 2640, p));  // 16 minutes apart
        Assert.False(PartnerRules.Together(Now, 3600, Now.AddMinutes(20), 3600, p));
    }

    [Fact]
    public void Short_sessions_never_count_as_partner_training()
    {
        Assert.False(PartnerRules.Together(Now, 600, Now, 600, S.Partner));
    }

    [Fact]
    public void Tags_are_answered_once_and_expire()
    {
        Assert.Equal("TAG_SELF", Assert.Throws<DomainException>(() => WorkoutTag.Create(Guid.NewGuid(), Guid.Empty, Guid.Empty, Now)).Code);
        var t = WorkoutTag.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Now);
        var copy = Guid.NewGuid();
        t.Accept(copy, Now);
        Assert.Equal((TagStatus.Accepted, (Guid?)copy), (t.Status, t.CopyWorkoutId));
        Assert.Equal("TAG_CLOSED", Assert.Throws<DomainException>(() => t.Decline(Now)).Code);
        var old = WorkoutTag.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Now);
        Assert.True(old.ExpireIfStale(Now.AddDays(8), 7));
    }

    [Fact]
    public void Tagged_copy_shares_the_match_and_is_read_only()
    {
        var pitch = WorkoutTests.Pitch();
        var owner = Guid.NewGuid();
        var friend = Guid.NewGuid();
        var input = new WorkoutInput(pitch.Id, WorkoutTests.Now.AddHours(-2), 3600, Intensity.Hard, null, null, "maç", false, false, null, Guid.NewGuid(),
            "Europe/Istanbul", []);
        var original = Workout.Create(owner, "c1", input, pitch, new Dictionary<Guid, Exercise>(), WorkoutTests.Rules, WorkoutTests.Now);
        var copy = Workout.CopyForTag(original, friend, "tag:1", WorkoutTests.Now);
        Assert.Equal((friend, original.StartedAt, 3600, (Intensity?)Intensity.Hard, original.PhotoId, (Guid?)original.Id),
            (copy.UserId, copy.StartedAt, copy.DurationSeconds, copy.Intensity, copy.PhotoId, copy.TaggedFromWorkoutId));
        Assert.Null(copy.Notes);
        Assert.Equal(ReviewStatus.Approved, copy.ReviewStatus);
        Assert.Equal("TAG_COPY_READONLY", Assert.Throws<DomainException>(() =>
            copy.Update(input, pitch, new Dictionary<Guid, Exercise>(), WorkoutTests.Rules, WorkoutTests.Now)).Code);
        Assert.Equal("TAG_SELF", Assert.Throws<DomainException>(() => Workout.CopyForTag(original, owner, "tag:2", WorkoutTests.Now)).Code);

        original.FlagForReview("similar-photo");
        Assert.Equal(ReviewStatus.PendingReview, Workout.CopyForTag(original, friend, "tag:3", WorkoutTests.Now).ReviewStatus);
    }

    [Fact]
    public void Board_windows_start_on_monday_and_on_the_first()
    {
        var (weekFrom, weekTo) = Leaderboards.Window(LeaderboardPeriod.Week, Now);
        Assert.Equal(new DateTimeOffset(2026, 12, 7, 0, 0, 0, TimeSpan.Zero), weekFrom);
        Assert.Equal(new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero), weekTo);
        var (monthFrom, monthTo) = Leaderboards.Window(LeaderboardPeriod.Month, Now);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), monthFrom);
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), monthTo);
        var (allFrom, allTo) = Leaderboards.Window(LeaderboardPeriod.AllTime, Now);
        Assert.Null(allFrom);
        Assert.Null(allTo);
    }

    [Fact]
    public void Ranking_shares_places_on_ties_and_skips_zeros()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        var d = Guid.NewGuid();
        var ranked = Leaderboards.Rank([(a, 10), (b, 30), (c, 10), (d, 0)]);
        Assert.Equal(3, ranked.Count);
        Assert.Equal((b, 1), (ranked[0].UserId, ranked[0].Rank));
        Assert.Equal(new[] { 2, 2 }, ranked.Skip(1).Select(r => r.Rank));
    }

    [Fact]
    public void Leagues_and_affiliations()
    {
        var city = League.Create(LeagueKind.City, " Ankara ", Guid.NewGuid(), Now);
        Assert.Equal(("Ankara", (Guid?)null), (city.Name, city.CityId)); // cities have no parent
        var school = League.Create(LeagueKind.School, "ODTÜ", city.Id, Now);
        Assert.Equal(city.Id, school.CityId);
        Assert.Throws<DomainException>(() => League.Create(LeagueKind.City, "A", null, Now));
        var a = UserAffiliation.Create(Guid.NewGuid(), Now);
        a.Set(school.Id, city.Id, Now);
        a.LeftGuild(Now);
        Assert.Equal(Now, a.LastGuildLeftAt);
    }
}
