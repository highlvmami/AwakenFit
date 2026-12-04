namespace AwakenFit.Domain.Catalog;

/// <summary>A movement in the exercise library (I5) with its stat weights (spec §4.3).</summary>
public class Exercise
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid SportId { get; private set; }
    public string Key { get; private set; } = string.Empty;
    public LocalizedText Name { get; private set; } = new("");
    public LocalizedText Description { get; private set; } = new("");
    public ExerciseTracking Tracking { get; private set; }
    public List<string> PrimaryMuscles { get; private set; } = new();
    public List<string> SecondaryMuscles { get; private set; } = new();
    public string? Equipment { get; private set; }
    /// <summary>Default rest between sets (I1); users can override per exercise.</summary>
    public int DefaultRestSeconds { get; private set; } = 90;
    /// <summary>Form tips, one per line, in both languages.</summary>
    public LocalizedText FormTips { get; private set; } = new("");
    public LocalizedText CommonMistakes { get; private set; } = new("");
    public string? MediaUrl { get; private set; }
    public Dictionary<string, double> StatWeights { get; private set; } = new();
    public bool IsActive { get; private set; } = true;

    private Exercise() { }

    public static Exercise Create(Guid sportId, string key, LocalizedText name, ExerciseTracking tracking,
        IEnumerable<string> primary, IEnumerable<string>? secondary, IReadOnlyDictionary<string, double> weights,
        int defaultRestSeconds = 90, string? equipment = null, LocalizedText? description = null,
        LocalizedText? tips = null, LocalizedText? mistakes = null, string? mediaUrl = null)
    {
        var e = new Exercise { Key = Slug.Normalize(key) };
        e.Update(sportId, name, description ?? new(""), tracking, primary, secondary, equipment, defaultRestSeconds,
            tips ?? new(""), mistakes ?? new(""), mediaUrl, weights, true);
        return e;
    }

    public void Update(Guid sportId, LocalizedText name, LocalizedText description, ExerciseTracking tracking,
        IEnumerable<string> primary, IEnumerable<string>? secondary, string? equipment, int defaultRestSeconds,
        LocalizedText tips, LocalizedText mistakes, string? mediaUrl, IReadOnlyDictionary<string, double> weights, bool isActive)
    {
        if (defaultRestSeconds is < 0 or > 900) throw new DomainException("Default rest must be 0-900 seconds");
        if (mediaUrl is { Length: > 0 } && !(mediaUrl.StartsWith("https://") || mediaUrl.StartsWith("/")))
            throw new DomainException("Media URL must be https or a site path");

        SportId = sportId;
        Name = name;
        Description = description;
        Tracking = tracking;
        PrimaryMuscles = MuscleGroups.Validate(primary);
        if (PrimaryMuscles.Count == 0) throw new DomainException("At least one primary muscle is required");
        SecondaryMuscles = MuscleGroups.Validate(secondary).Except(PrimaryMuscles).ToList();
        Equipment = string.IsNullOrWhiteSpace(equipment) ? null : equipment.Trim();
        DefaultRestSeconds = defaultRestSeconds;
        FormTips = tips;
        CommonMistakes = mistakes;
        MediaUrl = string.IsNullOrWhiteSpace(mediaUrl) ? null : mediaUrl.Trim();
        StatWeights = Stats.StatWeights.Normalize(weights);
        if (StatWeights.Count == 0) throw new DomainException("Exercise needs stat weights");
        IsActive = isActive;
    }
}
