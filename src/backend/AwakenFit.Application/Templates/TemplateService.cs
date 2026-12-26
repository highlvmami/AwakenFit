using AwakenFit.Application.Auditing;
using AwakenFit.Application.Catalog;
using AwakenFit.Application.Common;
using AwakenFit.Application.Settings;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Templates;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Templates;

public sealed record TemplateItemDto(Guid ExerciseId, string? GroupKey, Domain.Workouts.GroupType GroupType, int TargetSets,
    int? TargetReps, double? TargetWeightKg, int? TargetDurationSeconds, double? TargetDistanceMeters, int? RestSeconds);

public sealed record TemplateDto(Guid Id, bool IsBuiltIn, Guid SportId, LocalizedTextDto Name, LocalizedTextDto Description,
    string? ProgramKey, LocalizedTextDto? ProgramName, int DayOrder, bool IsActive, IReadOnlyList<TemplateItemDto> Items)
{
    public static TemplateDto From(WorkoutTemplate t) => new(t.Id, t.IsBuiltIn, t.SportId, LocalizedTextDto.From(t.Name),
        LocalizedTextDto.From(t.Description), t.ProgramKey, t.ProgramName is null ? null : LocalizedTextDto.From(t.ProgramName),
        t.DayOrder, t.IsActive,
        t.Items.OrderBy(i => i.Order).Select(i => new TemplateItemDto(i.ExerciseId, i.GroupKey, i.GroupType, i.TargetSets, i.TargetReps,
            i.TargetWeightKg, i.TargetDurationSeconds, i.TargetDistanceMeters, i.RestSeconds)).ToList());
}

public sealed record UpsertTemplateRequest(Guid SportId, LocalizedTextDto Name, LocalizedTextDto? Description,
    string? ProgramKey, LocalizedTextDto? ProgramName, int DayOrder, List<TemplateItemDto> Items, bool IsActive = true);

public interface ITemplateService
{
    /// <summary>Active built-in templates plus the caller's own.</summary>
    Task<IReadOnlyList<TemplateDto>> ListForUserAsync(CancellationToken ct = default);
    Task<TemplateDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<TemplateDto> CreateMineAsync(UpsertTemplateRequest request, CancellationToken ct = default);
    Task<TemplateDto> UpdateMineAsync(Guid id, UpsertTemplateRequest request, CancellationToken ct = default);
    Task DeleteMineAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<TemplateDto>> ListBuiltInAsync(CancellationToken ct = default);
    Task<TemplateDto> CreateBuiltInAsync(UpsertTemplateRequest request, CancellationToken ct = default);
    Task<TemplateDto> UpdateBuiltInAsync(Guid id, UpsertTemplateRequest request, CancellationToken ct = default);
    Task DeleteBuiltInAsync(Guid id, CancellationToken ct = default);
}

