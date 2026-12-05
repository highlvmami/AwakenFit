using System.Text.Json.Nodes;
using AwakenFit.Application.Motivation;
using AwakenFit.Domain;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Progression;

namespace AwakenFit.Tests.Domain;

public class SeededRandomTests
{
    private static readonly Guid User = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly DateOnly Day = new(2026, 12, 5);

    [Fact]
    public void Rolls_are_deterministic_and_in_range()
    {
        var a = SeededRandom.Roll(User, "x", Day);
        Assert.Equal(a, SeededRandom.Roll(User, "x", Day));
        Assert.NotEqual(a, SeededRandom.Roll(User, "y", Day));
        Assert.NotEqual(a, SeededRandom.Roll(User, "x", Day.AddDays(1)));
        Assert.InRange(a, 0, 1);
    }

    [Fact]
    public void Pick_returns_distinct_items_and_skips_zero_weights()
    {
        var pool = new List<(string, int)> { ("a", 10), ("b", 10), ("c", 0), ("d", 5) };
        var picked = SeededRandom.Pick(pool, 3, User, "daily", Day);
        Assert.Equal(3, picked.Count);
        Assert.Equal(3, picked.Distinct().Count());
        Assert.DoesNotContain("c", picked);
        Assert.Equal(picked, SeededRandom.Pick(pool, 3, User, "daily", Day));
        Assert.Equal(3, SeededRandom.Pick(pool, 10, User, "daily", Day).Count);
    }
}

public class StreakTests
{
    private static readonly Guid User = Guid.NewGuid();
    private static readonly DateOnly D = new(2026, 12, 1);
    private static readonly StreakBalance B = new();

    private static StreakState Compute(int[] active, int[]? rest = null, int today = 10, double chance = 0) =>
        StreakCalculator.Compute(active.Select(d => D.AddDays(d)), (rest ?? []).Select(d => D.AddDays(d)), D.AddDays(today), _ => chance, User);

    [Fact]
    public void Consecutive_days_build_a_streak_and_today_does_not_break_it()
    {
        var s = Compute([5, 6, 7, 8, 9], today: 10);
        Assert.Equal(5, s.Current);
        Assert.Equal(5, s.Longest);
        Assert.Equal(3, s.LengthOn[D.AddDays(7)]);
    }

    [Fact]
    public void A_missed_day_breaks_it_unless_it_was_a_rest_day()
    {
        Assert.Equal(2, Compute([1, 2, 3, 5, 6], today: 6).Current);
        Assert.Equal(3, Compute([1, 2, 3, 5, 6], today: 6).Longest);
        var rested = Compute([1, 2, 3, 5, 6], rest: [4], today: 6);
        Assert.Equal(5, rested.Current); // the rest day keeps the chain but adds nothing
    }

    [Fact]
    public void Will_protection_can_save_one_missed_day_but_never_two()
    {
        var saved = Compute([1, 2, 3, 5], today: 5, chance: 1);
        Assert.Equal(4, saved.Current);
        Assert.Single(saved.ProtectedDays);
        Assert.Equal(1, Compute([1, 2, 3, 6], today: 6, chance: 1).Current);
    }

    [Fact]
    public void Empty_history_has_no_streak() => Assert.Equal(0, Compute([]).Current);

    [Theory]
    [InlineData(1, 1.0)]
    [InlineData(2, 1.02)]
    [InlineData(6, 1.10)]
    [InlineData(50, 1.20)]
    public void Xp_multiplier_grows_and_caps(int days, double expected) =>
        Assert.Equal(expected, StreakCalculator.XpMultiplier(days, B), 3);
}

public class DailyBonusAndDifficultyTests
{
    private static readonly DateOnly Today = new(2026, 12, 5);

    [Fact]
    public void Bonus_calendar_grows_on_consecutive_days_and_restarts_after_a_gap()
    {
        Assert.Equal(1, DailyBonusRules.NextCalendarDay(null, 0, Today, 7));
        Assert.Equal(4, DailyBonusRules.NextCalendarDay(Today.AddDays(-1), 3, Today, 7));
        Assert.Equal(1, DailyBonusRules.NextCalendarDay(Today.AddDays(-1), 7, Today, 7)); // wraps after day 7
        Assert.Equal(1, DailyBonusRules.NextCalendarDay(Today.AddDays(-2), 3, Today, 7));
    }

