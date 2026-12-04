using AwakenFit.Domain;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Profiles;
using AwakenFit.Domain.Progression;
using AwakenFit.Domain.Workouts;
using static AwakenFit.Tests.Domain.WorkoutTests;

namespace AwakenFit.Tests.Domain;

public class LevelingTests
{
    private static readonly LevelingBalance B = new();

    [Theory]
    [InlineData(1, 100)]   // 100 × 1^1.5
    [InlineData(2, 283)]   // 100 × 2^1.5 = 282.8
    [InlineData(4, 800)]
    [InlineData(10, 3162)]
    public void Xp_to_next_follows_spec_curve(int level, long expected) => Assert.Equal(expected, Leveling.XpToNext(level, B));

    [Fact]
    public void Level_is_derived_from_total_xp()
    {
        Assert.Equal(new LevelInfo(1, 0, 100, 0, false), Leveling.FromTotalXp(0, B));
        Assert.Equal(1, Leveling.FromTotalXp(99, B).Level);
        var l2 = Leveling.FromTotalXp(100, B);
        Assert.Equal((2, 0L, 283L), (l2.Level, l2.XpIntoLevel, l2.XpForNext));
        Assert.Equal(3, Leveling.FromTotalXp(383, B).Level);
        Assert.Equal(Leveling.TotalXpForLevel(10, B), Enumerable.Range(1, 9).Sum(l => Leveling.XpToNext(l, B)));
        Assert.Equal(10, Leveling.FromTotalXp(Leveling.TotalXpForLevel(10, B), B).Level);
    }

    [Fact]
    public void Max_level_stops_the_curve()
    {
        var b = B with { MaxLevel = 3 };
        var info = Leveling.FromTotalXp(1_000_000, b);
        Assert.True(info.IsMax);
        Assert.Equal(3, info.Level);
    }
}

public class StatGrowthTests
{
    private static readonly StatGrowthBalance B = new();

    [Fact]
    public void Cost_grows_8_percent_per_point()
    {
        Assert.Equal(10, StatGrowth.Cost(0, B), 6);
        Assert.Equal(10.8, StatGrowth.Cost(1, B), 6);
        Assert.Equal(10 * Math.Pow(1.08, 20), StatGrowth.Cost(20, B), 6);
    }

    [Fact]
    public void Value_comes_from_accumulated_progress()
    {
        Assert.Equal(0, StatGrowth.FromProgress(9.99, B).Value);
        var one = StatGrowth.FromProgress(10, B);
        Assert.Equal((1, 0.0), (one.Value, Math.Round(one.ProgressInto, 6)));
        var info = StatGrowth.FromProgress(25, B);
        Assert.Equal(2, info.Value);               // 10 + 10.8 = 20.8
        Assert.Equal(4.2, info.ProgressInto, 6);
        Assert.Equal(10 * 1.08 * 1.08, info.CostForNext, 6);
    }

    [Fact]
    public void Exact_total_cost_lands_on_the_value_for_admin_edits()
    {
        foreach (var v in new[] { 1, 7, 30, 75 })
            Assert.Equal(v, StatGrowth.FromProgress(StatGrowth.TotalCostFor(v, B), B).Value);
    }

    [Fact]
    public void Higher_stats_get_harder()
    {
        var low = StatGrowth.TotalCostFor(10, B);
        var high = StatGrowth.TotalCostFor(20, B) - low;
        Assert.True(high > low * 2);
    }
}

public class TrainingLoadTests
{
    private static readonly GameBalance B = new();

    private static Workout Strength(Sport gym, Exercise ex, params SetInput[] sets) =>
        Workout.Create(Guid.NewGuid(), Guid.NewGuid().ToString(), new WorkoutInput(gym.Id, Now.AddHours(-1), 3600, null, null, null, null,
            false, false, null, null, null, [new ExerciseInput(ex.Id, null, GroupType.None, null, sets)]), gym,
            new Dictionary<Guid, Exercise> { [ex.Id] = ex }, Rules, Now);

