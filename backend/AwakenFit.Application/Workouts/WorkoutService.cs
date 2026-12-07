using AwakenFit.Application.Common;
using AwakenFit.Application.Progression;
using AwakenFit.Application.Settings;
using AwakenFit.Domain;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Photos;
using AwakenFit.Domain.Workouts;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Workouts;

public interface IWorkoutService
{
    /// <summary>Idempotent on the client id (G1): a repeated request returns the existing workout.</summary>
    Task<SaveWorkoutResult> CreateAsync(SaveWorkoutRequest request, CancellationToken ct = default);
    Task<WorkoutDto> UpdateAsync(Guid id, SaveWorkoutRequest request, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
    Task<WorkoutDto> RestoreAsync(Guid id, CancellationToken ct = default);
    Task<WorkoutDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<PagedResult<WorkoutDto>> ListAsync(WorkoutQuery query, CancellationToken ct = default);
    Task<WorkoutDto?> GetLastAsync(Guid sportId, CancellationToken ct = default);
    Task<ExerciseHistoryDto> GetExerciseHistoryAsync(Guid exerciseId, int limit, CancellationToken ct = default);
    Task<QuickStartDto> GetQuickStartAsync(CancellationToken ct = default);
    /// <summary>B1 — the recorded GPS route (owner only).</summary>
    Task<RouteDto> GetRouteAsync(Guid id, CancellationToken ct = default);
}

public sealed class WorkoutService(IAppDbContext db, ICurrentUser user, IClock clock, ISystemSettingsService settings,
    IProgressionService progression, Competition.ICompetitionTracker competition, IWorkoutExtras extras) : IWorkoutService
{
    public const string ReasonSimilarPhoto = "similar-photo";
    public const string ReasonLongSession = "long-session";

    public async Task<SaveWorkoutResult> CreateAsync(SaveWorkoutRequest r, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var clientId = (r.ClientId ?? string.Empty).Trim();
        var existing = await Full().FirstOrDefaultAsync(w => w.UserId == uid && w.ClientId == clientId, ct);
        if (existing is not null)
            return new SaveWorkoutResult(WorkoutDto.From(existing) with { Reward = await progression.GetRewardAsync(existing.Id, ct) }, false);

        var rules = await settings.GetWorkoutRulesAsync(ct);
        var (sport, exercises) = await LoadAsync(r, ct);
        var now = clock.UtcNow;
        // Stage 11 — a GPS route's distance replaces the typed one; camera counts are checked (B1, B2).
        var extra = await extras.PrepareAsync(r, ToInput(r), sport, exercises, null, ct);
        var workout = Workout.Create(uid, clientId, extra.Input, sport, exercises, rules, now);
        await ApplyPhotoRulesAsync(workout, sport, rules, ct);
        await ApplyAntiCheatAsync(workout, sport, exercises, ct);
        await extras.ApplyAsync(workout, sport, r, extra, null, true, now, ct);
        db.Workouts.Add(workout);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Two concurrent syncs of the same offline entry: the unique (UserId, ClientId) index wins.
            db.Workouts.Entry(workout).State = EntityState.Detached;
            var winner = await Full().AsNoTracking().FirstOrDefaultAsync(w => w.UserId == uid && w.ClientId == clientId, ct);
            if (winner is null) throw;
            return new SaveWorkoutResult(WorkoutDto.From(winner) with { Reward = await progression.GetRewardAsync(winner.Id, ct) }, false);
        }
        var reward = await RebuildAsync(workout, workout.StartedAt, ct);
        // Stage 10 — guild, raid, world boss, challenge and partner scores follow the ledger.
        await competition.RefreshAsync(uid, ct);
        return new SaveWorkoutResult(WorkoutDto.From(workout) with { Reward = reward }, true);
    }