    [Fact]
    public void Difficulty_follows_completion_and_rpe_within_bounds()
    {
        var b = new DifficultyBalance();
        Assert.Equal(1.05, DynamicDifficulty.Next(1, 1, 7, b));
        Assert.Equal(0.9, DynamicDifficulty.Next(1, 0, null, b));
        Assert.Equal(1, DynamicDifficulty.Next(1, 0.5, null, b));
        Assert.Equal(1, DynamicDifficulty.Next(1, 1, 9, b));       // I7: very hard sessions block raising
        Assert.Equal(0.9, DynamicDifficulty.Next(1, 1, 9.5, b));   // ...and exhausting ones lower it
        Assert.Equal(b.Max, DynamicDifficulty.Next(b.Max, 1, null, b));
        Assert.Equal(b.Min, DynamicDifficulty.Next(b.Min, 0, null, b));
    }

    [Fact]
    public void Quest_targets_scale_with_level_and_difficulty_and_round_nicely()
    {
        var q = new QuestSpec { BaseTarget = 20, TargetPerLevel = 0.05, MinTarget = 5, MaxTarget = 100 };
        Assert.Equal(20, DynamicDifficulty.Target(q, 1, 1));
        Assert.Equal(30, DynamicDifficulty.Target(q, 11, 1));      // 20 × 1.5
        Assert.Equal(10, DynamicDifficulty.Target(q, 1, 0.5));
        Assert.Equal(100, DynamicDifficulty.Target(q, 80, 2));     // capped
        var small = new QuestSpec { BaseTarget = 3, MinTarget = 1, MaxTarget = 10 };
        Assert.Equal(2, DynamicDifficulty.Target(small, 1, 0.5));
    }
}

public class PenaltyAndEffectTests
{
    [Theory]
    [InlineData(PenaltyRule.NoQuestCompleted, 3, 0, false, false, true)]
    [InlineData(PenaltyRule.NoQuestCompleted, 3, 1, false, false, false)]
    [InlineData(PenaltyRule.NoQuestCompleted, 3, 0, false, true, false)]  // declared rest day
    [InlineData(PenaltyRule.NoQuestCompleted, 0, 0, false, false, false)] // no quests that day
    [InlineData(PenaltyRule.NotAllCompleted, 3, 2, true, false, true)]
    [InlineData(PenaltyRule.NotAllCompleted, 3, 3, true, false, false)]
    [InlineData(PenaltyRule.NoWorkout, 3, 0, true, false, false)]
    [InlineData(PenaltyRule.NoWorkout, 3, 3, false, false, true)]
    public void Penalty_rules(PenaltyRule rule, int quests, int done, bool workout, bool rest, bool expected) =>
        Assert.Equal(expected, PenaltyRules.Triggers(rule, quests, done, workout, rest));

    [Fact]
    public void Penalty_target_grows_slowly_with_level()
    {
        var b = new PenaltyBalance();
        Assert.Equal(15, PenaltyRules.TargetMinutes(1, b));
        Assert.Equal(30, PenaltyRules.TargetMinutes(50, b));
    }

