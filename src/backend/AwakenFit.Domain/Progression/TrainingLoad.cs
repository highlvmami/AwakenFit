using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Workouts;

namespace AwakenFit.Domain.Progression;

/// <summary>Where a share of training points came from (an exercise, or the sport for session sports).</summary>
public sealed record PointSource(string Kind, Guid SourceId, double Points, IReadOnlyDictionary<string, double> Weights);

public sealed record TrainingLoadResult(double Points, IReadOnlyList<PointSource> Sources, IReadOnlyDictionary<string, double> MuscleLoads)
{
    public static readonly TrainingLoadResult Empty = new(0, [], new Dictionary<string, double>());
}

/// <summary>
/// Turns a workout into training points (spec §4.3 "hacim / süre / yoğunluk") and per-muscle fatigue load (B6).
/// Pure: everything it needs is passed in, so the numbers are unit-tested.
/// </summary>
public static class TrainingLoad
{
    public const string SourceExercise = "exercise";
    public const string SourceSport = "sport";

    private static readonly string[] FullBody = ["chest", "upper-back", "lats", "shoulders", "abs", "glutes", "quads", "hamstrings"];
    private const double FullBodyShare = 0.4;

    public static double RpeFactor(int? rpe, TrainingPointsBalance b) => rpe is null ? 1 : b.RpeBase + rpe.Value * b.RpePerPoint;

    public static double IntensityFactor(Intensity? intensity, TrainingPointsBalance b) => intensity switch
    {
        Intensity.Easy => b.EasyFactor,
        Intensity.Hard => b.HardFactor,
        _ => b.ModerateFactor,
    };

    public static double SetPoints(ExerciseTracking tracking, WorkoutSet s, TrainingPointsBalance b)
    {
        var reps = s.Reps ?? 0;
        var raw = tracking switch
        {
            ExerciseTracking.WeightReps => b.SetBase + reps * b.PerRep + (s.WeightKg ?? 0) * reps * b.PerVolumeKg,
            ExerciseTracking.BodyweightReps => b.SetBase + reps * b.PerBodyweightRep + (s.WeightKg ?? 0) * reps * b.PerVolumeKg,
            ExerciseTracking.Duration => b.SetBase + (s.DurationSeconds ?? 0) * b.PerSetSecond,
            ExerciseTracking.DistanceDuration => b.SetBase + (s.DurationSeconds ?? 0) / 60.0 * b.PerSetMinute + (s.DistanceMeters ?? 0) / 1000 * b.PerKm,
            _ => 0,
        };
        return raw * RpeFactor(s.Rpe, b) * (s.IsWarmup ? b.WarmupSetFactor : 1);
    }

    public static TrainingLoadResult Compute(Workout w, Sport sport, IReadOnlyDictionary<Guid, Exercise> exercises, GameBalance balance)
    {
        var b = balance.Points;
        var f = balance.Fatigue;
        var muscles = new Dictionary<string, double>();
        var sources = new List<PointSource>();

        if (sport.LoggingMode == LoggingMode.Session)
        {
            var points = (w.DurationSeconds / 60.0 * b.SessionPerMinute * IntensityFactor(w.Intensity, b)
                          + (w.DistanceMeters ?? 0) / 1000 * b.PerKm) * RpeFactor(w.Rpe, b);
            points = Math.Round(points, 3);
            if (points > 0)
            {
                sources.Add(new PointSource(SourceSport, sport.Id, points, sport.StatWeights));
                foreach (var m in sport.Muscles) AddMuscle(muscles, m, points * f.SessionPerPoint);
            }
            return new TrainingLoadResult(points, sources, Clamp(muscles));
        }

        double total = 0;
        foreach (var entry in w.Exercises)
        {
            if (!exercises.TryGetValue(entry.ExerciseId, out var ex)) continue;
            var points = entry.Sets.Sum(s => SetPoints(ex.Tracking, s, b));
            if (points <= 0) continue;
            points = Math.Round(points, 3);
            total += points;
            var weights = ex.StatWeights.Count > 0 ? ex.StatWeights : sport.StatWeights;
            var existing = sources.FindIndex(s => s.SourceId == ex.Id);
            if (existing >= 0) sources[existing] = sources[existing] with { Points = sources[existing].Points + points };
            else sources.Add(new PointSource(SourceExercise, ex.Id, points, weights));
            foreach (var m in ex.PrimaryMuscles) AddMuscle(muscles, m, points * f.PerPoint);
            foreach (var m in ex.SecondaryMuscles) AddMuscle(muscles, m, points * f.PerPoint * f.SecondaryShare);
        }
        return new TrainingLoadResult(Math.Round(total, 3), sources, Clamp(muscles));
    }

    private static void AddMuscle(Dictionary<string, double> loads, string muscle, double amount)
    {
        if (muscle == "full-body")
        {
            foreach (var m in FullBody) AddMuscle(loads, m, amount * FullBodyShare);
            return;
        }
        loads[muscle] = (loads.TryGetValue(muscle, out var v) ? v : 0) + amount;
    }

    private static Dictionary<string, double> Clamp(Dictionary<string, double> loads) =>
        loads.ToDictionary(kv => kv.Key, kv => Math.Round(Math.Min(100, kv.Value), 2));
}

/// <summary>B6 — fatigue per muscle group, decaying with a half-life. Stateless: computed from recent loads.</summary>
public static class FatigueModel
{
    public sealed record LoadEvent(DateTimeOffset At, IReadOnlyDictionary<string, double> Loads);

    /// <summary>J4 — a fatigue relief potion: loads from before <see cref="At"/> shrink by <see cref="Share"/>.</summary>
    public sealed record Relief(DateTimeOffset At, double Share);

    public static Dictionary<string, double> At(DateTimeOffset at, IEnumerable<LoadEvent> history, FatigueBalance b,
        IReadOnlyList<Relief>? reliefs = null)
    {
        var result = new Dictionary<string, double>();
        foreach (var e in history)
        {
            var hours = (at - e.At).TotalHours;
            if (hours <= 0 || hours > b.LookbackDays * 24) continue;
            var decay = Math.Pow(0.5, hours / b.HalfLifeHours);
            if (reliefs is not null)
                foreach (var r in reliefs)
                    if (r.At > e.At && r.At <= at) decay *= 1 - Math.Clamp(r.Share, 0, 1);
            foreach (var (m, load) in e.Loads)
                result[m] = (result.TryGetValue(m, out var v) ? v : 0) + load * decay;
        }
        return result.ToDictionary(kv => kv.Key, kv => Math.Round(Math.Min(100, kv.Value), 1));
    }

    /// <summary>Spec: multiplier = 1 − fatigue / 200, weighted by how much each muscle this workout loads.</summary>
    public static double Multiplier(IReadOnlyDictionary<string, double> workoutLoads, IReadOnlyDictionary<string, double> fatigue, FatigueBalance b)
    {
        var totalLoad = workoutLoads.Values.Sum();
        if (totalLoad <= 0) return 1;
        var weighted = workoutLoads.Sum(kv => kv.Value * (1 - (fatigue.TryGetValue(kv.Key, out var f) ? f : 0) / b.XpDivisor));
        return Math.Round(Math.Clamp(weighted / totalLoad, 0.5, 1), 4);
    }
}