    internal static Workout RunWorkout(Sport run, int minutes, double meters, Intensity intensity, DateTimeOffset? at = null) =>
        Workout.Create(Guid.NewGuid(), Guid.NewGuid().ToString(), new WorkoutInput(run.Id, at ?? Now.AddHours(-2), minutes * 60, intensity, meters,
            null, null, false, false, null, null, null, []), run, new Dictionary<Guid, Exercise>(), Rules, Now);

    [Fact]
    public void Weighted_set_points_use_reps_volume_rpe_and_warmup_share()
    {
        var gym = Gym();
        var bench = Bench(gym.Id);
        var w = Strength(gym, bench, new SetInput(10, 60, null, null, null, false), new SetInput(10, 60, null, null, 10, false),
            new SetInput(10, 20, null, null, null, true));
        var load = TrainingLoad.Compute(w, gym, new Dictionary<Guid, Exercise> { [bench.Id] = bench }, B);
        // 1 + 10×0.1 + 600×0.001 = 2.6 ; RPE 10 → ×1.2 = 3.12 ; warm-up (1 + 1 + 0.2) × 0.3 = 0.66
        Assert.Equal(2.6 + 3.12 + 0.66, load.Points, 3);
        Assert.Equal("STR", Assert.Single(load.Sources).Weights.Keys.Single());
        Assert.Equal(Math.Round(load.Points * 3, 2), load.MuscleLoads["chest"]);
    }

    [Fact]
    public void Session_points_scale_with_minutes_intensity_and_distance()
    {
        var run = Run();
        run.SetBodyProfile(["quads", "calves"], 25);
        var load = TrainingLoad.Compute(RunWorkout(run, 30, 5000, Intensity.Moderate), run, new Dictionary<Guid, Exercise>(), B);
        Assert.Equal(30 + 2.5, load.Points, 3);
        Assert.Equal(48.75, load.MuscleLoads["quads"], 2);
        var hard = TrainingLoad.Compute(RunWorkout(run, 30, 5000, Intensity.Hard), run, new Dictionary<Guid, Exercise>(), B);
        Assert.Equal(42 + 2.5, hard.Points, 3);
    }
}

public class FatigueTests
{
    private static readonly FatigueBalance B = new();

    [Fact]
    public void Fatigue_halves_every_half_life_and_caps_at_100()
    {
        var t0 = Now;
        var events = new[] { new FatigueModel.LoadEvent(t0, new Dictionary<string, double> { ["chest"] = 80 }) };
        Assert.Equal(40, FatigueModel.At(t0.AddHours(24), events, B)["chest"], 1);
        Assert.Equal(20, FatigueModel.At(t0.AddHours(48), events, B)["chest"], 1);
        Assert.Empty(FatigueModel.At(t0.AddDays(8), events, B));
        var twice = events.Append(new FatigueModel.LoadEvent(t0.AddHours(1), new Dictionary<string, double> { ["chest"] = 90 }));
        Assert.Equal(100, FatigueModel.At(t0.AddHours(2), twice, B)["chest"]);
    }

    [Fact]
    public void Multiplier_is_one_minus_fatigue_over_200_weighted_by_load()
    {
        var loads = new Dictionary<string, double> { ["chest"] = 30, ["triceps"] = 10 };
        Assert.Equal(1, FatigueModel.Multiplier(loads, new Dictionary<string, double>(), B));
        var fatigue = new Dictionary<string, double> { ["chest"] = 100, ["triceps"] = 0 };
        Assert.Equal((30 * 0.5 + 10 * 1.0) / 40, FatigueModel.Multiplier(loads, fatigue, B), 4);
    }
}

public class RewardCalculatorTests
{
    private static readonly GameBalance B = new();
    private static readonly Dictionary<string, double> NoFatigue = new();

    private static TrainingLoadResult Load(double points) =>
        new(points, [new PointSource(TrainingLoad.SourceExercise, Guid.NewGuid(), points, new Dictionary<string, double> { ["STR"] = 0.7, ["END"] = 0.3 })],
            new Dictionary<string, double> { ["chest"] = points * 3 });

