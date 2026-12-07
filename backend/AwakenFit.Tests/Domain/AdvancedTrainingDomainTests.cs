using AwakenFit.Domain;
using AwakenFit.Domain.Body;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Progression;
using AwakenFit.Domain.Workouts;

namespace AwakenFit.Tests.Domain;

public sealed class AdvancedTrainingDomainTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 5, 7, 0, 0, TimeSpan.Zero);
    private static readonly GpsSettings Gps = new();
    private const double MetersPerDegree = 111_195;

    /// <summary>A straight route north: one point every <paramref name="seconds"/>, <paramref name="meters"/> apart.</summary>
    private static List<GpsPoint> Route(int count, int seconds, double meters, double? alt = null) =>
        Enumerable.Range(0, count).Select(i => new GpsPoint(39.9 + i * meters / MetersPerDegree, 32.85, Start.AddSeconds(i * seconds).ToUnixTimeMilliseconds(),
            alt)).ToList();

    // ------------------------------------------------------------------------------------------------ B1 GPS

    [Fact]
    public void Haversine_matches_a_degree_of_latitude()
    {
        Assert.Equal(111_195, GpsRoutes.Haversine(0, 0, 1, 0), 0);
        Assert.Equal(0, GpsRoutes.Haversine(41, 29, 41, 29));
    }

    [Fact]
    public void Running_route_gives_distance_moving_time_and_no_flag()
    {
        var stats = GpsRoutes.Analyze(Route(61, 10, 25), 25, Gps); // 9 km/h for 10 minutes
        Assert.Equal(1500, stats.DistanceMeters, 0);
        Assert.Equal(600, stats.MovingSeconds);
        Assert.Equal(9, stats.MaxSpeedKmh, 0);
        Assert.Null(stats.FlagReason);
        Assert.Equal(61, stats.PointCount);
    }

    [Fact]
    public void Standing_still_is_not_moving_time()
    {
        var points = Route(31, 10, 25).Concat(Enumerable.Range(1, 30).Select(i =>
            new GpsPoint(39.9 + 30 * 25 / MetersPerDegree, 32.85, Start.AddSeconds(300 + i * 10).ToUnixTimeMilliseconds()))).ToList();
        Assert.Equal(300, GpsRoutes.Analyze(points, 25, Gps).MovingSeconds);
    }

    [Fact]
    public void Vehicle_speed_for_long_enough_is_flagged()
    {
        Assert.Equal(GpsReasons.ImpossibleSpeed, GpsRoutes.Analyze(Route(20, 5, 100), 25, Gps).FlagReason); // 72 km/h for 95 s
        Assert.Null(GpsRoutes.Analyze(Route(5, 5, 50), 25, Gps).FlagReason); // 36 km/h but only 20 s: a sprint or GPS noise
    }

    [Fact]
    public void Teleport_is_flagged()
    {
        var points = Route(10, 10, 20);
        points.Add(new GpsPoint(points[^1].Lat + 600 / MetersPerDegree, 32.85, points[^1].T + 2000));
        Assert.Equal(GpsReasons.Teleport, GpsRoutes.Analyze(points, 25, Gps).FlagReason);
    }

    [Fact]
    public void Climb_ignores_small_gps_noise()
    {
        double[] alts = [100, 101, 99, 100, 104, 108, 107, 112, 110];
        var points = alts.Select((a, i) => new GpsPoint(39.9 + i * 20 / MetersPerDegree, 32.85, Start.AddSeconds(i * 10).ToUnixTimeMilliseconds(), a)).ToList();
        Assert.Equal(12, GpsRoutes.Analyze(points, 25, Gps).ElevationGainMeters); // 100 → 104 → 108 → 112
    }

    [Fact]
    public void Clean_checks_the_time_window_and_drops_inaccurate_points()
    {
        var route = Route(10, 10, 20);
        route.Add(route[^1] with { T = route[^1].T + 10_000, Acc = 200 });
        var clean = GpsRoutes.Clean(route, Start, 120, Gps);
        Assert.Equal(10, clean.Count);
        Assert.Equal("ROUTE_TIME_MISMATCH", Assert.Throws<DomainException>(() => GpsRoutes.Clean(route, Start.AddHours(2), 120, Gps)).Code);
        Assert.Equal("ROUTE_INVALID", Assert.Throws<DomainException>(() => GpsRoutes.Clean(route.Take(1).ToList(), Start, 120, Gps)).Code);
        Assert.Equal("ROUTE_TOO_LONG", Assert.Throws<DomainException>(() =>
            GpsRoutes.Clean(Route(30, 1, 1), Start, 120, Gps with { MaxPoints = 20 })).Code);
    }

    // ------------------------------------------------------------------------------------------------ I11 weather

    [Fact]
    public void Weather_bonus_picks_the_best_matching_condition()
    {
        var specs = new WeatherSettings().Bonuses;
        Assert.Equal("storm-hunter", WeatherBonuses.Pick(new WeatherSnapshot(95, 20, 8, 50, Start), specs)!.Key); // storm beats rain and wind
        Assert.Equal("rain-warrior", WeatherBonuses.Pick(new WeatherSnapshot(3, 12, 1.2, 10, Start), specs)!.Key);
        Assert.Equal("snow-hunter", WeatherBonuses.Pick(new WeatherSnapshot(73, -2, 0, 5, Start), specs)!.Key);
        Assert.Equal("ice-hunter", WeatherBonuses.Pick(new WeatherSnapshot(0, -5, 0, 5, Start), specs)!.Key);
        Assert.Equal("sun-warrior", WeatherBonuses.Pick(new WeatherSnapshot(0, 33, 0, 5, Start), specs)!.Key);
        Assert.Null(WeatherBonuses.Pick(new WeatherSnapshot(1, 18, 0, 10, Start), specs));
        Assert.Null(WeatherBonuses.Pick(null, specs));
    }

    [Fact]
    public void Weather_and_camera_add_xp_and_stats()
    {
        var b = new GameBalance();
        var exerciseId = Guid.NewGuid();
        var load = new TrainingLoadResult(100, [new PointSource(TrainingLoad.SourceExercise, exerciseId, 100, new Dictionary<string, double> { ["STR"] = 1 })],
            new Dictionary<string, double>());
        var plain = new RewardContext(new Dictionary<string, double>(), 0, false, 0);
        var basic = RewardCalculator.Calculate(load, false, false, plain, b);
        var boosted = RewardCalculator.Calculate(load, false, false, plain with
        {
            WeatherXp = 40, WeatherStats = new Dictionary<string, double> { ["WIL"] = 3 },
            VerifiedExercises = new HashSet<Guid> { exerciseId }, VerifiedBonus = 0.15, VerifiedWil = 0.5,
        }, b);
        var verifiedXp = (int)Math.Round(100 * b.Leveling.XpPerPoint * 0.15);
        Assert.Equal(basic.Xp + 40 + verifiedXp, boosted.Xp);
        Assert.Equal(3.5, boosted.StatProgress["WIL"], 3);
        Assert.Contains(boosted.Contributions, c => c.Kind == RewardCalculator.SourceWeather);
        Assert.Contains(boosted.Contributions, c => c.Kind == RewardCalculator.SourceCamera);
    }

    // ------------------------------------------------------------------------------------------------ B2 camera

    [Fact]
    public void Camera_verifies_when_it_saw_the_claimed_reps()
    {
        var gym = WorkoutTests.Gym();
        var pushUp = Exercise.Create(gym.Id, "push-up", new("Şınav"), ExerciseTracking.BodyweightReps, ["chest"], null,
            new Dictionary<string, double> { ["STR"] = 1 });
        WorkoutInput Input(int? camera) => new(gym.Id, WorkoutTests.Now.AddHours(-1), 900, null, null, null, null, false, false, null, null, null,
            [new ExerciseInput(pushUp.Id, null, GroupType.None, null, [new SetInput(20, null, null, null, null, false), new SetInput(5, null, null, null, null, true)],
                camera)]);
        var map = new Dictionary<Guid, Exercise> { [pushUp.Id] = pushUp };
        var ok = Workout.Create(Guid.NewGuid(), "a", Input(20), gym, map, WorkoutTests.Rules, WorkoutTests.Now);
        Assert.True(ok.CameraVerified); // warm-up set not claimed
        Assert.False(Workout.Create(Guid.NewGuid(), "b", Input(15), gym, map, WorkoutTests.Rules, WorkoutTests.Now).CameraVerified);
        Assert.False(Workout.Create(Guid.NewGuid(), "c", Input(null), gym, map, WorkoutTests.Rules, WorkoutTests.Now).CameraVerified);
        Assert.Equal("CAMERA_INVALID", Assert.Throws<DomainException>(() =>
            Workout.Create(Guid.NewGuid(), "d", Input(-1), gym, map, WorkoutTests.Rules, WorkoutTests.Now)).Code);
    }

    // ------------------------------------------------------------------------------------------------ M8 voice

    private static readonly Guid Gym = Guid.NewGuid();
    private static readonly Guid RunSport = Guid.NewGuid();
    private static readonly Guid WalkSport = Guid.NewGuid();
    private static readonly Guid PushUp = Guid.NewGuid();
    private static readonly Guid Squat = Guid.NewGuid();
    private static readonly Guid Bench = Guid.NewGuid();

    private static readonly List<VoiceTarget> Targets =
    [
        new(PushUp, true, Gym, ["Şınav", "push up", "Push-up"]),
        new(Squat, true, Gym, ["Squat", "bodyweight squat"]),
        new(Bench, true, Gym, ["Bench press", "bench press"]),
        new(RunSport, false, RunSport, ["Koşu", "running", "Running"]),
        new(WalkSport, false, WalkSport, ["Yürüyüş", "walking", "Walking"]),
    ];

    [Fact]
    public void Voice_understands_turkish_number_words()
    {
        var d = VoiceCommandParser.Parse("Sistem, şınav kaydet, yirmi tekrar", "tr", Targets);
        Assert.True(d.Recognized);
        Assert.Equal((PushUp, Gym, 20), (d.ExerciseId!.Value, d.SportId!.Value, d.Reps!.Value));
        Assert.Equal(25, VoiceCommandParser.Parse("yirmi beş şınav", "tr", Targets).Reps);
        Assert.Equal(150, VoiceCommandParser.Parse("yüz elli tekrar squat", "tr", Targets).Reps);
    }

    [Fact]
    public void Voice_reads_sets_weights_and_sessions()
    {
        var bench = VoiceCommandParser.Parse("3 set 12 tekrar bench press 62,5 kilo", "tr", Targets);
        Assert.Equal((Bench, 3, 12, 62.5), (bench.ExerciseId!.Value, bench.Sets!.Value, bench.Reps!.Value, bench.WeightKg!.Value));

        var squat = VoiceCommandParser.Parse("squat 4x10", "tr", Targets);
        Assert.Equal((4, 10), (squat.Sets!.Value, squat.Reps!.Value));

        var run = VoiceCommandParser.Parse("Sistem, beş kilometre koşu otuz dakika", "tr", Targets);
        Assert.Null(run.ExerciseId);
        Assert.Equal((RunSport, 5.0, 30), (run.SportId!.Value, run.DistanceKm!.Value, run.DurationMinutes!.Value));

        var walk = VoiceCommandParser.Parse("iki buçuk kilometre yürüyüşü kaydet, bir saat", "tr", Targets);
        Assert.Equal((WalkSport, 2.5, 60), (walk.SportId!.Value, walk.DistanceKm!.Value, walk.DurationMinutes!.Value));
    }

    [Fact]
    public void Voice_understands_english_and_refuses_nonsense()
    {
        var en = VoiceCommandParser.Parse("System, log push-ups, twenty five reps", "en", Targets);
        Assert.Equal((PushUp, 25), (en.ExerciseId!.Value, en.Reps!.Value));
        var bench = VoiceCommandParser.Parse("bench press three sets of eight with 135 pounds", "en", Targets);
        Assert.Equal((3, 8, 61.2), (bench.Sets!.Value, bench.Reps ?? 8, bench.WeightKg!.Value));

        var none = VoiceCommandParser.Parse("bugün hava çok güzel", "tr", Targets);
        Assert.False(none.Recognized);
        Assert.Null(none.Reps);
    }

    // ------------------------------------------------------------------------------------------------ F2 body

    [Fact]
    public void Measurements_are_validated_rounded_and_need_a_value()
    {
        var m = BodyMeasurement.Create(Guid.NewGuid(), new DateOnly(2026, 12, 1), new MeasurementValues(80.26, null, null, null, 85, null, null, null, null),
            " sabah ", Start);
        Assert.Equal((80.3, 85.0, "sabah"), (m.WeightKg!.Value, m.WaistCm!.Value, m.Note!));
        Assert.Equal("MEASUREMENT_INVALID", Assert.Throws<DomainException>(() =>
            m.Set(new MeasurementValues(5, null, null, null, null, null, null, null, null), null, Start)).Code);
        Assert.Equal("MEASUREMENT_EMPTY", Assert.Throws<DomainException>(() =>
            m.Set(new MeasurementValues(null, null, null, null, null, null, null, null, null), null, Start)).Code);
    }

    [Fact]
    public void Default_settings_are_valid_and_bad_values_are_refused()
    {
        new AdvancedTrainingSettings().Validate();
        Assert.Equal("ADVANCED_INVALID", Assert.Throws<DomainException>(() =>
            new AdvancedTrainingSettings { Camera = new CameraSettings { VerifiedBonus = 5 } }.Validate()).Code);
        Assert.Throws<DomainException>(() => new AdvancedTrainingSettings
        {
            Weather = new WeatherSettings { Bonuses = [new WeatherBonusSpec { Key = "x!", Kind = WeatherKind.Rain }] },
        }.Validate());
    }
}
