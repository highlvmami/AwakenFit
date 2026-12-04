using AwakenFit.Domain;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Photos;
using AwakenFit.Domain.Settings;
using AwakenFit.Domain.Stats;
using AwakenFit.Domain.Templates;
using AwakenFit.Domain.Workouts;

namespace AwakenFit.Tests.Domain;

public class StatWeightsTests
{
    [Fact]
    public void Accepts_weights_that_sum_to_one_and_normalizes_keys()
    {
        var w = StatWeights.Normalize(new Dictionary<string, double> { ["str"] = 0.7, ["END"] = 0.3 });
        Assert.Equal(0.7, w["STR"]);
        Assert.Equal(0.3, w["END"]);
    }

    [Fact]
    public void Empty_is_allowed() => Assert.Empty(StatWeights.Normalize(null));

    [Theory]
    [InlineData("STR", 0.5)]
    [InlineData("XYZ", 1.0)]
    [InlineData("STR", 1.2)]
    public void Rejects_invalid(string key, double value) =>
        Assert.Throws<DomainException>(() => StatWeights.Normalize(new Dictionary<string, double> { [key] = value }));

    [Fact]
    public void Drops_zero_weights() =>
        Assert.Single(StatWeights.Normalize(new Dictionary<string, double> { ["STR"] = 1, ["END"] = 0 }));
}

public class OneRepMaxTests
{
    [Fact]
    public void Single_rep_is_the_weight() => Assert.Equal(100, OneRepMax.Estimate(100, 1));

    [Fact]
    public void Epley_and_brzycki_known_values()
    {
        Assert.Equal(116.67, Math.Round(OneRepMax.Epley(100, 5), 2));
        Assert.Equal(112.5, Math.Round(OneRepMax.Brzycki(100, 5), 2));
        Assert.Equal(114.6, OneRepMax.Estimate(100, 5)); // average, rounded to 0.1
    }

    [Fact]
    public void High_reps_use_epley_only() => Assert.Equal(Math.Round(OneRepMax.Epley(50, 15), 1), OneRepMax.Estimate(50, 15));

    [Theory]
    [InlineData(0, 5)]
    [InlineData(100, 0)]
    [InlineData(-5, 3)]
    public void Invalid_input_is_zero(double w, int r) => Assert.Equal(0, OneRepMax.Estimate(w, r));
}

public class WorkoutRulesTests
{
    [Fact]
    public void Defaults_are_valid() => new WorkoutRules().Validate();

    [Fact]
    public void Out_of_range_is_rejected() =>
        Assert.Throws<DomainException>(() => (new WorkoutRules() with { PhotoJpegQuality = 5 }).Validate());
}

public class PerceptualHashTests
{
    [Fact]
    public void Same_pattern_has_zero_distance_and_brightness_shift_is_robust()
    {
        var a = Enumerable.Range(0, 64).Select(i => (byte)(i * 3)).ToArray();
        var b = a.Select(v => (byte)Math.Min(255, v + 20)).ToArray();
        Assert.Equal(0, PerceptualHash.Distance(PerceptualHash.Average(a), PerceptualHash.Average(b)));
    }

    [Fact]
    public void Inverted_image_is_far()
    {
        var a = Enumerable.Range(0, 64).Select(i => (byte)(i * 3)).ToArray();
        var inv = a.Select(v => (byte)(255 - v)).ToArray();
        Assert.True(PerceptualHash.Distance(PerceptualHash.Average(a), PerceptualHash.Average(inv)) > 50);
    }

    [Fact]
    public void Photo_can_only_be_attached_once()
    {
        var p = WorkoutPhoto.Create(Guid.NewGuid(), "x.jpg", "abc", 1, 10, 10, 100, null, DateTimeOffset.UtcNow);
        var w = Guid.NewGuid();
        p.AttachTo(w);
        p.AttachTo(w); // same workout is fine (edit)
        var ex = Assert.Throws<DomainException>(() => p.AttachTo(Guid.NewGuid()));
        Assert.Equal("PHOTO_ALREADY_USED", ex.Code);
    }
}

public class WorkoutTests
{
    internal static readonly DateTimeOffset Now = new(2026, 12, 4, 18, 0, 0, TimeSpan.Zero);
    internal static readonly WorkoutRules Rules = new();

