using AwakenFit.Domain.Catalog;

namespace AwakenFit.Domain.Workouts;

public enum ReviewStatus { Approved, PendingReview, Rejected }

public enum GroupType { None, Superset, Circuit }

/// <summary>Input for one set. Values are always metric (I10: conversion happens only in the UI).</summary>
public sealed record SetInput(int? Reps, double? WeightKg, int? DurationSeconds, double? DistanceMeters, int? Rpe, bool IsWarmup);

/// <param name="CameraReps">B2 — reps the in-browser camera counter saw for this exercise (null when not used).</param>
public sealed record ExerciseInput(Guid ExerciseId, string? GroupKey, GroupType GroupType, string? Notes, IReadOnlyList<SetInput> Sets,
    int? CameraReps = null);

public sealed record WorkoutInput(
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
    IReadOnlyList<ExerciseInput> Exercises);

/// <summary>
/// A logged training session. Exercise-set sports hold exercises with sets; session sports hold
/// duration/intensity/distance. Validation lives here so every entry point applies the same rules.
/// </summary>
public class Workout
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    /// <summary>Client-generated idempotency key (G1): the same key never creates two workouts.</summary>
    public string ClientId { get; private set; } = string.Empty;
    public Guid SportId { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }
    public int DurationSeconds { get; private set; }
    public Intensity? Intensity { get; private set; }
    public double? DistanceMeters { get; private set; }
    /// <summary>Session-level RPE (I7) for session sports.</summary>
    public int? Rpe { get; private set; }
    public string? Notes { get; private set; }
    /// <summary>B8 — warm-up / cool-down were done (bonus is computed in stage 3).</summary>
    public bool WarmupDone { get; private set; }
    public bool CooldownDone { get; private set; }
    public Guid? TemplateId { get; private set; }
    public Guid? PhotoId { get; private set; }
    public string? TimeZoneId { get; private set; }
    /// <summary>Stage 10 — set on a halı saha match added from a friend's tag; it shares that match's photo and is read-only.</summary>
    public Guid? TaggedFromWorkoutId { get; private set; }
    /// <summary>I11 — the weather when and where it happened (outdoor sports); the location itself is not kept.</summary>
    public WeatherSnapshot? Weather { get; private set; }
    /// <summary>I11 — the weather bonus it qualified for when saved (amounts come from the current settings).</summary>
    public string? WeatherBonusKey { get; private set; }
    /// <summary>B1 — distance comes from a recorded GPS route (see <see cref="WorkoutRoute"/>).</summary>
    public bool HasRoute { get; private set; }

    /// <summary>B2 — at least one exercise's reps were counted by the camera.</summary>
    public bool CameraVerified => Exercises.Any(e => e.CameraVerified);
    public ReviewStatus ReviewStatus { get; private set; } = ReviewStatus.Approved;
    public string? ReviewReason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    /// <summary>M6 — soft delete so "Geri al" can restore it.</summary>
    public DateTimeOffset? DeletedAt { get; private set; }
    public List<WorkoutExercise> Exercises { get; private set; } = new();

    public const int MaxNotesLength = 1000;

    private Workout() { }

    public static Workout Create(Guid userId, string clientId, WorkoutInput input, Sport sport,
        IReadOnlyDictionary<Guid, Exercise> exercises, WorkoutRules rules, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(clientId) || clientId.Length > 64)
            throw new DomainException("clientId (idempotency key) is required, max 64 characters");
        var w = new Workout { UserId = userId, ClientId = clientId.Trim(), CreatedAt = now };
        w.Apply(input, sport, exercises, rules, now);
        return w;
    }

    /// <summary>
    /// The tagged friend's copy of a session workout: same time, length, intensity and photo. The original already passed
    /// validation; the copy inherits its review state so a suspicious match does not count twice.
    /// </summary>
    public static Workout CopyForTag(Workout source, Guid userId, string clientId, DateTimeOffset now)
    {
        if (source.Exercises.Count > 0) throw new DomainException("Only session workouts can be shared", "TAG_INVALID");
        if (source.UserId == userId) throw new DomainException("You cannot tag yourself", "TAG_SELF");
        var w = new Workout
        {
            UserId = userId, ClientId = clientId, SportId = source.SportId, StartedAt = source.StartedAt, DurationSeconds = source.DurationSeconds,
            Intensity = source.Intensity, DistanceMeters = source.DistanceMeters, PhotoId = source.PhotoId, TimeZoneId = source.TimeZoneId,
            TaggedFromWorkoutId = source.Id, Weather = source.Weather, WeatherBonusKey = source.WeatherBonusKey, CreatedAt = now, UpdatedAt = now,
        };
        if (source.ReviewStatus != ReviewStatus.Approved) w.FlagForReview("tagged-match-in-review");
        return w;
    }

    public void Update(WorkoutInput input, Sport sport, IReadOnlyDictionary<Guid, Exercise> exercises, WorkoutRules rules, DateTimeOffset now)
    {
        if (DeletedAt is not null) throw new DomainException("Deleted workouts cannot be edited");
        if (TaggedFromWorkoutId is not null) throw new DomainException("A match you were tagged in cannot be edited", "TAG_COPY_READONLY");
        Apply(input, sport, exercises, rules, now);
    }

    private void Apply(WorkoutInput input, Sport sport, IReadOnlyDictionary<Guid, Exercise> exercises, WorkoutRules rules, DateTimeOffset now)
    {
        if (input.SportId != sport.Id) throw new DomainException("Sport mismatch");
        if (!sport.IsActive) throw new DomainException("This sport is not active");
        if (input.StartedAt > now.AddMinutes(5)) throw new DomainException("Workout cannot start in the future");
        if (input.StartedAt < now.AddDays(-rules.MaxBackdateDays))
            throw new DomainException($"Workouts can be logged at most {rules.MaxBackdateDays} days back", "BACKDATE_LIMIT");
        if (input.DurationSeconds < 0 || input.DurationSeconds > rules.MaxWorkoutMinutes * 60)
            throw new DomainException($"Duration must be between 0 and {rules.MaxWorkoutMinutes} minutes");
        if (input.Notes is { Length: > MaxNotesLength }) throw new DomainException($"Notes must be at most {MaxNotesLength} characters");
        if (input.Rpe is < 1 or > 10) throw new DomainException("RPE must be between 1 and 10");
        if (input.DistanceMeters is < 0 || input.DistanceMeters > rules.MaxDistanceKm * 1000)
            throw new DomainException($"Distance must be between 0 and {rules.MaxDistanceKm} km");
        if (sport.RequiresPhoto && input.PhotoId is null) throw new DomainException("A photo is required for this sport", "PHOTO_REQUIRED");

        var built = new List<WorkoutExercise>();
        if (sport.LoggingMode == LoggingMode.Session)
        {
            if (input.DurationSeconds <= 0) throw new DomainException("Duration is required");
            if (input.Intensity is null) throw new DomainException("Intensity is required");
            if (input.Exercises.Count > 0) throw new DomainException("Session sports do not take exercises");
        }
        else
        {
            if (input.Exercises.Count == 0) throw new DomainException("Add at least one exercise");
            if (input.Exercises.Count > rules.MaxExercisesPerWorkout)
                throw new DomainException($"At most {rules.MaxExercisesPerWorkout} exercises");
            ValidateGroups(input.Exercises);
            for (var i = 0; i < input.Exercises.Count; i++)
            {
                var ex = input.Exercises[i];
                if (!exercises.TryGetValue(ex.ExerciseId, out var definition)) throw new DomainException("Unknown exercise");
                built.Add(WorkoutExercise.Create(definition, i, ex, rules));
            }
        }

        SportId = sport.Id;
        StartedAt = input.StartedAt;
        DurationSeconds = input.DurationSeconds;
        Intensity = input.Intensity;
        DistanceMeters = sport.TracksDistance ? input.DistanceMeters : null;
        Rpe = input.Rpe;
        Notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim();
        WarmupDone = input.WarmupDone;
        CooldownDone = input.CooldownDone;
        TemplateId = input.TemplateId;
        PhotoId = input.PhotoId;
        TimeZoneId = input.TimeZoneId is { Length: > 0 and <= 64 } tz ? tz : null;
        UpdatedAt = now;
        Exercises.Clear();
        Exercises.AddRange(built);
    }

    /// <summary>I6 — exercises sharing a group key form a superset/circuit; a group needs 2+ members and one type.</summary>
    private static void ValidateGroups(IReadOnlyList<ExerciseInput> exercises)
    {
        foreach (var g in exercises.Where(e => !string.IsNullOrWhiteSpace(e.GroupKey)).GroupBy(e => e.GroupKey!))
        {
            if (g.Count() < 2) throw new DomainException("A superset/circuit needs at least two exercises");
            if (g.Select(e => e.GroupType).Distinct().Count() != 1 || g.First().GroupType == GroupType.None)
                throw new DomainException("Exercises in a group must share the same group type");
        }
    }

    public void SoftDelete(DateTimeOffset now) => DeletedAt ??= now;

    public void Restore(DateTimeOffset now, WorkoutRules rules)
    {
        if (DeletedAt is null) return;
        if (now - DeletedAt > TimeSpan.FromHours(rules.RestoreWindowHours))
            throw new DomainException("The undo window has passed", "RESTORE_WINDOW_PASSED");
        DeletedAt = null;
        UpdatedAt = now;
    }

    public void SetWeather(WeatherSnapshot? weather, string? bonusKey)
    {
        Weather = weather;
        WeatherBonusKey = weather is null ? null : bonusKey;
    }

    /// <summary>B1 — the GPS route replaces the typed distance.</summary>
    public void SetRoute(double? distanceMeters)
    {
        HasRoute = distanceMeters is not null;
        if (distanceMeters is { } d) DistanceMeters = Math.Round(d, 1);
    }

    public void FlagForReview(string reason)
    {
        ReviewStatus = ReviewStatus.PendingReview;
        ReviewReason = reason.Length > 200 ? reason[..200] : reason;
    }

    public void Approve(DateTimeOffset now)
    {
        ReviewStatus = ReviewStatus.Approved;
        UpdatedAt = now;
    }

    public void Reject(string reason, DateTimeOffset now)
    {
        ReviewStatus = ReviewStatus.Rejected;
        ReviewReason = string.IsNullOrWhiteSpace(reason) ? ReviewReason : (reason.Length > 200 ? reason[..200] : reason);
        UpdatedAt = now;
    }

    /// <summary>Total moved weight (kg × reps) of working sets — used by reports and later XP.</summary>
    public double VolumeKg => Exercises.SelectMany(e => e.Sets).Where(s => !s.IsWarmup)
        .Sum(s => (s.WeightKg ?? 0) * (s.Reps ?? 0));
}

