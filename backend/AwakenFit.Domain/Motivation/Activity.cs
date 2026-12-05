using AwakenFit.Domain.Catalog;

namespace AwakenFit.Domain.Motivation;

/// <summary>One exercise of a workout, reduced to what quests can count.</summary>
public sealed record ExerciseFact(Guid ExerciseId, IReadOnlyList<string> Muscles, int Reps, int Sets, double VolumeKg, int BestSetReps, double BestWeightKg);

/// <summary>
/// A counted workout as seen by the motivation systems: local day and hour, totals and per-exercise numbers.
/// Built from the workout and its frozen reward, so quests agree with XP.
/// </summary>
public sealed record ActivityFact(
    Guid WorkoutId,
    DateTimeOffset StartedAt,
    DateOnly Day,
    int LocalHour,
    Guid SportId,
    SportCategory Category,
    IReadOnlyList<string> SportMuscles,
    double Minutes,
    double DistanceKm,
    bool Warmup,
    bool Cooldown,
    long Xp,
    int Records,
    double? Rpe,
    IReadOnlyList<ExerciseFact> Exercises);

/// <summary>State numbers some metrics read (streaks, level, counters).</summary>
public sealed record MotivationSnapshot(int CurrentStreak, int LongestStreak, int Level, int PenaltiesCleared, int QuestsCompleted, int CombosDone);

/// <summary>Turns facts into the number a quest, achievement, chain step or goal compares with its target.</summary>
public static class MetricEvaluator
{
    public static double Evaluate(QuestMetric metric, MetricFilter? filter, IEnumerable<ActivityFact> facts, MotivationSnapshot? state,
        int dawnHour, int nightHour)
    {
        if (QuestMetrics.IsStateMetric(metric))
        {
            if (state is null) return 0;
            return metric switch
            {
                QuestMetric.CurrentStreak => state.CurrentStreak,
                QuestMetric.LongestStreak => state.LongestStreak,
                QuestMetric.Level => state.Level,
                QuestMetric.PenaltiesCleared => state.PenaltiesCleared,
                QuestMetric.QuestsCompleted => state.QuestsCompleted,
                QuestMetric.CombosDone => state.CombosDone,
                _ => 0,
            };
        }

        var f = filter ?? new MetricFilter();
        var list = facts.Where(x => (f.SportId is null || x.SportId == f.SportId) && (f.Category is null || x.Category == f.Category)).ToList();
        IEnumerable<ExerciseFact> Exercises() => list.SelectMany(x => x.Exercises)
            .Where(e => (f.ExerciseId is null || e.ExerciseId == f.ExerciseId) && (f.Muscle is null || e.Muscles.Contains(f.Muscle)));
        // Muscle / exercise filters also narrow workout-level counts to workouts that trained them.
        if (f.ExerciseId is not null || f.Muscle is not null)
            list = list.Where(x => x.Exercises.Any(e => (f.ExerciseId is null || e.ExerciseId == f.ExerciseId) && (f.Muscle is null || e.Muscles.Contains(f.Muscle)))
                                  || (f.ExerciseId is null && f.Muscle is not null && x.SportMuscles.Contains(f.Muscle))).ToList();

        var value = metric switch
        {
            QuestMetric.Workouts => list.Count,
            QuestMetric.Minutes => list.Sum(x => x.Minutes),
            QuestMetric.Reps => Exercises().Sum(e => e.Reps),
            QuestMetric.Sets => Exercises().Sum(e => e.Sets),
            QuestMetric.VolumeKg => Exercises().Sum(e => e.VolumeKg),
            QuestMetric.DistanceKm => list.Sum(x => x.DistanceKm),
            QuestMetric.DistinctSports => list.Select(x => x.SportId).Distinct().Count(),
            QuestMetric.Routines => list.Sum(x => (x.Warmup ? 1 : 0) + (x.Cooldown ? 1 : 0)),
            QuestMetric.Xp => list.Sum(x => x.Xp),
            QuestMetric.DawnWorkouts => list.Count(x => x.LocalHour < dawnHour),
            QuestMetric.NightWorkouts => list.Count(x => x.LocalHour >= nightHour),
            QuestMetric.Records => list.Sum(x => x.Records),
            QuestMetric.BestSetReps => Exercises().Select(e => (double)e.BestSetReps).DefaultIfEmpty(0).Max(),
            QuestMetric.BestDistanceKm => list.Select(x => x.DistanceKm).DefaultIfEmpty(0).Max(),
            QuestMetric.BestWeightKg => Exercises().Select(e => e.BestWeightKg).DefaultIfEmpty(0).Max(),
            QuestMetric.ActiveDays => list.Select(x => x.Day).Distinct().Count(),
            _ => 0d,
        };
        return Math.Round(value, 2);
    }
}