    [Fact]
    public void Xp_and_stats_follow_points_and_weights()
    {
        var r = RewardCalculator.Calculate(Load(60), false, false, new RewardContext(NoFatigue, 0, false, 0), B);
        Assert.Equal(300, r.Xp);
        Assert.Equal(42, r.StatProgress["STR"], 3);
        Assert.Equal(18, r.StatProgress["END"], 3);
    }

    [Fact]
    public void Routines_records_and_recovery_add_bonuses()
    {
        var r = RewardCalculator.Calculate(Load(60), true, true, new RewardContext(NoFatigue, 0, true, 5), B);
        // 60 × 5 × 1.1 = 330, + 10 + 10 + min(5,3) × 25
        Assert.Equal(330 + 20 + 75, r.Xp);
        Assert.Equal(2, r.StatProgress["INT"], 3);
        Assert.Equal(2, r.StatProgress["FLX"], 3);
    }

    [Fact]
    public void Fatigue_reduces_xp_and_stat_progress()
    {
        var tired = new Dictionary<string, double> { ["chest"] = 100 };
        var r = RewardCalculator.Calculate(Load(60), false, false, new RewardContext(tired, 0, false, 0), B);
        Assert.Equal(0.5, r.FatigueMultiplier);
        Assert.Equal(150, r.Xp);
        Assert.Equal(21, r.StatProgress["STR"], 3);
    }

    [Fact]
    public void Daily_cap_limits_xp_and_scales_stats()
    {
        var r = RewardCalculator.Calculate(Load(60), false, false, new RewardContext(NoFatigue, 1350, false, 0), B);
        Assert.Equal(300, r.XpBeforeCap);
        Assert.Equal(150, r.Xp);
        Assert.Equal(21, r.StatProgress["STR"], 3);
        var none = RewardCalculator.Calculate(Load(60), false, false, new RewardContext(NoFatigue, 2000, false, 0), B);
        Assert.Equal(0, none.Xp);
        Assert.Empty(none.StatProgress);
    }
}

public class PersonalRecordTests
{
    [Fact]
    public void First_entry_is_a_baseline_and_improvements_are_records()
    {
        var run = Run();
        var none = new Dictionary<Guid, Exercise>();
        var bests = new Dictionary<string, RecordValue>();
        var first = PersonalRecords.Extract(TrainingLoadTests.RunWorkout(run, 30, 5000, Intensity.Moderate), run, none);
        Assert.Empty(PersonalRecords.Detect(bests, first));
        PersonalRecords.Accumulate(bests, first);

        var faster = PersonalRecords.Extract(TrainingLoadTests.RunWorkout(run, 25, 5000, Intensity.Hard), run, none);
        var hits = PersonalRecords.Detect(bests, faster);
        var pace = Assert.Single(hits);
        Assert.Equal(RecordTypes.FastestPace, pace.Type);
        Assert.Equal(300, pace.Value); // 5:00 / km
        Assert.Equal(360, pace.Previous);
    }

    [Fact]
    public void Strength_records_track_weight_and_e1rm_without_warmups()
    {
        var gym = Gym();
        var bench = Bench(gym.Id);
        var ex = new Dictionary<Guid, Exercise> { [bench.Id] = bench };
        var w = Workout.Create(Guid.NewGuid(), "x", new WorkoutInput(gym.Id, Now.AddHours(-1), 3600, null, null, null, null, false, false, null, null, null,
            [new ExerciseInput(bench.Id, null, GroupType.None, null, [new SetInput(1, 140, null, null, null, true), new SetInput(5, 100, null, null, null, false)])]),
            gym, ex, Rules, Now);
        var values = PersonalRecords.Extract(w, gym, ex).ToDictionary(v => v.Type, v => v.Value);
        Assert.Equal(100, values[RecordTypes.MaxWeight]);
        Assert.Equal(OneRepMax.Estimate(100, 5), values[RecordTypes.BestE1rm]);
    }
}

public class AntiCheatTests
{
    private static readonly AntiCheatBalance B = new();