public class WorkoutExercise
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid ExerciseId { get; private set; }
    public int Order { get; private set; }
    public string? GroupKey { get; private set; }
    public GroupType GroupType { get; private set; }
    /// <summary>I9 — shown again next time this exercise is opened.</summary>
    public string? Notes { get; private set; }
    public List<WorkoutSet> Sets { get; private set; } = new();
    /// <summary>B2 — reps counted by the camera (on the device; no video leaves it).</summary>
    public int? CameraReps { get; private set; }

    /// <summary>B2 — "Doğrulanmış": the camera saw at least as many reps as the working sets claim.</summary>
    public bool CameraVerified => CameraReps is { } c && Sets.Where(s => !s.IsWarmup).Sum(s => s.Reps ?? 0) is var claimed && claimed > 0 && c >= claimed;

    private WorkoutExercise() { }

    internal static WorkoutExercise Create(Exercise definition, int order, ExerciseInput input, WorkoutRules rules)
    {
        if (input.Sets.Count == 0) throw new DomainException("Each exercise needs at least one set");
        if (input.Sets.Count > rules.MaxSetsPerExercise) throw new DomainException($"At most {rules.MaxSetsPerExercise} sets per exercise");
        if (input.Notes is { Length: > 500 }) throw new DomainException("Exercise notes must be at most 500 characters");
        if (input.CameraReps is < 0 or > 10_000) throw new DomainException("Camera reps must be 0-10000", "CAMERA_INVALID");

        var hasGroup = !string.IsNullOrWhiteSpace(input.GroupKey);
        return new WorkoutExercise
        {
            ExerciseId = definition.Id,
            Order = order,
            GroupKey = hasGroup ? input.GroupKey!.Trim()[..Math.Min(input.GroupKey!.Trim().Length, 32)] : null,
            GroupType = hasGroup ? input.GroupType : GroupType.None,
            Notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim(),
            Sets = input.Sets.Select((s, i) => WorkoutSet.Create(definition.Tracking, i, s, rules)).ToList(),
            CameraReps = input.CameraReps,
        };
    }
}

