namespace AwakenFit.Domain.Catalog;

/// <summary>How a sport is logged.</summary>
public enum LoggingMode
{
    /// <summary>Exercise by exercise with sets (fitness, calisthenics).</summary>
    ExerciseSets,
    /// <summary>One session with duration, intensity and optional distance (running, football, yoga...).</summary>
    Session,
}

/// <summary>Drives warm-up/cool-down suggestions (B8) and grouping in the UI.</summary>
public enum SportCategory { Strength, Cardio, Mobility, Team, Racket, Combat }

/// <summary>Which fields a set of this exercise uses.</summary>
public enum ExerciseTracking
{
    WeightReps,
    BodyweightReps,
    Duration,
    DistanceDuration,
}

public enum Intensity { Easy, Moderate, Hard }

/// <summary>Muscle groups used by the exercise library (I5), and later the muscle map (I8) and fatigue (B6).</summary>
public static class MuscleGroups
{
    public static readonly IReadOnlyList<string> All = new[]
    {
        "chest", "upper-back", "lats", "lower-back", "shoulders", "biceps", "triceps", "forearms",
        "abs", "obliques", "glutes", "quads", "hamstrings", "adductors", "calves", "neck", "full-body",
    };

    public static List<string> Validate(IEnumerable<string>? muscles)
    {
        var list = (muscles ?? Array.Empty<string>()).Select(m => m.Trim().ToLowerInvariant()).Where(m => m.Length > 0).Distinct().ToList();
        var unknown = list.FirstOrDefault(m => !All.Contains(m));
        if (unknown is not null) throw new DomainException($"Unknown muscle group '{unknown}'");
        return list;
    }
}