    [Fact]
    public void Impossible_running_speed_is_flagged()
    {
        var run = Run();
        run.SetBodyProfile(["quads"], 25);
        var none = new Dictionary<Guid, Exercise>();
        Assert.Null(AntiCheat.Check(TrainingLoadTests.RunWorkout(run, 30, 6000, Intensity.Hard), run, none, [], [], B)); // 12 km/h
        Assert.Equal(AntiCheatReasons.ImpossibleSpeed,
            AntiCheat.Check(TrainingLoadTests.RunWorkout(run, 30, 15000, Intensity.Hard), run, none, [], [], B)); // 30 km/h
    }

    [Fact]
    public void Daily_rep_limit_counts_other_workouts_of_the_day()
    {
        var gym = Gym();
        var pushUp = Exercise.Create(gym.Id, "push-up", new("Şınav"), ExerciseTracking.BodyweightReps, ["chest"], null, new Dictionary<string, double> { ["STR"] = 1 });
        var ex = new Dictionary<Guid, Exercise> { [pushUp.Id] = pushUp };
        Workout Make(int reps, int sets) => Workout.Create(Guid.NewGuid(), Guid.NewGuid().ToString(), new WorkoutInput(gym.Id, Now.AddHours(-1), 600, null, null,
            null, null, false, false, null, null, null, [new ExerciseInput(pushUp.Id, null, GroupType.None, null,
                Enumerable.Repeat(new SetInput(reps, null, null, null, null, false), sets).ToList())]), gym, ex, Rules, Now);
        var morning = Make(100, 10);
        Assert.Null(AntiCheat.Check(Make(100, 9), gym, ex, [morning], [], B));
        Assert.Equal(AntiCheatReasons.DailyLimit, AntiCheat.Check(Make(100, 11), gym, ex, [morning], [], B));
    }

    [Fact]
    public void Sudden_jump_needs_history()
    {
        var gym = Gym();
        var bench = Bench(gym.Id);
        var ex = new Dictionary<Guid, Exercise> { [bench.Id] = bench };
        Workout Make(double kg) => Workout.Create(Guid.NewGuid(), Guid.NewGuid().ToString(), new WorkoutInput(gym.Id, Now.AddHours(-1), 3600, null, null,
            null, null, false, false, null, null, null, [new ExerciseInput(bench.Id, null, GroupType.None, null, [new SetInput(5, kg, null, null, null, false)])]),
            gym, ex, Rules, Now);
        var history = new[] { Make(60), Make(62), Make(65) };
        Assert.Null(AntiCheat.Check(Make(90), gym, ex, [], history[..2], B));   // not enough history
        Assert.Null(AntiCheat.Check(Make(90), gym, ex, [], history, B));        // 90 < 65 × 1.5
        Assert.Equal(AntiCheatReasons.SuddenJump, AntiCheat.Check(Make(120), gym, ex, [], history, B));
    }
}

public class DerivedStatsTests
{
    private static readonly DerivedBalance B = new();

    [Fact]
    public void Base_values_match_spec_at_zero_stats()
    {
        var d = DerivedStats.Compute(new Dictionary<string, int>(), 1, B).ToDictionary(x => x.Key, x => x.Value);
        Assert.Equal(105, d["maxHp"]);   // 100 + level 1 × 5
        Assert.Equal(52, d["maxMp"]);
        Assert.Equal(10, d["physicalDamage"]);
        Assert.Equal(85, d["hitRate"]);
        Assert.Equal(5, d["dodgeRate"]);
        Assert.Equal(150, d["critDamage"]);
        Assert.Equal(1, d["attackSpeed"]);
    }

    [Fact]
    public void Stats_feed_values_and_caps_apply()
    {
        var stats = new Dictionary<string, int> { ["END"] = 10, ["STR"] = 5, ["AGI"] = 300, ["CHA"] = 100 };
        var d = DerivedStats.Compute(stats, 3, B).ToDictionary(x => x.Key);
        Assert.Equal(100 + 100 + 5 + 15, d["maxHp"].Value);
        Assert.Equal(60, d["dodgeRate"].Value);          // 5 + 90 → capped
        Assert.True(d["dodgeRate"].Capped);
        Assert.Equal(30, d["marketDiscount"].Value);     // 50 → capped at 30
        Assert.Equal(3, d["damageReduction"].Value);     // END 10 × 0.3
        Assert.Contains(d["maxHp"].Parts, p => p.Source == "END" && p.Amount == 100);
    }