public class WorkoutSet
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public int Order { get; private set; }
    public int? Reps { get; private set; }
    public double? WeightKg { get; private set; }
    public int? DurationSeconds { get; private set; }
    public double? DistanceMeters { get; private set; }
    /// <summary>I7 — optional 1-10 effort.</summary>
    public int? Rpe { get; private set; }
    public bool IsWarmup { get; private set; }

    private WorkoutSet() { }

    internal static WorkoutSet Create(ExerciseTracking tracking, int order, SetInput s, WorkoutRules rules)
    {
        if (s.Rpe is < 1 or > 10) throw new DomainException("RPE must be between 1 and 10");
        if (s.Reps is < 0 || s.Reps > rules.MaxRepsPerSet) throw new DomainException($"Reps must be 0-{rules.MaxRepsPerSet}");
        if (s.WeightKg is < 0 || s.WeightKg > rules.MaxWeightKg) throw new DomainException($"Weight must be 0-{rules.MaxWeightKg} kg");
        if (s.DurationSeconds is < 0 || s.DurationSeconds > rules.MaxWorkoutMinutes * 60) throw new DomainException("Invalid set duration");
        if (s.DistanceMeters is < 0 || s.DistanceMeters > rules.MaxDistanceKm * 1000) throw new DomainException("Invalid set distance");

        var set = new WorkoutSet { Order = order, Rpe = s.Rpe, IsWarmup = s.IsWarmup };
        switch (tracking)
        {
            case ExerciseTracking.WeightReps:
                if (s.Reps is not > 0) throw new DomainException("Reps are required");
                set.Reps = s.Reps;
                set.WeightKg = Math.Round(s.WeightKg ?? 0, 2);
                break;
            case ExerciseTracking.BodyweightReps:
                if (s.Reps is not > 0) throw new DomainException("Reps are required");
                set.Reps = s.Reps;
                set.WeightKg = s.WeightKg is > 0 ? Math.Round(s.WeightKg.Value, 2) : null; // optional added load
                break;
            case ExerciseTracking.Duration:
                if (s.DurationSeconds is not > 0) throw new DomainException("Duration is required");
                set.DurationSeconds = s.DurationSeconds;
                break;
            case ExerciseTracking.DistanceDuration:
                if (s.DistanceMeters is not > 0 && s.DurationSeconds is not > 0) throw new DomainException("Distance or duration is required");
                set.DistanceMeters = s.DistanceMeters;
                set.DurationSeconds = s.DurationSeconds;
                break;
        }
        return set;
    }
}