/// <summary>B4 — workout templates and built-in programs.</summary>
public sealed class TemplateService(IAppDbContext db, ICurrentUser user, IClock clock, IAuditService audit,
    ISystemSettingsService settings) : ITemplateService
{
    public async Task<IReadOnlyList<TemplateDto>> ListForUserAsync(CancellationToken ct = default)
    {
        var id = user.RequireUserId();
        var list = await db.WorkoutTemplates.AsNoTracking().Include(t => t.Items)
            .Where(t => (t.OwnerId == null && t.IsActive) || t.OwnerId == id)
            .OrderBy(t => t.OwnerId == null).ThenBy(t => t.ProgramKey).ThenBy(t => t.DayOrder).ToListAsync(ct);
        return list.Select(TemplateDto.From).ToList();
    }

    public async Task<TemplateDto> GetAsync(Guid id, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var t = await db.WorkoutTemplates.AsNoTracking().Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (t is null || (t.OwnerId is not null && t.OwnerId != uid)) throw new NotFoundException("Template not found");
        return TemplateDto.From(t);
    }

    public async Task<TemplateDto> CreateMineAsync(UpsertTemplateRequest r, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        if (await db.WorkoutTemplates.CountAsync(t => t.OwnerId == uid, ct) >= WorkoutTemplate.MaxPerUser)
            throw new ValidationAppException("TEMPLATE_LIMIT", $"At most {WorkoutTemplate.MaxPerUser} templates");
        var t = await BuildAsync(uid, r with { ProgramKey = null, ProgramName = null }, ct);
        db.WorkoutTemplates.Add(t);
        await db.SaveChangesAsync(ct);
        return TemplateDto.From(t);
    }

    public async Task<TemplateDto> UpdateMineAsync(Guid id, UpsertTemplateRequest r, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var t = await db.WorkoutTemplates.Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == id && x.OwnerId == uid, ct)
            ?? throw new NotFoundException("Template not found");
        await ApplyAsync(t, r with { ProgramKey = null, ProgramName = null }, ct);
        await db.SaveChangesAsync(ct);
        return TemplateDto.From(t);
    }

    public async Task DeleteMineAsync(Guid id, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var t = await db.WorkoutTemplates.FirstOrDefaultAsync(x => x.Id == id && x.OwnerId == uid, ct)
            ?? throw new NotFoundException("Template not found");
        db.WorkoutTemplates.Remove(t);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<TemplateDto>> ListBuiltInAsync(CancellationToken ct = default) =>
        (await db.WorkoutTemplates.AsNoTracking().Include(t => t.Items).Where(t => t.OwnerId == null)
            .OrderBy(t => t.ProgramKey).ThenBy(t => t.DayOrder).ToListAsync(ct)).Select(TemplateDto.From).ToList();

    public async Task<TemplateDto> CreateBuiltInAsync(UpsertTemplateRequest r, CancellationToken ct = default)
    {
        var t = await BuildAsync(null, r, ct);
        db.WorkoutTemplates.Add(t);
        audit.Record(AuditActions.TemplateCreated, nameof(WorkoutTemplate), t.Id.ToString(), null, TemplateDto.From(t));
        await db.SaveChangesAsync(ct);
        return TemplateDto.From(t);
    }

    public async Task<TemplateDto> UpdateBuiltInAsync(Guid id, UpsertTemplateRequest r, CancellationToken ct = default)
    {
        var t = await db.WorkoutTemplates.Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == id && x.OwnerId == null, ct)
            ?? throw new NotFoundException("Template not found");
        var before = TemplateDto.From(t);
        await ApplyAsync(t, r, ct);
        audit.Record(AuditActions.TemplateUpdated, nameof(WorkoutTemplate), t.Id.ToString(), before, TemplateDto.From(t));
        await db.SaveChangesAsync(ct);
        return TemplateDto.From(t);
    }

    public async Task DeleteBuiltInAsync(Guid id, CancellationToken ct = default)
    {
        var t = await db.WorkoutTemplates.Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == id && x.OwnerId == null, ct)
            ?? throw new NotFoundException("Template not found");
        audit.Record(AuditActions.TemplateDeleted, nameof(WorkoutTemplate), t.Id.ToString(), TemplateDto.From(t), null);
        db.WorkoutTemplates.Remove(t);
        await db.SaveChangesAsync(ct);
    }

    private async Task<WorkoutTemplate> BuildAsync(Guid? owner, UpsertTemplateRequest r, CancellationToken ct)
    {
        var (sport, exercises) = await LoadAsync(r, ct);
        return WorkoutTemplate.Create(owner, sport, Name(r.Name), Desc(r.Description), r.ProgramKey,
            r.ProgramName is null ? null : LocalizedText.Required(r.ProgramName.Tr, r.ProgramName.En, "Program name", 80),
            r.DayOrder, Items(r), exercises, await settings.GetWorkoutRulesAsync(ct), clock.UtcNow);
    }

    private async Task ApplyAsync(WorkoutTemplate t, UpsertTemplateRequest r, CancellationToken ct)
    {
        var (sport, exercises) = await LoadAsync(r, ct);
        t.Update(sport, Name(r.Name), Desc(r.Description), r.ProgramKey,
            r.ProgramName is null ? null : LocalizedText.Required(r.ProgramName.Tr, r.ProgramName.En, "Program name", 80),
            r.DayOrder, Items(r), exercises, await settings.GetWorkoutRulesAsync(ct), r.IsActive, clock.UtcNow);
    }

    private async Task<(Sport, Dictionary<Guid, Exercise>)> LoadAsync(UpsertTemplateRequest r, CancellationToken ct)
    {
        var sport = await db.Sports.AsNoTracking().FirstOrDefaultAsync(s => s.Id == r.SportId, ct) ?? throw new NotFoundException("Sport not found");
        var ids = (r.Items ?? new()).Select(i => i.ExerciseId).Distinct().ToList();
        var exercises = await db.Exercises.AsNoTracking().Where(e => ids.Contains(e.Id) && e.SportId == sport.Id).ToDictionaryAsync(e => e.Id, ct);
        return (sport, exercises);
    }

    private static List<TemplateItemInput> Items(UpsertTemplateRequest r) => (r.Items ?? new()).Select(i => new TemplateItemInput(
        i.ExerciseId, i.GroupKey, i.GroupType, i.TargetSets, i.TargetReps, i.TargetWeightKg, i.TargetDurationSeconds,
        i.TargetDistanceMeters, i.RestSeconds)).ToList();

    private static LocalizedText Name(LocalizedTextDto? n) => LocalizedText.Required(n?.Tr, n?.En, "Name", 80);
    private static LocalizedText Desc(LocalizedTextDto? d) => LocalizedText.Optional(d?.Tr, d?.En, "Description", 1000);
}
