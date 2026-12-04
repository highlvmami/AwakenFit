using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Catalog;

public interface ICatalogService
{
    Task<IReadOnlyList<SportDto>> ListSportsAsync(bool includeInactive, CancellationToken ct = default);
    Task<IReadOnlyList<ExerciseDto>> ListExercisesAsync(ExerciseQuery query, CancellationToken ct = default);
    Task<ExerciseDto> GetExerciseAsync(Guid id, CancellationToken ct = default);
    Task<SportDto> CreateSportAsync(UpsertSportRequest request, CancellationToken ct = default);
    Task<SportDto> UpdateSportAsync(Guid id, UpsertSportRequest request, CancellationToken ct = default);
    Task<ExerciseDto> CreateExerciseAsync(UpsertExerciseRequest request, CancellationToken ct = default);
    Task<ExerciseDto> UpdateExerciseAsync(Guid id, UpsertExerciseRequest request, CancellationToken ct = default);
}

/// <summary>Sports and the exercise library (I5). Writes are admin-only and audited.</summary>
public sealed class CatalogService(IAppDbContext db, IAuditService audit) : ICatalogService
{
    public async Task<IReadOnlyList<SportDto>> ListSportsAsync(bool includeInactive, CancellationToken ct = default)
    {
        var q = db.Sports.AsNoTracking();
        if (!includeInactive) q = q.Where(s => s.IsActive);
        return (await q.OrderBy(s => s.SortOrder).ThenBy(s => s.Key).ToListAsync(ct)).Select(SportDto.From).ToList();
    }

    public async Task<IReadOnlyList<ExerciseDto>> ListExercisesAsync(ExerciseQuery query, CancellationToken ct = default)
    {
        var q = db.Exercises.AsNoTracking();
        if (!query.IncludeInactive) q = q.Where(e => e.IsActive);
        if (query.SportId is { } sportId) q = q.Where(e => e.SportId == sportId);
        IEnumerable<Exercise> list = await q.OrderBy(e => e.Key).ToListAsync(ct);
        if (!string.IsNullOrWhiteSpace(query.Muscle))
        {
            var m = query.Muscle.Trim().ToLowerInvariant();
            list = list.Where(e => e.PrimaryMuscles.Contains(m) || e.SecondaryMuscles.Contains(m));
        }
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            list = list.Where(e => e.Key.Contains(s, StringComparison.OrdinalIgnoreCase)
                || e.Name.Tr.Contains(s, StringComparison.CurrentCultureIgnoreCase)
                || (e.Name.En?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false));
        }
        return list.Select(ExerciseDto.From).ToList();
    }

    public async Task<ExerciseDto> GetExerciseAsync(Guid id, CancellationToken ct = default) =>
        ExerciseDto.From(await db.Exercises.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, ct) ?? throw new NotFoundException("Exercise not found"));

    public async Task<SportDto> CreateSportAsync(UpsertSportRequest r, CancellationToken ct = default)
    {
        var key = Slug.Normalize(r.Key);
        if (await db.Sports.AnyAsync(s => s.Key == key, ct)) throw new ConflictException("KEY_EXISTS", $"Sport '{key}' already exists");
        var sport = Sport.Create(key, Name(r.Name), r.Icon, r.Category, r.LoggingMode, r.TracksDistance, r.IsOutdoor,
            r.RequiresPhoto, r.StatWeights, r.SortOrder);
        if (!r.IsActive) sport.Update(sport.Name, sport.Icon, sport.Category, sport.LoggingMode, sport.TracksDistance,
            sport.IsOutdoor, sport.RequiresPhoto, sport.StatWeights, sport.SortOrder, false);
        sport.SetBodyProfile(r.Muscles, r.MaxSpeedKmh);
        db.Sports.Add(sport);
        audit.Record(AuditActions.SportCreated, nameof(Sport), sport.Id.ToString(), null, SportDto.From(sport));
        await db.SaveChangesAsync(ct);
        return SportDto.From(sport);
    }

    public async Task<SportDto> UpdateSportAsync(Guid id, UpsertSportRequest r, CancellationToken ct = default)
    {
        var sport = await db.Sports.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new NotFoundException("Sport not found");
        var before = SportDto.From(sport);
        sport.Update(Name(r.Name), r.Icon, r.Category, r.LoggingMode, r.TracksDistance, r.IsOutdoor, r.RequiresPhoto,
            r.StatWeights, r.SortOrder, r.IsActive);
        sport.SetBodyProfile(r.Muscles, r.MaxSpeedKmh);
        audit.Record(AuditActions.SportUpdated, nameof(Sport), sport.Id.ToString(), before, SportDto.From(sport));
        await db.SaveChangesAsync(ct);
        return SportDto.From(sport);
    }

    public async Task<ExerciseDto> CreateExerciseAsync(UpsertExerciseRequest r, CancellationToken ct = default)
    {
        var key = Slug.Normalize(r.Key);
        if (await db.Exercises.AnyAsync(e => e.Key == key, ct)) throw new ConflictException("KEY_EXISTS", $"Exercise '{key}' already exists");
        await EnsureExerciseSport(r.SportId, ct);
        var e = Exercise.Create(r.SportId, key, Name(r.Name), r.Tracking, r.PrimaryMuscles, r.SecondaryMuscles, r.StatWeights,
            r.DefaultRestSeconds, r.Equipment, Text(r.Description, "Description", 2000), Text(r.FormTips, "Form tips", 4000),
            Text(r.CommonMistakes, "Common mistakes", 4000), r.MediaUrl);
        if (!r.IsActive) Apply(e, r);
        db.Exercises.Add(e);
        audit.Record(AuditActions.ExerciseCreated, nameof(Exercise), e.Id.ToString(), null, ExerciseDto.From(e));
        await db.SaveChangesAsync(ct);
        return ExerciseDto.From(e);
    }

    public async Task<ExerciseDto> UpdateExerciseAsync(Guid id, UpsertExerciseRequest r, CancellationToken ct = default)
    {
        var e = await db.Exercises.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Exercise not found");
        await EnsureExerciseSport(r.SportId, ct);
        var before = ExerciseDto.From(e);
        Apply(e, r);
        audit.Record(AuditActions.ExerciseUpdated, nameof(Exercise), e.Id.ToString(), before, ExerciseDto.From(e));
        await db.SaveChangesAsync(ct);
        return ExerciseDto.From(e);
    }

    private static void Apply(Exercise e, UpsertExerciseRequest r) =>
        e.Update(r.SportId, Name(r.Name), Text(r.Description, "Description", 2000), r.Tracking, r.PrimaryMuscles, r.SecondaryMuscles,
            r.Equipment, r.DefaultRestSeconds, Text(r.FormTips, "Form tips", 4000), Text(r.CommonMistakes, "Common mistakes", 4000),
            r.MediaUrl, r.StatWeights, r.IsActive);

    private async Task EnsureExerciseSport(Guid sportId, CancellationToken ct)
    {
        var sport = await db.Sports.AsNoTracking().FirstOrDefaultAsync(s => s.Id == sportId, ct) ?? throw new NotFoundException("Sport not found");
        if (sport.LoggingMode != LoggingMode.ExerciseSets)
            throw new ValidationAppException("SPORT_NOT_EXERCISE_BASED", "Exercises can only belong to exercise-set sports");
    }

    private static LocalizedText Name(LocalizedTextDto? n) => LocalizedText.Required(n?.Tr, n?.En, "Name", 80);
    private static LocalizedText Text(LocalizedTextDto? t, string field, int max) => LocalizedText.Optional(t?.Tr, t?.En, field, max);
}