    public async Task<WorkoutDto> UpdateAsync(Guid id, SaveWorkoutRequest r, CancellationToken ct = default)
    {
        var workout = await OwnedAsync(id, ct);
        var rules = await settings.GetWorkoutRulesAsync(ct);
        var (sport, exercises) = await LoadAsync(r, ct);
        var oldPhoto = workout.PhotoId;
        var oldStart = workout.StartedAt;
        var route = await db.WorkoutRoutes.FirstOrDefaultAsync(x => x.WorkoutId == workout.Id, ct);
        var extra = await extras.PrepareAsync(r, ToInput(r), sport, exercises, route, ct);
        workout.Update(extra.Input, sport, exercises, rules, clock.UtcNow);
        if (sport.RequiresPhoto || workout.PhotoId != oldPhoto) await ApplyPhotoRulesAsync(workout, sport, rules, ct);
        await ApplyAntiCheatAsync(workout, sport, exercises, ct);
        await extras.ApplyAsync(workout, sport, r, extra, route, oldStart != workout.StartedAt, clock.UtcNow, ct);
        await db.SaveChangesAsync(ct);
        var from = oldStart < workout.StartedAt ? oldStart : workout.StartedAt;
        var reward = await RebuildAsync(workout, from, ct);
        await competition.RefreshAsync(workout.UserId, ct);
        return WorkoutDto.From(workout) with { Reward = reward };
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var workout = await OwnedAsync(id, ct, includeDeleted: true);
        workout.SoftDelete(clock.UtcNow);
        await db.SaveChangesAsync(ct);
        await progression.RebuildAsync(workout.UserId, DayStart(workout, workout.StartedAt), ct);
        await competition.RefreshAsync(workout.UserId, ct);
    }

    public async Task<WorkoutDto> RestoreAsync(Guid id, CancellationToken ct = default)
    {
        var workout = await OwnedAsync(id, ct, includeDeleted: true);
        workout.Restore(clock.UtcNow, await settings.GetWorkoutRulesAsync(ct));
        await db.SaveChangesAsync(ct);
        var reward = await RebuildAsync(workout, workout.StartedAt, ct);
        await competition.RefreshAsync(workout.UserId, ct);
        return WorkoutDto.From(workout) with { Reward = reward };
    }

    /// <summary>B1 — the owner's recorded route.</summary>
    public Task<RouteDto> GetRouteAsync(Guid id, CancellationToken ct = default) => extras.RouteAsync(id, user.RequireUserId(), ct);

    public async Task<WorkoutDto> GetAsync(Guid id, CancellationToken ct = default) =>
        WorkoutDto.From(await OwnedAsync(id, ct)) with { Reward = await progression.GetRewardAsync(id, ct) };

    public async Task<PagedResult<WorkoutDto>> ListAsync(WorkoutQuery query, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var page = new PageRequest(query.Page, Math.Min(query.PageSize, 50));
        var q = db.Workouts.AsNoTracking().Where(w => w.UserId == uid && w.DeletedAt == null);
        if (query.SportId is { } sportId) q = q.Where(w => w.SportId == sportId);
        if (query.From is { } from) q = q.Where(w => w.StartedAt >= from);
        if (query.To is { } to) q = q.Where(w => w.StartedAt < to);
        var total = await q.CountAsync(ct);
        var items = await q.Include(w => w.Exercises).ThenInclude(e => e.Sets)
            .OrderByDescending(w => w.StartedAt).Skip(page.Skip).Take(page.SafePageSize).ToListAsync(ct);
        return new PagedResult<WorkoutDto>(items.Select(WorkoutDto.From).ToList(), page.SafePage, page.SafePageSize, total);
    }

    public async Task<WorkoutDto?> GetLastAsync(Guid sportId, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var w = await Full().AsNoTracking().Where(x => x.UserId == uid && x.SportId == sportId && x.DeletedAt == null)
            .OrderByDescending(x => x.StartedAt).FirstOrDefaultAsync(ct);
        return w is null ? null : WorkoutDto.From(w);
    }

    public async Task<ExerciseHistoryDto> GetExerciseHistoryAsync(Guid exerciseId, int limit, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        limit = Math.Clamp(limit, 1, 100);
        var workouts = await Full().AsNoTracking()
            .Where(w => w.UserId == uid && w.DeletedAt == null && w.Exercises.Any(e => e.ExerciseId == exerciseId))
            .OrderByDescending(w => w.StartedAt).Take(limit).ToListAsync(ct);
        return BuildHistory(exerciseId, workouts);
    }

