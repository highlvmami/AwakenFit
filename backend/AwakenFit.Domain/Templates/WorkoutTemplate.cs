using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Workouts;

namespace AwakenFit.Domain.Templates;

public sealed record TemplateItemInput(
    Guid ExerciseId, string? GroupKey, GroupType GroupType, int TargetSets, int? TargetReps,
    double? TargetWeightKg, int? TargetDurationSeconds, double? TargetDistanceMeters, int? RestSeconds);

/// <summary>
/// B4 — a reusable workout plan. Built-in templates (OwnerId null) are managed by admins and can be
/// grouped into programs (ProgramKey + DayOrder, e.g. PPL day 1/2/3). Users save their own templates.
/// </summary>
public class WorkoutTemplate
{
    public const int MaxPerUser = 50;

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid? OwnerId { get; private set; }
    public Guid SportId { get; private set; }
    public LocalizedText Name { get; private set; } = new("");
    public LocalizedText Description { get; private set; } = new("");
    public string? ProgramKey { get; private set; }
    public LocalizedText? ProgramName { get; private set; }
    public int DayOrder { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public List<TemplateItem> Items { get; private set; } = new();

    public bool IsBuiltIn => OwnerId is null;

    private WorkoutTemplate() { }

    public static WorkoutTemplate Create(Guid? ownerId, Sport sport, LocalizedText name, LocalizedText? description,
        string? programKey, LocalizedText? programName, int dayOrder, IReadOnlyList<TemplateItemInput> items,
        IReadOnlyDictionary<Guid, Exercise> exercises, WorkoutRules rules, DateTimeOffset now)
    {
        var t = new WorkoutTemplate { OwnerId = ownerId, CreatedAt = now };
        t.Update(sport, name, description, programKey, programName, dayOrder, items, exercises, rules, true, now);
        return t;
    }

    public void Update(Sport sport, LocalizedText name, LocalizedText? description, string? programKey,
        LocalizedText? programName, int dayOrder, IReadOnlyList<TemplateItemInput> items,
        IReadOnlyDictionary<Guid, Exercise> exercises, WorkoutRules rules, bool isActive, DateTimeOffset now)
    {
        if (sport.LoggingMode == LoggingMode.ExerciseSets && items.Count == 0)
            throw new DomainException("A template needs at least one exercise");
        if (sport.LoggingMode == LoggingMode.Session && items.Count > 0)
            throw new DomainException("Session sports do not take exercises");
        if (items.Count > rules.MaxExercisesPerWorkout) throw new DomainException($"At most {rules.MaxExercisesPerWorkout} exercises");
        if (dayOrder is < 0 or > 30) throw new DomainException("Day order must be 0-30");
        if (OwnerId is not null && programKey is not null) throw new DomainException("Only built-in templates belong to programs");

        foreach (var g in items.Where(i => !string.IsNullOrWhiteSpace(i.GroupKey)).GroupBy(i => i.GroupKey!))
        {
            if (g.Count() < 2) throw new DomainException("A superset/circuit needs at least two exercises");
            if (g.Select(i => i.GroupType).Distinct().Count() != 1 || g.First().GroupType == GroupType.None)
                throw new DomainException("Exercises in a group must share the same group type");
        }

        var built = new List<TemplateItem>();
        for (var i = 0; i < items.Count; i++)
        {
            var it = items[i];
            if (!exercises.ContainsKey(it.ExerciseId)) throw new DomainException("Unknown exercise");
            if (it.TargetSets is < 1 || it.TargetSets > rules.MaxSetsPerExercise) throw new DomainException($"Target sets must be 1-{rules.MaxSetsPerExercise}");
            if (it.TargetReps is < 1 || it.TargetReps > rules.MaxRepsPerSet) throw new DomainException("Invalid target reps");
            if (it.TargetWeightKg is < 0 || it.TargetWeightKg > rules.MaxWeightKg) throw new DomainException("Invalid target weight");
            if (it.TargetDurationSeconds is < 0 || it.TargetDurationSeconds > rules.MaxWorkoutMinutes * 60) throw new DomainException("Invalid target duration");
            if (it.TargetDistanceMeters is < 0 || it.TargetDistanceMeters > rules.MaxDistanceKm * 1000) throw new DomainException("Invalid target distance");
            if (it.RestSeconds is < 0 or > 900) throw new DomainException("Rest must be 0-900 seconds");
            var hasGroup = !string.IsNullOrWhiteSpace(it.GroupKey);
            built.Add(new TemplateItem
            {
                ExerciseId = it.ExerciseId, Order = i,
                GroupKey = hasGroup ? it.GroupKey!.Trim() : null, GroupType = hasGroup ? it.GroupType : GroupType.None,
                TargetSets = it.TargetSets, TargetReps = it.TargetReps, TargetWeightKg = it.TargetWeightKg,
                TargetDurationSeconds = it.TargetDurationSeconds, TargetDistanceMeters = it.TargetDistanceMeters,
                RestSeconds = it.RestSeconds,
            });
        }

        SportId = sport.Id;
        Name = name;
        Description = description ?? new("");
        ProgramKey = programKey is null ? null : Slug.Normalize(programKey);
        ProgramName = ProgramKey is null ? null : programName ?? throw new DomainException("Program name is required");
        DayOrder = dayOrder;
        IsActive = isActive;
        UpdatedAt = now;
        Items.Clear();
        Items.AddRange(built);
    }
}

public class TemplateItem
{
    public Guid Id { get; internal set; } = Guid.NewGuid();
    public Guid ExerciseId { get; internal set; }
    public int Order { get; internal set; }
    public string? GroupKey { get; internal set; }
    public GroupType GroupType { get; internal set; }
    public int TargetSets { get; internal set; }
    public int? TargetReps { get; internal set; }
    public double? TargetWeightKg { get; internal set; }
    public int? TargetDurationSeconds { get; internal set; }
    public double? TargetDistanceMeters { get; internal set; }
    public int? RestSeconds { get; internal set; }
}