    [Fact]
    public void One_point_preview_lists_every_affected_value()
    {
        var effects = DerivedStats.EffectOfOnePoint("END", new Dictionary<string, int>(), 1, B).ToDictionary(e => e.Key, e => e.Delta);
        Assert.Equal(10, effects["maxHp"]);
        Assert.Equal(0.5, effects["defense"]);
        Assert.Equal(0.3, effects["damageReduction"], 6);
        Assert.Equal(3, effects.Count);
    }
}

public class UserProgressTests
{
    private static readonly LevelingBalance B = new();

    [Fact]
    public void Free_points_come_from_levels_and_allocation_is_validated()
    {
        var p = UserProgress.Create(Guid.NewGuid(), Now);
        p.SetTotals(Leveling.TotalXpForLevel(3, B), new Dictionary<string, double>(), 1, Now);
        Assert.Equal(11, p.FreePoints(B)); // 2 levels × 5 + 1 bonus
        var spent = p.Allocate(new Dictionary<string, int> { ["str"] = 4, ["AGI"] = 2, ["LUK"] = 0 }, B, Now);
        Assert.Equal(new Dictionary<string, int> { ["STR"] = 4, ["AGI"] = 2 }, spent);
        Assert.Equal(5, p.FreePoints(B));
        Assert.Equal("ALLOCATION_NOT_ENOUGH", Assert.Throws<DomainException>(() => p.Allocate(new Dictionary<string, int> { ["STR"] = 6 }, B, Now)).Code);
        Assert.Equal("STAT_UNKNOWN", Assert.Throws<DomainException>(() => p.Allocate(new Dictionary<string, int> { ["XYZ"] = 1 }, B, Now)).Code);
    }

    [Fact]
    public void Reset_clears_everything_and_marks_the_moment()
    {
        var p = UserProgress.Create(Guid.NewGuid(), Now);
        p.SetTotals(5000, new Dictionary<string, double> { ["STR"] = 50 }, 3, Now);
        p.Reset(Now);
        Assert.Equal((0L, 0, 0), (p.TotalXp, p.TrainingProgress.Count, p.FreePoints(B)));
        Assert.Equal(Now, p.ResetAt);
    }
}

public class GameBalanceTests
{
    [Fact]
    public void Defaults_are_valid_and_ranges_are_enforced()
    {
        new GameBalance().Validate();
        var bad = new GameBalance { Leveling = new LevelingBalance { XpExponent = 9 } };
        Assert.Equal("BALANCE_INVALID", Assert.Throws<DomainException>(bad.Validate).Code);
        var badCap = new GameBalance { Derived = new DerivedBalance { DodgeCap = 150 } };
        Assert.Throws<DomainException>(badCap.Validate);
    }
}

public class ProfileTests
{
    [Fact]
    public void Bio_and_favorites_are_limited()
    {
        var p = UserProfile.Create(Guid.NewGuid(), Now);
        p.Update("  Avcı \n olmak  ", [Guid.NewGuid()], ProfileVisibility.Public, Now);
        Assert.Equal("Avcı   olmak", p.Bio);
        Assert.Equal("BIO_TOO_LONG", Assert.Throws<DomainException>(() => p.Update(new string('a', 201), null, ProfileVisibility.Public, Now)).Code);
        Assert.Equal("TOO_MANY_FAVORITES", Assert.Throws<DomainException>(() =>
            p.Update(null, Enumerable.Range(0, 6).Select(_ => Guid.NewGuid()), ProfileVisibility.Private, Now)).Code);
    }

    [Fact]
    public void Streaks_count_consecutive_days()
    {
        var today = new DateOnly(2026, 12, 5);
        var days = new[] { today.AddDays(-10), today.AddDays(-9), today.AddDays(-8), today.AddDays(-2), today.AddDays(-1) };
        Assert.Equal((2, 3), AwakenFit.Application.Profiles.ProfileService.Streaks(days, today));
        Assert.Equal((0, 3), AwakenFit.Application.Profiles.ProfileService.Streaks(days, today.AddDays(2)));
    }
}