    /// <summary>Pure projection so the e1RM series logic is unit-testable.</summary>
    public static ExerciseHistoryDto BuildHistory(Guid exerciseId, IReadOnlyList<Workout> newestFirst)
    {
        var points = new List<ExerciseSessionPoint>();
        string? lastNote = null;
        List<SetDto> lastSets = new();
        DateTimeOffset? lastDate = null;
        foreach (var w in newestFirst)
        {
            var entries = w.Exercises.Where(e => e.ExerciseId == exerciseId).ToList();
            var sets = entries.SelectMany(e => e.Sets.OrderBy(s => s.Order)).ToList();
            var working = sets.Where(s => !s.IsWarmup).ToList();
            if (lastDate is null)
            {
                lastDate = w.StartedAt;
                lastSets = sets.Select(s => new SetDto(s.Reps, s.WeightKg, s.DurationSeconds, s.DistanceMeters, s.Rpe, s.IsWarmup)).ToList();
            }
            lastNote ??= entries.Select(e => e.Notes).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
            points.Add(new ExerciseSessionPoint(w.Id, w.StartedAt,
                working.Select(s => OneRepMax.Estimate(s.WeightKg ?? 0, s.Reps ?? 0)).DefaultIfEmpty(0).Max(),
                working.Select(s => s.WeightKg ?? 0).DefaultIfEmpty(0).Max(),
                working.Sum(s => s.Reps ?? 0),
                Math.Round(working.Sum(s => (s.WeightKg ?? 0) * (s.Reps ?? 0)), 1)));
        }
        points.Reverse(); // oldest first for charts
        return new ExerciseHistoryDto(exerciseId, lastNote, lastSets, lastDate,
            points.Select(p => p.BestE1rm).DefaultIfEmpty(0).Max(), points);
    }

