using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Workouts;

namespace AwakenFit.Domain.Progression;

public static class AntiCheatReasons
{
    public const string ImpossibleSpeed = "impossible-speed";
    public const string DailyLimit = "daily-limit";
    public const string SuddenJump = "sudden-jump";
}

/// <summary>
/// B7 — rules that send a workout to the review queue. Returns the first reason or null.
/// <paramref name="sameDay"/> holds the user's other workouts of the same local day; <paramref name="history"/> earlier workouts.
/// </summary>
public static class AntiCheat
{
    public static string? Check(Workout w, Sport sport, IReadOnlyDictionary<Guid, Exercise> exercises,
        IReadOnlyList<Workout> sameDay, IReadOnlyList<Workout> history, AntiCheatBalance b)
    {
        if (sport.TracksDistance && w.DistanceMeters is > 0 && w.DurationSeconds > 0)
        {
            var kmh = w.DistanceMeters.Value / 1000 / (w.DurationSeconds / 3600.0);
            if (kmh > (sport.MaxSpeedKmh ?? b.DefaultMaxSpeedKmh)) return AntiCheatReasons.ImpossibleSpeed;
        }

        foreach (var g in w.Exercises.GroupBy(e => e.ExerciseId))
        {
            var sets = g.SelectMany(e => e.Sets).ToList();
            var otherSets = sameDay.SelectMany(o => o.Exercises).Where(e => e.ExerciseId == g.Key).SelectMany(e => e.Sets).ToList();
            if (sets.Count + otherSets.Count > b.MaxDailySetsPerExercise) return AntiCheatReasons.DailyLimit;
            if (sets.Sum(s => s.Reps ?? 0) + otherSets.Sum(s => s.Reps ?? 0) > b.MaxDailyRepsPerExercise) return AntiCheatReasons.DailyLimit;
        }

        // Sudden jump: today's best e1RM / max reps far above anything before, with enough history to judge.
        var current = PersonalRecords.Extract(w, sport, exercises)
            .Where(v => v.Type is RecordTypes.BestE1rm or RecordTypes.MaxReps).ToList();
        foreach (var v in current)
        {
            var previous = history.Where(h => h.SportId == sport.Id)
                .Select(h => PersonalRecords.Extract(h, sport, exercises)
                    .FirstOrDefault(x => x.SourceId == v.SourceId && x.Type == v.Type))
                .Where(x => x is not null).Select(x => x!.Value).ToList();
            if (previous.Count >= b.MinHistoryForJump && v.Value > previous.Max() * b.JumpRatio) return AntiCheatReasons.SuddenJump;
        }
        return null;
    }
}
