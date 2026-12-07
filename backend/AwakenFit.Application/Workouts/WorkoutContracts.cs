using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Workouts;

namespace AwakenFit.Application.Workouts;

public sealed record SetDto(int? Reps, double? WeightKg, int? DurationSeconds, double? DistanceMeters, int? Rpe, bool IsWarmup);

/// <param name="CameraReps">B2 — reps the camera counted (sent by the app).</param>
/// <param name="CameraVerified">B2 — read only: the camera saw at least the claimed working reps.</param>
public sealed record WorkoutExerciseDto(Guid ExerciseId, string? GroupKey, GroupType GroupType, string? Notes, List<SetDto> Sets,
    int? CameraReps = null, bool CameraVerified = false);

public sealed record SaveWorkoutRequest(
    string ClientId,
    Guid SportId,
    DateTimeOffset StartedAt,
    int DurationSeconds,
    Intensity? Intensity,
    double? DistanceMeters,
    int? Rpe,
    string? Notes,
    bool WarmupDone,
    bool CooldownDone,
    Guid? TemplateId,
    Guid? PhotoId,
    string? TimeZoneId,
    List<WorkoutExerciseDto>? Exercises,
    // B1 — the recorded route (null keeps the stored one on edit, an empty list removes it).
    List<GpsPoint>? Route = null,
    // I11 — where to look up the weather when there is no route; used for the lookup only, never stored.
    WeatherLocationDto? WeatherAt = null);

public sealed record WeatherLocationDto(double Lat, double Lng);

public sealed record RouteDto(Guid WorkoutId, IReadOnlyList<GpsPoint> Points, double DistanceMeters, int MovingSeconds, double MaxSpeedKmh,
    double ElevationGainMeters, double? AvgPaceSecondsPerKm, double? AvgSpeedKmh);

public sealed record WorkoutDto(
    Guid Id, string ClientId, Guid SportId, DateTimeOffset StartedAt, int DurationSeconds, Intensity? Intensity,
    double? DistanceMeters, int? Rpe, string? Notes, bool WarmupDone, bool CooldownDone, Guid? TemplateId, Guid? PhotoId,
    ReviewStatus ReviewStatus, string? ReviewReason, DateTimeOffset CreatedAt, DateTimeOffset? DeletedAt, double VolumeKg,
    IReadOnlyList<WorkoutExerciseDto> Exercises,
    AwakenFit.Application.Progression.RewardSummaryDto? Reward = null,
    Guid? TaggedFromWorkoutId = null,
    WeatherSnapshot? Weather = null,
    string? WeatherBonusKey = null,
    bool HasRoute = false,
    bool CameraVerified = false)
{
    public static WorkoutDto From(Workout w) => new(w.Id, w.ClientId, w.SportId, w.StartedAt, w.DurationSeconds, w.Intensity,
        w.DistanceMeters, w.Rpe, w.Notes, w.WarmupDone, w.CooldownDone, w.TemplateId, w.PhotoId, w.ReviewStatus, w.ReviewReason,
        w.CreatedAt, w.DeletedAt, Math.Round(w.VolumeKg, 1),
        w.Exercises.OrderBy(e => e.Order).Select(e => new WorkoutExerciseDto(e.ExerciseId, e.GroupKey, e.GroupType, e.Notes,
            e.Sets.OrderBy(s => s.Order).Select(s => new SetDto(s.Reps, s.WeightKg, s.DurationSeconds, s.DistanceMeters, s.Rpe, s.IsWarmup)).ToList(),
            e.CameraReps, e.CameraVerified))
            .ToList(), TaggedFromWorkoutId: w.TaggedFromWorkoutId, Weather: w.Weather, WeatherBonusKey: w.WeatherBonusKey, HasRoute: w.HasRoute,
        CameraVerified: w.CameraVerified);
}

public sealed record SaveWorkoutResult(WorkoutDto Workout, bool Created);

public sealed record WorkoutQuery(Guid? SportId = null, DateTimeOffset? From = null, DateTimeOffset? To = null, int Page = 1, int PageSize = 20);

public sealed record ExerciseSessionPoint(Guid WorkoutId, DateTimeOffset Date, double BestE1rm, double BestWeightKg, int TotalReps, double VolumeKg);

/// <summary>I2 (last sets), I4 (e1RM series) and I9 (last note) for one exercise.</summary>
public sealed record ExerciseHistoryDto(Guid ExerciseId, string? LastNote, IReadOnlyList<SetDto> LastSets,
    DateTimeOffset? LastDate, double BestE1rm, IReadOnlyList<ExerciseSessionPoint> Sessions);

/// <summary>M5 — data for the quick-add button: recently used sports and the last workout.</summary>
public sealed record QuickStartDto(IReadOnlyList<Guid> RecentSportIds, WorkoutDto? LastWorkout);

public sealed record ReviewQuery(ReviewStatus Status = ReviewStatus.PendingReview, int Page = 1, int PageSize = 25);

public sealed record ReviewItemDto(Guid WorkoutId, Guid UserId, string UserName, Guid SportId, DateTimeOffset StartedAt,
    int DurationSeconds, Intensity? Intensity, string? Notes, ReviewStatus Status, string? Reason, Guid? PhotoId,
    Guid? SimilarToPhotoId, DateTimeOffset CreatedAt);

public sealed record ReviewDecisionRequest(string? Reason);