    internal static Sport Gym() => Sport.Create("fitness", new("Fitness"), "🏋️", SportCategory.Strength, LoggingMode.ExerciseSets, false, false, false, null, 1);
    internal static Sport Run() => Sport.Create("running", new("Koşu"), "🏃", SportCategory.Cardio, LoggingMode.Session, true, true, false,
        new Dictionary<string, double> { ["END"] = 0.7, ["AGI"] = 0.3 }, 2);
    internal static Sport Pitch() => Sport.Create("hali-saha", new("Halı saha"), "🥅", SportCategory.Team, LoggingMode.Session, false, true, true,
        new Dictionary<string, double> { ["END"] = 1 }, 3);

    internal static Exercise Bench(Guid sportId) => Exercise.Create(sportId, "bench", new("Bench"), ExerciseTracking.WeightReps, ["chest"], null,
        new Dictionary<string, double> { ["STR"] = 1 });
    internal static Exercise Plank(Guid sportId) => Exercise.Create(sportId, "plank", new("Plank"), ExerciseTracking.Duration, ["abs"], null,
        new Dictionary<string, double> { ["END"] = 1 });

    private static WorkoutInput Input(Sport s, params ExerciseInput[] ex) =>
        new(s.Id, Now.AddHours(-1), 3600, null, null, null, null, true, false, null, null, null, ex);

    [Fact]
    public void Creates_strength_workout_and_computes_volume()
    {
        var gym = Gym();
        var bench = Bench(gym.Id);
        var w = Workout.Create(Guid.NewGuid(), "c1", Input(gym, new ExerciseInput(bench.Id, null, GroupType.None, " ağır gün ",
            [new SetInput(10, 40, null, null, null, true), new SetInput(5, 100, null, null, 8, false), new SetInput(5, 100, null, null, 9, false)])),
            gym, new Dictionary<Guid, Exercise> { [bench.Id] = bench }, Rules, Now);
        Assert.Equal(1000, w.VolumeKg); // warm-up excluded
        Assert.Equal("ağır gün", w.Exercises[0].Notes);
        Assert.Equal(ReviewStatus.Approved, w.ReviewStatus);
    }

    [Fact]
    public void Rejects_future_and_too_old_dates()
    {
        var run = Run();
        var future = new WorkoutInput(run.Id, Now.AddHours(1), 1800, Intensity.Easy, 5000, null, null, false, false, null, null, null, []);
        Assert.Throws<DomainException>(() => Workout.Create(Guid.NewGuid(), "c", future, run, new Dictionary<Guid, Exercise>(), Rules, Now));
        var old = future with { StartedAt = Now.AddDays(-8) };
        Assert.Equal("BACKDATE_LIMIT", Assert.Throws<DomainException>(() => Workout.Create(Guid.NewGuid(), "c", old, run, new Dictionary<Guid, Exercise>(), Rules, Now)).Code);
    }

    [Fact]
    public void Session_sport_requires_duration_and_intensity()
    {
        var run = Run();
        var input = new WorkoutInput(run.Id, Now.AddHours(-1), 1800, null, 5000, 6, null, false, false, null, null, null, []);
        Assert.Throws<DomainException>(() => Workout.Create(Guid.NewGuid(), "c", input, run, new Dictionary<Guid, Exercise>(), Rules, Now));
        var ok = Workout.Create(Guid.NewGuid(), "c", input with { Intensity = Intensity.Moderate }, run, new Dictionary<Guid, Exercise>(), Rules, Now);
        Assert.Equal(5000, ok.DistanceMeters);
    }

    [Fact]
    public void Photo_sport_requires_photo()
    {
        var pitch = Pitch();
        var input = new WorkoutInput(pitch.Id, Now.AddHours(-2), 3600, Intensity.Hard, null, null, null, false, false, null, null, null, []);
        Assert.Equal("PHOTO_REQUIRED", Assert.Throws<DomainException>(() => Workout.Create(Guid.NewGuid(), "c", input, pitch, new Dictionary<Guid, Exercise>(), Rules, Now)).Code);
        Workout.Create(Guid.NewGuid(), "c", input with { PhotoId = Guid.NewGuid() }, pitch, new Dictionary<Guid, Exercise>(), Rules, Now);
    }

