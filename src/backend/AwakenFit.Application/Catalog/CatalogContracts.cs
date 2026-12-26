using AwakenFit.Domain.Catalog;

namespace AwakenFit.Application.Catalog;

public sealed record LocalizedTextDto(string Tr, string? En)
{
    public static LocalizedTextDto From(LocalizedText t) => new(t.Tr, t.En);
}

public sealed record SportDto(Guid Id, string Key, LocalizedTextDto Name, string Icon, SportCategory Category,
    LoggingMode LoggingMode, bool TracksDistance, bool IsOutdoor, bool RequiresPhoto,
    IReadOnlyDictionary<string, double> StatWeights, int SortOrder, bool IsActive, IReadOnlyList<string> Muscles, double? MaxSpeedKmh)
{
    public static SportDto From(Sport s) => new(s.Id, s.Key, LocalizedTextDto.From(s.Name), s.Icon, s.Category, s.LoggingMode,
        s.TracksDistance, s.IsOutdoor, s.RequiresPhoto, s.StatWeights, s.SortOrder, s.IsActive, s.Muscles, s.MaxSpeedKmh);
}

public sealed record ExerciseDto(Guid Id, Guid SportId, string Key, LocalizedTextDto Name, LocalizedTextDto Description,
    ExerciseTracking Tracking, IReadOnlyList<string> PrimaryMuscles, IReadOnlyList<string> SecondaryMuscles, string? Equipment,
    int DefaultRestSeconds, LocalizedTextDto FormTips, LocalizedTextDto CommonMistakes, string? MediaUrl,
    IReadOnlyDictionary<string, double> StatWeights, bool IsActive)
{
    public static ExerciseDto From(Exercise e) => new(e.Id, e.SportId, e.Key, LocalizedTextDto.From(e.Name),
        LocalizedTextDto.From(e.Description), e.Tracking, e.PrimaryMuscles, e.SecondaryMuscles, e.Equipment,
        e.DefaultRestSeconds, LocalizedTextDto.From(e.FormTips), LocalizedTextDto.From(e.CommonMistakes), e.MediaUrl,
        e.StatWeights, e.IsActive);
}

public sealed record UpsertSportRequest(string Key, LocalizedTextDto Name, string Icon, SportCategory Category,
    LoggingMode LoggingMode, bool TracksDistance, bool IsOutdoor, bool RequiresPhoto,
    Dictionary<string, double>? StatWeights, int SortOrder, bool IsActive = true, List<string>? Muscles = null, double? MaxSpeedKmh = null);

public sealed record UpsertExerciseRequest(Guid SportId, string Key, LocalizedTextDto Name, LocalizedTextDto? Description,
    ExerciseTracking Tracking, List<string> PrimaryMuscles, List<string>? SecondaryMuscles, string? Equipment,
    int DefaultRestSeconds, LocalizedTextDto? FormTips, LocalizedTextDto? CommonMistakes, string? MediaUrl,
    Dictionary<string, double> StatWeights, bool IsActive = true);

public sealed record ExerciseQuery(Guid? SportId = null, string? Muscle = null, string? Search = null, bool IncludeInactive = false);
