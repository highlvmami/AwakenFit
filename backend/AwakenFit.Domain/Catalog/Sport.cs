using AwakenFit.Domain.Stats;

namespace AwakenFit.Domain.Catalog;

/// <summary>A sport branch (spec §5). Admins can add new ones without code.</summary>
public class Sport
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Key { get; private set; } = string.Empty;
    public LocalizedText Name { get; private set; } = new("");
    public string Icon { get; private set; } = "🏋️";
    public SportCategory Category { get; private set; }
    public LoggingMode LoggingMode { get; private set; }
    public bool TracksDistance { get; private set; }
    public bool IsOutdoor { get; private set; }
    /// <summary>Halı saha: a photo is mandatory to save the workout.</summary>
    public bool RequiresPhoto { get; private set; }
    /// <summary>Weights for Session sports (ExerciseSets sports use each exercise's weights).</summary>
    public Dictionary<string, double> StatWeights { get; private set; } = new();
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; } = true;
    /// <summary>Muscle groups a session of this sport loads (B6 fatigue, I8 muscle map).</summary>
    public List<string> Muscles { get; private set; } = new();
    /// <summary>B7 — average speed above this is impossible for the sport (running: 25 km/h).</summary>
    public double? MaxSpeedKmh { get; private set; }

    private Sport() { }

    public static Sport Create(string key, LocalizedText name, string icon, SportCategory category, LoggingMode mode,
        bool tracksDistance, bool isOutdoor, bool requiresPhoto, IReadOnlyDictionary<string, double>? weights, int sortOrder)
    {
        var s = new Sport { Key = Slug.Normalize(key) };
        s.Update(name, icon, category, mode, tracksDistance, isOutdoor, requiresPhoto, weights, sortOrder, true);
        return s;
    }

    public void Update(LocalizedText name, string icon, SportCategory category, LoggingMode mode, bool tracksDistance,
        bool isOutdoor, bool requiresPhoto, IReadOnlyDictionary<string, double>? weights, int sortOrder, bool isActive)
    {
        Name = name;
        Icon = string.IsNullOrWhiteSpace(icon) ? "🏅" : icon.Trim()[..Math.Min(icon.Trim().Length, 8)];
        Category = category;
        LoggingMode = mode;
        TracksDistance = tracksDistance;
        IsOutdoor = isOutdoor;
        RequiresPhoto = requiresPhoto;
        StatWeights = Stats.StatWeights.Normalize(weights);
        SortOrder = sortOrder;
        IsActive = isActive;
    }

    public void SetBodyProfile(IEnumerable<string>? muscles, double? maxSpeedKmh)
    {
        if (maxSpeedKmh is <= 0 or > 300) throw new DomainException("Max speed must be 0-300 km/h");
        Muscles = MuscleGroups.Validate(muscles);
        MaxSpeedKmh = maxSpeedKmh;
    }
}

public static class Slug
{
    public static string Normalize(string key)
    {
        var k = (key ?? string.Empty).Trim().ToLowerInvariant();
        if (k.Length is < 2 or > 60 || !k.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'))
            throw new DomainException("Key must be 2-60 characters: a-z, 0-9 and '-'");
        return k;
    }
}