    [Fact]
    public void Sleep_gives_rested_or_tired_and_fatigue_gives_exhausted()
    {
        var b = new EffectBalance();
        var end = DateTimeOffset.UtcNow;
        Assert.Equal(StatusEffects.Rested, StatusEffects.FromSleep(8, end, b)!.Key);
        Assert.Equal(1.05, StatusEffects.FromSleep(8, end, b)!.XpMultiplier);
        Assert.Equal(StatusEffects.Tired, StatusEffects.FromSleep(4, end, b)!.Key);
        Assert.Null(StatusEffects.FromSleep(6, end, b));
        Assert.Null(StatusEffects.FromSleep(null, end, b));

        Assert.Null(StatusEffects.FromFatigue(new Dictionary<string, double> { ["chest"] = 30 }, b));
        var exhausted = StatusEffects.FromFatigue(new Dictionary<string, double> { ["chest"] = 80, ["triceps"] = 70, ["neck"] = 1 }, b)!;
        Assert.Equal(0.9, exhausted.DamageMultiplier);

        var effects = new[] { StatusEffects.FromSleep(8, end, b)!, StatusEffects.Penalized(end, new PenaltyBalance()) };
        Assert.Equal(1.05, StatusEffects.XpMultiplier(effects));
        Assert.Equal(0.95, StatusEffects.StatMultiplier(effects));
    }

    [Fact]
    public void Penalty_debuff_lowers_stat_totals_by_whole_points()
    {
        var s = new StatBreakdown("STR", 15, 5).WithMultiplier(0.95);
        Assert.Equal(-1, s.Effects);
        Assert.Equal(19, s.Total);
        Assert.Equal(0, new StatBreakdown("STR", 3, 0).WithMultiplier(1).Effects);
    }
}

public class MetricEvaluatorTests
{
    private static readonly Guid Gym = Guid.NewGuid(), Run = Guid.NewGuid(), PushUp = Guid.NewGuid(), Bench = Guid.NewGuid();
    private static readonly DateOnly D = new(2026, 12, 5);

    private static ActivityFact Fact(Guid sport, SportCategory cat, int hour, double minutes, double km = 0, params ExerciseFact[] ex) =>
        new(Guid.NewGuid(), DateTimeOffset.UtcNow, D, hour, sport, cat, cat == SportCategory.Cardio ? ["quads", "calves"] : [], minutes, km,
            true, false, 50, 1, 7, ex);

    private static readonly ActivityFact[] Facts =
    [
        Fact(Gym, SportCategory.Strength, 5, 60, 0,
            new ExerciseFact(PushUp, ["chest", "triceps"], 40, 3, 0, 15, 0),
            new ExerciseFact(Bench, ["chest"], 24, 3, 1440, 8, 60)),
        Fact(Run, SportCategory.Cardio, 23, 30, 5.2),
    ];

    private static double E(QuestMetric m, MetricFilter? f = null, MotivationSnapshot? s = null) => MetricEvaluator.Evaluate(m, f, Facts, s, 6, 23);

    [Fact]
    public void Counts_and_sums()
    {
        Assert.Equal(2, E(QuestMetric.Workouts));
        Assert.Equal(90, E(QuestMetric.Minutes));
        Assert.Equal(64, E(QuestMetric.Reps));
        Assert.Equal(6, E(QuestMetric.Sets));
        Assert.Equal(1440, E(QuestMetric.VolumeKg));
        Assert.Equal(5.2, E(QuestMetric.DistanceKm));
        Assert.Equal(2, E(QuestMetric.DistinctSports));
        Assert.Equal(2, E(QuestMetric.Routines));
        Assert.Equal(100, E(QuestMetric.Xp));
        Assert.Equal(2, E(QuestMetric.Records));
        Assert.Equal(1, E(QuestMetric.ActiveDays));
    }

    [Fact]
    public void Dawn_and_night_follow_the_local_hour()
    {
        Assert.Equal(1, E(QuestMetric.DawnWorkouts));
        Assert.Equal(1, E(QuestMetric.NightWorkouts));
    }

    [Fact]
    public void Filters_narrow_to_sport_exercise_muscle_and_category()
    {
        Assert.Equal(40, E(QuestMetric.Reps, new MetricFilter { ExerciseId = PushUp }));
        Assert.Equal(15, E(QuestMetric.BestSetReps, new MetricFilter { ExerciseId = PushUp }));
        Assert.Equal(60, E(QuestMetric.BestWeightKg));
        Assert.Equal(30, E(QuestMetric.Minutes, new MetricFilter { SportId = Run }));
        Assert.Equal(5.2, E(QuestMetric.BestDistanceKm, new MetricFilter { Category = SportCategory.Cardio }));
        Assert.Equal(1, E(QuestMetric.Workouts, new MetricFilter { Muscle = "triceps" }));
        Assert.Equal(1, E(QuestMetric.Workouts, new MetricFilter { Muscle = "calves" })); // via the sport's muscles
        Assert.Equal(6, E(QuestMetric.Sets, new MetricFilter { Muscle = "chest" }));
    }

