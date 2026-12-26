namespace AwakenFit.Domain.Workouts;

/// <summary>
/// Limits for workout logging and anti-cheat basics (spec §5, B7 groundwork). Stored in the database
/// (SystemSettings key "workout-rules") and editable in the admin panel; these are the defaults.
/// </summary>
public sealed record WorkoutRules
{
    public const string SettingKey = "workout-rules";

    public int MaxWorkoutMinutes { get; init; } = 600;
    public int MaxExercisesPerWorkout { get; init; } = 40;
    public int MaxSetsPerExercise { get; init; } = 50;
    public int MaxRepsPerSet { get; init; } = 1000;
    public double MaxWeightKg { get; init; } = 600;
    public double MaxDistanceKm { get; init; } = 300;
    /// <summary>How far back a workout may be logged (forgot to log yesterday's session).</summary>
    public int MaxBackdateDays { get; init; } = 7;
    /// <summary>Photo-proof sports (halı saha) per user per day.</summary>
    public int MaxPhotoWorkoutsPerDay { get; init; } = 2;
    /// <summary>A photo-proof session longer than this goes to the admin review queue.</summary>
    public int ReviewPhotoWorkoutLongerThanMinutes { get; init; } = 240;
    public int MaxPhotoMegabytes { get; init; } = 12;
    public int PhotoMaxDimension { get; init; } = 1920;
    public int PhotoJpegQuality { get; init; } = 80;
    /// <summary>Perceptual hash distance (0-64) under which two photos count as "the same picture" and go to review.</summary>
    public int SimilarPhotoMaxDistance { get; init; } = 6;
    /// <summary>Soft-deleted workouts can be restored for this long (M6 undo; the UI offers 10 seconds).</summary>
    public int RestoreWindowHours { get; init; } = 24;

    public void Validate()
    {
        static void Range(string name, double v, double min, double max)
        {
            if (v < min || v > max) throw new DomainException($"{name} must be between {min} and {max}");
        }
        Range(nameof(MaxWorkoutMinutes), MaxWorkoutMinutes, 10, 1440);
        Range(nameof(MaxExercisesPerWorkout), MaxExercisesPerWorkout, 1, 200);
        Range(nameof(MaxSetsPerExercise), MaxSetsPerExercise, 1, 200);
        Range(nameof(MaxRepsPerSet), MaxRepsPerSet, 1, 10000);
        Range(nameof(MaxWeightKg), MaxWeightKg, 1, 2000);
        Range(nameof(MaxDistanceKm), MaxDistanceKm, 1, 1000);
        Range(nameof(MaxBackdateDays), MaxBackdateDays, 0, 60);
        Range(nameof(MaxPhotoWorkoutsPerDay), MaxPhotoWorkoutsPerDay, 1, 20);
        Range(nameof(ReviewPhotoWorkoutLongerThanMinutes), ReviewPhotoWorkoutLongerThanMinutes, 10, 1440);
        Range(nameof(MaxPhotoMegabytes), MaxPhotoMegabytes, 1, 50);
        Range(nameof(PhotoMaxDimension), PhotoMaxDimension, 320, 4096);
        Range(nameof(PhotoJpegQuality), PhotoJpegQuality, 30, 100);
        Range(nameof(SimilarPhotoMaxDistance), SimilarPhotoMaxDistance, 0, 32);
        Range(nameof(RestoreWindowHours), RestoreWindowHours, 1, 720);
    }
}