    [Fact]
    public void Superset_needs_two_members_with_same_type()
    {
        var gym = Gym();
        var bench = Bench(gym.Id);
        var plank = Plank(gym.Id);
        var map = new Dictionary<Guid, Exercise> { [bench.Id] = bench, [plank.Id] = plank };
        var benchSet = new List<SetInput> { new(5, 80, null, null, null, false) };
        var plankSet = new List<SetInput> { new(null, null, 60, null, null, false) };

        Assert.Throws<DomainException>(() => Workout.Create(Guid.NewGuid(), "c", Input(gym,
            new ExerciseInput(bench.Id, "a", GroupType.Superset, null, benchSet)), gym, map, Rules, Now));
        Assert.Throws<DomainException>(() => Workout.Create(Guid.NewGuid(), "c", Input(gym,
            new ExerciseInput(bench.Id, "a", GroupType.Superset, null, benchSet),
            new ExerciseInput(plank.Id, "a", GroupType.Circuit, null, plankSet)), gym, map, Rules, Now));
        var ok = Workout.Create(Guid.NewGuid(), "c", Input(gym,
            new ExerciseInput(bench.Id, "a", GroupType.Superset, null, benchSet),
            new ExerciseInput(plank.Id, "a", GroupType.Superset, null, plankSet)), gym, map, Rules, Now);
        Assert.All(ok.Exercises, e => Assert.Equal(GroupType.Superset, e.GroupType));
    }

    [Fact]
    public void Sets_are_validated_by_tracking_type()
    {
        var gym = Gym();
        var plank = Plank(gym.Id);
        var map = new Dictionary<Guid, Exercise> { [plank.Id] = plank };
        Assert.Throws<DomainException>(() => Workout.Create(Guid.NewGuid(), "c", Input(gym,
            new ExerciseInput(plank.Id, null, GroupType.None, null, [new SetInput(10, null, null, null, null, false)])), gym, map, Rules, Now));
        Assert.Throws<DomainException>(() => Workout.Create(Guid.NewGuid(), "c", Input(gym,
            new ExerciseInput(plank.Id, null, GroupType.None, null, [new SetInput(null, null, 60, null, 11, false)])), gym, map, Rules, Now));
    }

    [Fact]
    public void Weight_limit_comes_from_rules()
    {
        var gym = Gym();
        var bench = Bench(gym.Id);
        var map = new Dictionary<Guid, Exercise> { [bench.Id] = bench };
        Assert.Throws<DomainException>(() => Workout.Create(Guid.NewGuid(), "c", Input(gym,
            new ExerciseInput(bench.Id, null, GroupType.None, null, [new SetInput(1, 700, null, null, null, false)])), gym, map, Rules, Now));
    }

    [Fact]
    public void Restore_only_within_window()
    {
        var run = Run();
        var w = Workout.Create(Guid.NewGuid(), "c", new WorkoutInput(run.Id, Now.AddHours(-1), 1800, Intensity.Easy, null, null, null, false, false, null, null, null, []),
            run, new Dictionary<Guid, Exercise>(), Rules, Now);
        w.SoftDelete(Now);
        w.Restore(Now.AddMinutes(1), Rules);
        Assert.Null(w.DeletedAt);
        w.SoftDelete(Now);
        Assert.Equal("RESTORE_WINDOW_PASSED", Assert.Throws<DomainException>(() => w.Restore(Now.AddHours(25), Rules)).Code);
    }
}

public class TemplateAndSettingsTests
{
    [Fact]
    public void User_template_cannot_join_a_program()
    {
        var gym = WorkoutTests.Gym();
        var bench = WorkoutTests.Bench(gym.Id);
        var map = new Dictionary<Guid, Exercise> { [bench.Id] = bench };
        var items = new List<TemplateItemInput> { new(bench.Id, null, GroupType.None, 3, 8, 60, null, null, 120) };
        Assert.Throws<DomainException>(() => WorkoutTemplate.Create(Guid.NewGuid(), gym, new("Benim"), null, "ppl", new("PPL"), 1, items, map, WorkoutTests.Rules, WorkoutTests.Now));
        var t = WorkoutTemplate.Create(null, gym, new("Gün 1"), null, "PPL", new("PPL"), 1, items, map, WorkoutTests.Rules, WorkoutTests.Now);
        Assert.True(t.IsBuiltIn);
        Assert.Equal("ppl", t.ProgramKey);
    }

    [Fact]
    public void Settings_sort_plates_and_validate()
    {
        var s = UserSettings.CreateDefault(Guid.NewGuid(), WorkoutTests.Now);
        s.Update(WeightUnit.Lb, DistanceUnit.Mi, 15, [5, 20, 10, 20], 120, null, true, false, "Europe/Istanbul", WorkoutTests.Now);
        Assert.Equal([20, 10, 5], s.AvailablePlatesKg);
        Assert.Throws<DomainException>(() => s.Update(WeightUnit.Kg, DistanceUnit.Km, 20, [], 90, null, true, true, null, WorkoutTests.Now));
        Assert.Throws<DomainException>(() => s.Update(WeightUnit.Kg, DistanceUnit.Km, 20, [20], 90,
            new Dictionary<string, int> { ["not-a-guid"] = 60 }, true, true, null, WorkoutTests.Now));
    }
}