    [Fact]
    public void State_metrics_read_the_snapshot()
    {
        var s = new MotivationSnapshot(4, 9, 7, 2, 30, 5);
        Assert.Equal(4, E(QuestMetric.CurrentStreak, s: s));
        Assert.Equal(9, E(QuestMetric.LongestStreak, s: s));
        Assert.Equal(7, E(QuestMetric.Level, s: s));
        Assert.Equal(2, E(QuestMetric.PenaltiesCleared, s: s));
        Assert.Equal(0, E(QuestMetric.Level));
    }

    [Fact]
    public void Combos_match_distinct_sports_and_required_categories()
    {
        var day = Facts.Select(f => (f.SportId, f.Category)).ToList();
        Assert.True(new ComboSpec { MinDistinctSports = 2 }.Matches(day));
        Assert.True(new ComboSpec { MinDistinctSports = 2, RequiredCategories = [SportCategory.Strength, SportCategory.Cardio] }.Matches(day));
        Assert.False(new ComboSpec { MinDistinctSports = 3 }.Matches(day));
        Assert.False(new ComboSpec { MinDistinctSports = 1, RequiredCategories = [SportCategory.Mobility] }.Matches(day));
    }
}

public class QuestAndGoalTests
{
    private static readonly DateOnly D = new(2026, 12, 5);

    private static UserQuest Quest() => UserQuest.Create(Guid.NewGuid(), UserQuestKind.Daily, null, null, new LocalizedText("q"), new LocalizedText(""),
        "x", QuestMetric.Reps, new MetricFilter(), 20, new Reward { Xp = 30 }, D, D, DateTimeOffset.UtcNow);

    [Fact]
    public void Completion_is_revocable_while_open_and_frozen_after_close()
    {
        var q = Quest();
        q.Track(25, DateTimeOffset.UtcNow);
        Assert.Equal(QuestStatus.Completed, q.Status);
        q.Track(10, DateTimeOffset.UtcNow); // the workout behind it was deleted
        Assert.Equal(QuestStatus.Active, q.Status);
        q.Close();
        Assert.Equal(QuestStatus.Failed, q.Status);
        Assert.False(q.Track(50, DateTimeOffset.UtcNow));
        Assert.Equal(QuestStatus.Failed, q.Status);
    }

    [Fact]
    public void Goals_validate_and_complete()
    {
        var b = new GoalBalance();
        Assert.Throws<DomainException>(() => UserGoal.Create(Guid.NewGuid(), "x", QuestMetric.Reps, new(), 10, D, D.AddDays(5), b, DateTimeOffset.UtcNow));
        Assert.Throws<DomainException>(() => UserGoal.Create(Guid.NewGuid(), "20 pull-ups", QuestMetric.Reps, new(), 10, D, D, b, DateTimeOffset.UtcNow));
        Assert.Throws<DomainException>(() => UserGoal.Create(Guid.NewGuid(), "level", QuestMetric.Level, new(), 10, D, D.AddDays(5), b, DateTimeOffset.UtcNow));
        var g = UserGoal.Create(Guid.NewGuid(), "20 pull-ups", QuestMetric.BestSetReps, new(), 20, D, D.AddDays(25), b, DateTimeOffset.UtcNow);
        Assert.False(g.Track(12, D, DateTimeOffset.UtcNow));
        Assert.True(g.Track(20, D.AddDays(3), DateTimeOffset.UtcNow));
        Assert.Equal(GoalStatus.Completed, g.Status);
        var late = UserGoal.Create(Guid.NewGuid(), "100 km", QuestMetric.DistanceKm, new(), 100, D, D.AddDays(2), b, DateTimeOffset.UtcNow);
        late.Track(50, D.AddDays(3), DateTimeOffset.UtcNow);
        Assert.Equal(GoalStatus.Expired, late.Status);
    }

