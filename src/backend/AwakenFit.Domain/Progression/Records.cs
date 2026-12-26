using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Workouts;

namespace AwakenFit.Domain.Progression;

public static class RecordTypes
{
    public const string MaxWeight = "max-weight";
    public const string BestE1rm = "best-e1rm";
    public const string MaxReps = "max-reps";
    public const string MaxDuration = "max-duration";
    public const string MaxDistance = "max-distance";
    public const string LongestDistance = "longest-distance";
    public const string FastestPace = "fastest-pace";
    public const string LongestSession = "longest-session";

    /// <summary>For these a lower value is better (seconds per km).</summary>
    public static bool LowerIsBetter(string type) => type == FastestPace;
}

/// <summary>A best value of one workout for one exercise/sport and record type.</summary>
public sealed record RecordValue(string Kind, Guid SourceId, string Type, double Value);

/// <summary>A broken record: the new value and the previous best.</summary>
public sealed record RecordHit(string Kind, Guid SourceId, string Type, double Value, double Previous);

/// <summary>B5 — personal record tracking. The first ever entry sets the baseline and is not a record.</summary>
public static class PersonalRecords
{
    public const double MinPaceDistanceMeters = 1000;

    public static IReadOnlyList<RecordValue> Extract(Workout w, Sport sport, IReadOnlyDictionary<Guid, Exercise> exercises)
    {
        var list = new List<RecordValue>();
        if (sport.LoggingMode == LoggingMode.Session)
        {
            const string k = TrainingLoad.SourceSport;
            if (w.DurationSeconds > 0) list.Add(new(k, sport.Id, RecordTypes.LongestSession, w.DurationSeconds));
            if (w.DistanceMeters is { } d && d > 0)
            {
                list.Add(new(k, sport.Id, RecordTypes.LongestDistance, Math.Round(d, 1)));
                if (d >= MinPaceDistanceMeters && w.DurationSeconds > 0)
                    list.Add(new(k, sport.Id, RecordTypes.FastestPace, Math.Round(w.DurationSeconds / (d / 1000), 1)));
            }
            return list;
        }

        foreach (var g in w.Exercises.GroupBy(e => e.ExerciseId))
        {
            if (!exercises.TryGetValue(g.Key, out var ex)) continue;
            var sets = g.SelectMany(e => e.Sets).Where(s => !s.IsWarmup).ToList();
            if (sets.Count == 0) continue;
            const string k = TrainingLoad.SourceExercise;
            switch (ex.Tracking)
            {
                case ExerciseTracking.WeightReps:
                    var maxW = sets.Max(s => s.WeightKg ?? 0);
                    if (maxW > 0)
                    {
                        list.Add(new(k, ex.Id, RecordTypes.MaxWeight, maxW));
                        list.Add(new(k, ex.Id, RecordTypes.BestE1rm, sets.Max(s => OneRepMax.Estimate(s.WeightKg ?? 0, s.Reps ?? 0))));
                    }
                    break;
                case ExerciseTracking.BodyweightReps:
                    list.Add(new(k, ex.Id, RecordTypes.MaxReps, sets.Max(s => s.Reps ?? 0)));
                    break;
                case ExerciseTracking.Duration:
                    list.Add(new(k, ex.Id, RecordTypes.MaxDuration, sets.Max(s => s.DurationSeconds ?? 0)));
                    break;
                case ExerciseTracking.DistanceDuration:
                    var maxD = sets.Max(s => s.DistanceMeters ?? 0);
                    if (maxD > 0) list.Add(new(k, ex.Id, RecordTypes.MaxDistance, maxD));
                    break;
            }
        }
        return list.Where(r => r.Value > 0).ToList();
    }

    public static string Key(string kind, Guid id, string type) => $"{kind}:{id}:{type}";

    /// <summary>Folds a workout's values into the running bests.</summary>
    public static void Accumulate(Dictionary<string, RecordValue> bests, IEnumerable<RecordValue> values)
    {
        foreach (var v in values)
        {
            var key = Key(v.Kind, v.SourceId, v.Type);
            if (!bests.TryGetValue(key, out var best) || Better(v.Type, v.Value, best.Value)) bests[key] = v;
        }
    }

    public static IReadOnlyList<RecordHit> Detect(IReadOnlyDictionary<string, RecordValue> previousBests, IEnumerable<RecordValue> values)
    {
        var hits = new List<RecordHit>();
        foreach (var v in values)
        {
            if (!previousBests.TryGetValue(Key(v.Kind, v.SourceId, v.Type), out var prev)) continue; // baseline
            if (Better(v.Type, v.Value, prev.Value)) hits.Add(new RecordHit(v.Kind, v.SourceId, v.Type, v.Value, prev.Value));
        }
        return hits;
    }

    public static bool Better(string type, double candidate, double best) =>
        RecordTypes.LowerIsBetter(type) ? candidate < best - 1e-9 : candidate > best + 1e-9;
}