    public async Task<QuickStartDto> GetQuickStartAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var recent = await db.Workouts.AsNoTracking().Where(w => w.UserId == uid && w.DeletedAt == null)
            .OrderByDescending(w => w.StartedAt).Take(30).Select(w => w.SportId).ToListAsync(ct);
        var last = await Full().AsNoTracking().Where(w => w.UserId == uid && w.DeletedAt == null)
            .OrderByDescending(w => w.StartedAt).FirstOrDefaultAsync(ct);
        return new QuickStartDto(recent.Distinct().Take(6).ToList(), last is null ? null : WorkoutDto.From(last));
    }

    /// <summary>Photo-proof rules: ownership, one workout per photo, daily limit, review flags.</summary>
    private async Task ApplyPhotoRulesAsync(Workout workout, Sport sport, WorkoutRules rules, CancellationToken ct)
    {
        WorkoutPhoto? photo = null;
        if (workout.PhotoId is { } photoId)
        {
            photo = await db.WorkoutPhotos.FirstOrDefaultAsync(p => p.Id == photoId && p.UserId == workout.UserId, ct)
                ?? throw new ValidationAppException("PHOTO_NOT_FOUND", "Photo not found");
            photo.AttachTo(workout.Id);
        }
        if (!sport.RequiresPhoto) return;

        var (dayStart, dayEnd) = LocalDay(workout.StartedAt, workout.TimeZoneId);
        var photoSportIds = await db.Sports.AsNoTracking().Where(s => s.RequiresPhoto).Select(s => s.Id).ToListAsync(ct);
        var sameDay = await db.Workouts.CountAsync(w => w.UserId == workout.UserId && w.Id != workout.Id && w.DeletedAt == null
            && photoSportIds.Contains(w.SportId) && w.StartedAt >= dayStart && w.StartedAt < dayEnd, ct);
        if (sameDay >= rules.MaxPhotoWorkoutsPerDay)
            throw new DomainException($"At most {rules.MaxPhotoWorkoutsPerDay} photo workouts per day", "PHOTO_DAILY_LIMIT");

        if (photo?.SimilarToPhotoId is not null) workout.FlagForReview(ReasonSimilarPhoto);
        else if (workout.DurationSeconds > rules.ReviewPhotoWorkoutLongerThanMinutes * 60) workout.FlagForReview(ReasonLongSession);
    }

    /// <summary>B7 — only an approved entry can become suspicious; one already in review keeps its first reason.</summary>
    private async Task ApplyAntiCheatAsync(Workout workout, Sport sport, IReadOnlyDictionary<Guid, Exercise> exercises, CancellationToken ct)
    {
        if (workout.ReviewStatus != ReviewStatus.Approved) return;
        if (await progression.CheckAntiCheatAsync(workout, sport, exercises, ct) is { } reason) workout.FlagForReview(reason);
    }

    private async Task<RewardSummaryDto?> RebuildAsync(Workout workout, DateTimeOffset from, CancellationToken ct)
    {
        var change = await progression.RebuildAsync(workout.UserId, DayStart(workout, from), ct);
        var reward = await db.WorkoutRewards.AsNoTracking().FirstOrDefaultAsync(r => r.WorkoutId == workout.Id, ct);
        return reward is null ? null : RewardSummaryDto.From(reward, change);
    }

    /// <summary>Rewards are recomputed from the start of the workout's local day (the daily XP cap is per day).</summary>
    private static DateTimeOffset DayStart(Workout workout, DateTimeOffset instant) => LocalDay(instant, workout.TimeZoneId).Start.AddDays(-1);

    public static (DateTimeOffset Start, DateTimeOffset End) LocalDay(DateTimeOffset instant, string? timeZoneId)
    {
        var tz = TimeZoneInfo.Utc;
        if (!string.IsNullOrWhiteSpace(timeZoneId))
        {
            try { tz = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId); }
            catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException) { }
        }
        var local = TimeZoneInfo.ConvertTime(instant, tz);
        var start = new DateTimeOffset(local.Date, tz.GetUtcOffset(local.Date));
        return (start.ToUniversalTime(), start.AddDays(1).ToUniversalTime());
    }

    private IQueryable<Workout> Full() => db.Workouts.Include(w => w.Exercises).ThenInclude(e => e.Sets);

    private async Task<Workout> OwnedAsync(Guid id, CancellationToken ct, bool includeDeleted = false)
    {
        var uid = user.RequireUserId();
        var w = await Full().FirstOrDefaultAsync(x => x.Id == id && x.UserId == uid, ct);
        if (w is null || (!includeDeleted && w.DeletedAt is not null)) throw new NotFoundException("Workout not found");
        return w;
    }

    private async Task<(Sport, Dictionary<Guid, Exercise>)> LoadAsync(SaveWorkoutRequest r, CancellationToken ct)
    {
        var sport = await db.Sports.AsNoTracking().FirstOrDefaultAsync(s => s.Id == r.SportId, ct)
            ?? throw new ValidationAppException("SPORT_NOT_FOUND", "Sport not found");
        var ids = (r.Exercises ?? new()).Select(e => e.ExerciseId).Distinct().ToList();
        var exercises = await db.Exercises.AsNoTracking().Where(e => ids.Contains(e.Id) && e.SportId == sport.Id).ToDictionaryAsync(e => e.Id, ct);
        return (sport, exercises);
    }

    private static WorkoutInput ToInput(SaveWorkoutRequest r) => new(r.SportId, r.StartedAt, r.DurationSeconds, r.Intensity,
        r.DistanceMeters, r.Rpe, r.Notes, r.WarmupDone, r.CooldownDone, r.TemplateId, r.PhotoId, r.TimeZoneId,
        (r.Exercises ?? new()).Select(e => new ExerciseInput(e.ExerciseId, e.GroupKey, e.GroupType, e.Notes,
            (e.Sets ?? new()).Select(s => new SetInput(s.Reps, s.WeightKg, s.DurationSeconds, s.DistanceMeters, s.Rpe, s.IsWarmup)).ToList(),
            e.CameraReps))
            .ToList());
}