    [Fact]
    public void Helper_quests_split_the_remaining_work_over_the_days_left()
    {
        Assert.Equal(10, GoalRules.HelperTarget(QuestMetric.DistanceKm, 100, 50, D, D.AddDays(4)));  // 50 km over 5 days
        Assert.Equal(1, GoalRules.HelperTarget(QuestMetric.Reps, 100, 100, D, D.AddDays(4)));
        Assert.Equal(3, GoalRules.HelperTarget(QuestMetric.BestSetReps, 20, 5, D, D.AddDays(4)));   // practice sets
        Assert.Equal(QuestMetric.Sets, GoalRules.HelperMetric(QuestMetric.BestSetReps));
        Assert.Equal(QuestMetric.DistanceKm, GoalRules.HelperMetric(QuestMetric.BestDistanceKm));
    }
}

public class ContentSpecTests
{
    [Fact]
    public void Specs_validate_their_numbers()
    {
        Assert.Throws<DomainException>(() => new QuestSpec { Name = new("x"), BaseTarget = 0 }.Validate());
        Assert.Throws<DomainException>(() => new QuestSpec { Name = new("x"), Kind = QuestKind.Daily, Metric = QuestMetric.Level }.Validate());
        new QuestSpec { Name = new("x"), Kind = QuestKind.Hidden, Metric = QuestMetric.Level, BaseTarget = 5 }.Validate();
        Assert.Throws<DomainException>(() => new AchievementSpec
        {
            Name = new("x"), Tiers = [new() { Threshold = 10 }, new() { Threshold = 5 }],
        }.Validate());
        Assert.Throws<DomainException>(() => new LockSpec { Feature = "workouts", Name = new("x"), MinLevel = 5 }.Validate());
        Assert.Throws<DomainException>(() => new Reward { Stats = new() { ["XYZ"] = 1 } }.Validate("r"));
    }

    [Fact]
    public void Content_json_uses_readable_enum_names_and_is_canonicalised()
    {
        var json = ContentService.Validate(ContentTypes.Quest, JsonNode.Parse("""
            { "name": { "tr": "Şınav" }, "kind": "Daily", "metric": "Reps", "baseTarget": 20, "reward": { "xp": 40, "stats": { "str": 1 } } }
            """));
        Assert.Contains("\"metric\":\"Reps\"", json);
        Assert.Contains("\"kind\":\"Daily\"", json);
        var ex = Assert.Throws<DomainException>(() => ContentService.Validate(ContentTypes.Quest, JsonNode.Parse("""{ "name": { "tr": "" } }""")));
        Assert.Equal("DOMAIN_RULE", ex.Code);
        Assert.Throws<DomainException>(() => ContentService.Validate("nope", JsonNode.Parse("{}")));
    }
}

public class StreakRewardTests
{
    [Fact]
    public void Streak_effects_and_dawn_bonus_shape_workout_xp()
    {
        var b = new GameBalance();
        var load = new TrainingLoadResult(10, [new PointSource("exercise", Guid.NewGuid(), 10, new Dictionary<string, double> { ["STR"] = 1 })],
            new Dictionary<string, double>());
        var plain = RewardCalculator.Calculate(load, false, false, new RewardContext(new Dictionary<string, double>(), 0, false, 0), b);
        Assert.Equal(50, plain.Xp);

        var boosted = RewardCalculator.Calculate(load, false, false, new RewardContext(new Dictionary<string, double>(), 0, false, 0)
        {
            StreakMultiplier = 1.1, EffectMultiplier = 1.05, TimeOfDayXp = 10, TimeOfDayWil = 1, StreakWil = 0.5,
        }, b);
        Assert.Equal(58 + 10, boosted.Xp); // 50 × 1.1 × 1.05 = 57.75 → 58, + 10 dawn
        Assert.Equal(1.5, boosted.StatProgress["WIL"]);
        Assert.Equal(1.1, boosted.StreakMultiplier);
    }
}
