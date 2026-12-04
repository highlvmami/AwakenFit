using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Workouts;
using AwakenFit.Domain;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Progression;
using AwakenFit.Domain.Workouts;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Progression;

public interface IProgressionService
{
    Task<ProgressDto> GetMineAsync(CancellationToken ct = default);
    Task<ProgressDto> GetForUserAsync(Guid userId, CancellationToken ct = default);
    Task<ProgressDto> AllocateAsync(AllocateRequest request, CancellationToken ct = default);
    Task<ProgressDto> AcknowledgeLevelAsync(int level, CancellationToken ct = default);
    Task<StatDetailDto> GetStatDetailAsync(string stat, CancellationToken ct = default);
    Task<IReadOnlyList<PersonalRecordDto>> GetRecordsAsync(CancellationToken ct = default);
    Task<BodyStatusDto> GetBodyAsync(CancellationToken ct = default);
    Task<RewardSummaryDto?> GetRewardAsync(Guid workoutId, CancellationToken ct = default);

    /// <summary>Recomputes rewards of the user's workouts from <paramref name="from"/> on and refreshes the totals.</summary>
    Task<ProgressChange> RebuildAsync(Guid userId, DateTimeOffset? from, CancellationToken ct = default);

    /// <summary>B7 rules for a workout about to be saved; returns a review reason or null.</summary>
    Task<string?> CheckAntiCheatAsync(Workout workout, Sport sport, IReadOnlyDictionary<Guid, Exercise> exercises, CancellationToken ct = default);

    Task<ProgressDto> AdminUpdateAsync(Guid userId, AdminProgressUpdate request, CancellationToken ct = default);
    Task ResetAsync(Guid userId, ResetMode mode, bool byAdmin, CancellationToken ct = default);
}

/// <summary>
/// The progression ledger (spec §4). Every workout has a frozen <see cref="WorkoutReward"/>; totals are the sum of counted
/// rewards plus admin adjustments. When a workout changes, rewards from its local day on are recomputed in time order,
/// so the daily cap (§4.4), fatigue (B6) and records (B5) always agree with the history.
/// </summary>
public sealed class ProgressionService(
    IAppDbContext db,
    ICurrentUser user,
    IClock clock,
    ISystemSettingsService settings,
    IAuditService audit) : IProgressionService
{
    public const string HeldPending = "pending-review";
    public const string HeldRejected = "rejected";
    public const string HeldBeforeReset = "before-reset";

    public Task<ProgressDto> GetMineAsync(CancellationToken ct = default) => GetForUserAsync(user.RequireUserId(), ct);

    public async Task<ProgressDto> GetForUserAsync(Guid userId, CancellationToken ct = default)
    {
        var progress = await EnsureAsync(userId, ct);
        var b = await settings.GetGameBalanceAsync(ct);
        return await BuildDtoAsync(progress, b, ct);
    }

    public async Task<ProgressDto> AllocateAsync(AllocateRequest request, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var progress = await EnsureAsync(uid, ct);
        var b = await settings.GetGameBalanceAsync(ct);
        var now = clock.UtcNow;
        var spent = progress.Allocate(request.Points ?? new(), b.Leveling, now);
        db.StatAllocations.Add(StatAllocation.Create(uid, spent, now));
        await db.SaveChangesAsync(ct);
        return await BuildDtoAsync(progress, b, ct);
    }

    public async Task<ProgressDto> AcknowledgeLevelAsync(int level, CancellationToken ct = default)
    {
        var progress = await EnsureAsync(user.RequireUserId(), ct);
        var b = await settings.GetGameBalanceAsync(ct);
        progress.AcknowledgeLevel(level, b.Leveling);
        await db.SaveChangesAsync(ct);
        return await BuildDtoAsync(progress, b, ct);
    }

    public async Task<StatDetailDto> GetStatDetailAsync(string stat, CancellationToken ct = default)
    {
        var code = StatMap.Code(stat);
        var uid = user.RequireUserId();
        var progress = await EnsureAsync(uid, ct);
        var b = await settings.GetGameBalanceAsync(ct);
        var dto = await BuildDtoAsync(progress, b, ct);
        var totals = dto.Stats.ToDictionary(s => s.Code, s => s.Total);

        var rewards = await CountedRewardsAsync(uid, progress, ct);
        var sources = rewards.SelectMany(r => r.Contributions).Where(c => c.Stat == code)
            .GroupBy(c => (c.Kind, c.SourceId))
            .Select(g => new StatSourceDto(g.Key.Kind, g.Key.SourceId, Math.Round(g.Sum(c => c.Amount), 2)))
            .OrderByDescending(s => s.Amount).Take(6).ToList();
        var adjustments = await db.ProgressAdjustments.AsNoTracking().Where(a => a.UserId == uid).ToListAsync(ct);
        var allocations = await db.StatAllocations.AsNoTracking().Where(a => a.UserId == uid).ToListAsync(ct);
        var adminTotal = adjustments.Sum(a => a.StatProgress.TryGetValue(code, out var v) ? v : 0);
        if (Math.Abs(adminTotal) > 0.001) sources.Add(new StatSourceDto("admin", null, Math.Round(adminTotal, 2)));

        return new StatDetailDto(
            dto.Stats.First(s => s.Code == code),
            DerivedStats.EffectOfOnePoint(code, totals, dto.Level, b.Derived).Select(e => new StatEffectDto(e.Key, e.Delta)).ToList(),
            sources,
            History(code, rewards, adjustments, allocations, b, await TimeZoneAsync(uid, ct)),
            progress.TrainingProgress.TryGetValue(code, out var tp) ? Math.Round(tp, 2) : 0);
    }

    public async Task<IReadOnlyList<PersonalRecordDto>> GetRecordsAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var progress = await EnsureAsync(uid, ct);
        var (sports, exercises) = await CatalogAsync(ct);
        var workouts = await db.Workouts.AsNoTracking().Include(w => w.Exercises).ThenInclude(e => e.Sets)
            .Where(w => w.UserId == uid && w.DeletedAt == null && w.ReviewStatus == ReviewStatus.Approved)
            .OrderBy(w => w.StartedAt).ToListAsync(ct);
        var bests = new Dictionary<string, (RecordValue Value, Workout Workout)>();
        foreach (var w in workouts.Where(w => progress.ResetAt is null || w.StartedAt >= progress.ResetAt))
        {
            if (!sports.TryGetValue(w.SportId, out var sport)) continue;
            foreach (var v in PersonalRecords.Extract(w, sport, exercises))
            {
                var key = PersonalRecords.Key(v.Kind, v.SourceId, v.Type);
                if (!bests.TryGetValue(key, out var best) || PersonalRecords.Better(v.Type, v.Value, best.Value.Value)) bests[key] = (v, w);
            }
        }
        return bests.Values.OrderByDescending(x => x.Workout.StartedAt)
            .Select(x => new PersonalRecordDto(x.Value.Kind, x.Value.SourceId, x.Value.Type, x.Value.Value, x.Workout.StartedAt, x.Workout.Id))
            .ToList();
    }

    public async Task<BodyStatusDto> GetBodyAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        await EnsureAsync(uid, ct);
        var b = await settings.GetGameBalanceAsync(ct);
        var now = clock.UtcNow;
        var since = now.AddDays(-Math.Max(7, b.Fatigue.LookbackDays));
        var rewards = await db.WorkoutRewards.AsNoTracking()
            .Where(r => r.UserId == uid && r.StartedAt >= since && r.HeldReason != HeldRejected).ToListAsync(ct);
        var fatigue = FatigueModel.At(now, rewards.Select(r => new FatigueModel.LoadEvent(r.StartedAt, r.MuscleLoads)), b.Fatigue);
        var weekAgo = now.AddDays(-7);
        var weeklyLoad = rewards.Where(r => r.StartedAt >= weekAgo).SelectMany(r => r.MuscleLoads)
            .GroupBy(kv => kv.Key).ToDictionary(g => g.Key, g => Math.Round(g.Sum(kv => kv.Value), 1));

        var (_, exercises) = await CatalogAsync(ct);
        var workouts = await db.Workouts.AsNoTracking().Include(w => w.Exercises).ThenInclude(e => e.Sets)
            .Where(w => w.UserId == uid && w.DeletedAt == null && w.StartedAt >= weekAgo && w.ReviewStatus != ReviewStatus.Rejected)
            .ToListAsync(ct);
        var sets = new Dictionary<string, int>();
        foreach (var e in workouts.SelectMany(w => w.Exercises))
        {
            if (!exercises.TryGetValue(e.ExerciseId, out var ex)) continue;
            var working = e.Sets.Count(s => !s.IsWarmup);
            foreach (var m in ex.PrimaryMuscles) sets[m] = (sets.TryGetValue(m, out var v) ? v : 0) + working;
        }
        return new BodyStatusDto(fatigue, weeklyLoad, sets, b.Fatigue.HalfLifeHours);
    }

    public async Task<RewardSummaryDto?> GetRewardAsync(Guid workoutId, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var reward = await db.WorkoutRewards.AsNoTracking().FirstOrDefaultAsync(r => r.WorkoutId == workoutId && r.UserId == uid, ct);
        if (reward is null && await db.Workouts.AnyAsync(w => w.Id == workoutId && w.UserId == uid && w.DeletedAt == null, ct))
        {
            await RebuildAsync(uid, null, ct);
            reward = await db.WorkoutRewards.AsNoTracking().FirstOrDefaultAsync(r => r.WorkoutId == workoutId, ct);
        }
        return reward is null ? null : RewardSummaryDto.From(reward, null);
    }

    public async Task<ProgressChange> RebuildAsync(Guid userId, DateTimeOffset? from, CancellationToken ct = default)
    {
        var b = await settings.GetGameBalanceAsync(ct);
        var now = clock.UtcNow;
        var progress = await db.UserProgress.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (progress is null)
        {
            progress = UserProgress.Create(userId, now);
            db.UserProgress.Add(progress);
            from = null; // first time: compute everything
        }
        var before = Snapshot(progress, b);
        var tz = await TimeZoneAsync(userId, ct);
        var (sports, exercises) = await CatalogAsync(ct);

        var workouts = await db.Workouts.AsNoTracking().Include(w => w.Exercises).ThenInclude(e => e.Sets)
            .Where(w => w.UserId == userId && w.DeletedAt == null)
            .OrderBy(w => w.StartedAt).ThenBy(w => w.CreatedAt).ToListAsync(ct);
        var rewards = await db.WorkoutRewards.Where(r => r.UserId == userId).ToListAsync(ct);
        var alive = workouts.Select(w => w.Id).ToHashSet();
        foreach (var stale in rewards.Where(r => !alive.Contains(r.WorkoutId))) db.WorkoutRewards.Remove(stale);
        var byWorkout = rewards.Where(r => alive.Contains(r.WorkoutId)).ToDictionary(r => r.WorkoutId);

        var loadHistory = new List<FatigueModel.LoadEvent>();
        var bests = new Dictionary<string, RecordValue>();
        var dailyXp = new Dictionary<DateOnly, long>();
        DateOnly? lastCountedDay = null;

        foreach (var w in workouts)
        {
            if (!sports.TryGetValue(w.SportId, out var sport)) continue;
            var load = TrainingLoad.Compute(w, sport, exercises, b);
            var day = LocalDate(w.StartedAt, w.TimeZoneId ?? tz);
            var held = w.ReviewStatus switch
            {
                ReviewStatus.PendingReview => HeldPending,
                ReviewStatus.Rejected => HeldRejected,
                _ => progress.ResetAt is { } reset && w.StartedAt < reset ? HeldBeforeReset : null,
            };
            var counted = held is null;
            var values = PersonalRecords.Extract(w, sport, exercises);
            byWorkout.TryGetValue(w.Id, out var reward);

            var frozen = from is { } f && w.StartedAt < f && reward is not null;
            if (!frozen)
            {
                var earlierToday = dailyXp.TryGetValue(day, out var x) ? x : 0;
                var afterRest = lastCountedDay is { } last && earlierToday == 0
                    && day.DayNumber - last.DayNumber >= 2 && day.DayNumber - last.DayNumber <= b.Bonuses.RecoveryMaxGapDays;
                var hits = counted ? PersonalRecords.Detect(bests, values) : [];
                var ctx = new RewardContext(FatigueModel.At(w.StartedAt, loadHistory, b.Fatigue), earlierToday, afterRest, hits.Count);
                var result = RewardCalculator.Calculate(load, w.WarmupDone, w.CooldownDone, ctx, b);
                if (reward is null)
                {
                    reward = WorkoutReward.Create(w.Id, userId);
                    db.WorkoutRewards.Add(reward);
                    byWorkout[w.Id] = reward;
                }
                reward.Set(w.StartedAt, counted, held, result, hits, load.MuscleLoads, now);
            }

            if (reward!.Counted)
            {
                dailyXp[day] = (dailyXp.TryGetValue(day, out var t) ? t : 0) + reward.Xp;
                lastCountedDay = day;
                PersonalRecords.Accumulate(bests, values);
            }
            if (w.ReviewStatus != ReviewStatus.Rejected) loadHistory.Add(new FatigueModel.LoadEvent(w.StartedAt, load.MuscleLoads));
        }

        await RefreshTotalsAsync(progress, byWorkout.Values, now, ct);
        await db.SaveChangesAsync(ct);
        var after = Snapshot(progress, b);
        var gains = after.Stats.Where(kv => kv.Value > (before.Stats.TryGetValue(kv.Key, out var v) ? v : 0))
            .ToDictionary(kv => kv.Key, kv => kv.Value - (before.Stats.TryGetValue(kv.Key, out var v) ? v : 0));
        return new ProgressChange(before.Level, after.Level, gains, progress.FreePoints(b.Leveling));
    }

    public async Task<string?> CheckAntiCheatAsync(Workout workout, Sport sport, IReadOnlyDictionary<Guid, Exercise> exercises, CancellationToken ct = default)
    {
        var b = await settings.GetGameBalanceAsync(ct);
        var tz = workout.TimeZoneId ?? await TimeZoneAsync(workout.UserId, ct);
        var (dayStart, dayEnd) = WorkoutService.LocalDay(workout.StartedAt, tz);
        var since = workout.StartedAt.AddDays(-180);
        var others = await db.Workouts.AsNoTracking().Include(w => w.Exercises).ThenInclude(e => e.Sets)
            .Where(w => w.UserId == workout.UserId && w.Id != workout.Id && w.DeletedAt == null
                        && w.ReviewStatus != ReviewStatus.Rejected && w.StartedAt >= since && w.StartedAt < dayEnd)
            .ToListAsync(ct);
        var sameDay = others.Where(w => w.StartedAt >= dayStart).ToList();
        var history = others.Where(w => w.StartedAt < workout.StartedAt && w.ReviewStatus == ReviewStatus.Approved && w.SportId == sport.Id).ToList();
        return AntiCheat.Check(workout, sport, exercises, sameDay, history, b.AntiCheat);
    }

    public async Task<ProgressDto> AdminUpdateAsync(Guid userId, AdminProgressUpdate r, CancellationToken ct = default)
    {
        var b = await settings.GetGameBalanceAsync(ct);
        var progress = await EnsureAsync(userId, ct);
        var before = await BuildDtoAsync(progress, b, ct);

        long xpDelta = 0;
        if (r.TotalXp is { } xp)
        {
            if (xp < 0) throw new DomainException("XP must be positive", "ADMIN_PROGRESS_INVALID");
            xpDelta = xp - progress.TotalXp;
        }
        var statDelta = new Dictionary<string, double>();
        foreach (var (raw, target) in r.TrainingStats ?? new())
        {
            if (target is < 0 or > StatGrowth.MaxTrainingValue) throw new DomainException("Stat value out of range", "ADMIN_PROGRESS_INVALID");
            var code = StatMap.Code(raw);
            var current = progress.TrainingProgress.TryGetValue(code, out var p) ? p : 0;
            if (StatGrowth.FromProgress(current, b.StatGrowth).Value == target) continue;
            statDelta[code] = StatGrowth.TotalCostFor(target, b.StatGrowth) - current;
        }
        var bonusDelta = r.BonusPoints is { } bp ? Math.Max(0, bp) - progress.BonusPoints : 0;
        if (xpDelta == 0 && statDelta.Count == 0 && bonusDelta == 0) return before;

        var reason = string.IsNullOrWhiteSpace(r.Reason) ? "admin edit" : r.Reason.Trim();
        db.ProgressAdjustments.Add(ProgressAdjustment.Create(userId, xpDelta, statDelta, bonusDelta, reason, user.UserName, clock.UtcNow));
        await db.SaveChangesAsync(ct);
        var rewards = await db.WorkoutRewards.Where(x => x.UserId == userId).ToListAsync(ct);
        await RefreshTotalsAsync(progress, rewards, clock.UtcNow, ct);
        await db.SaveChangesAsync(ct);
        var after = await BuildDtoAsync(progress, b, ct);
        audit.Record(AuditActions.ProgressAdjusted, "UserProgress", userId.ToString(),
            new { before.Level, before.TotalXp, stats = before.Stats.ToDictionary(s => s.Code, s => s.Training), bonus = progress.BonusPoints - bonusDelta },
            new { after.Level, after.TotalXp, stats = after.Stats.ToDictionary(s => s.Code, s => s.Training), bonus = progress.BonusPoints, reason });
        await db.SaveChangesAsync(ct);
        return after;
    }

    public async Task ResetAsync(Guid userId, ResetMode mode, bool byAdmin, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var progress = await EnsureAsync(userId, ct);
        var before = new { progress.TotalXp, progress.TrainingProgress, progress.Allocated, progress.BonusPoints };
        progress.Reset(now);
        db.ProgressAdjustments.RemoveRange(await db.ProgressAdjustments.Where(a => a.UserId == userId).ToListAsync(ct));
        db.StatAllocations.RemoveRange(await db.StatAllocations.Where(a => a.UserId == userId).ToListAsync(ct));
        db.WorkoutRewards.RemoveRange(await db.WorkoutRewards.Where(a => a.UserId == userId).ToListAsync(ct));
        if (mode == ResetMode.Everything)
        {
            db.Workouts.RemoveRange(await db.Workouts.Include(w => w.Exercises).ThenInclude(e => e.Sets).Where(w => w.UserId == userId).ToListAsync(ct));
            db.WorkoutTemplates.RemoveRange(await db.WorkoutTemplates.Include(t => t.Items).Where(t => t.OwnerId == userId).ToListAsync(ct));
        }
        if (byAdmin) audit.Record(AuditActions.ProgressReset, "UserProgress", userId.ToString(), before, new { mode });
        await db.SaveChangesAsync(ct);
        await RebuildAsync(userId, null, ct);
    }

    // ----------------------------------------------------------------------------------------------------------

    private async Task<UserProgress> EnsureAsync(Guid userId, CancellationToken ct)
    {
        var progress = await db.UserProgress.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (progress is not null) return progress;
        await RebuildAsync(userId, null, ct);
        return await db.UserProgress.FirstAsync(p => p.UserId == userId, ct);
    }

    private async Task RefreshTotalsAsync(UserProgress progress, IEnumerable<WorkoutReward> rewards, DateTimeOffset now, CancellationToken ct)
    {
        var counted = rewards.Where(r => r.Counted).ToList();
        var adjustments = await db.ProgressAdjustments.AsNoTracking().Where(a => a.UserId == progress.UserId).ToListAsync(ct);
        var stats = new Dictionary<string, double>();
        foreach (var r in counted) stats = StatMap.Add(stats, r.StatProgress);
        foreach (var a in adjustments) stats = StatMap.Add(stats, a.StatProgress);
        progress.SetTotals(counted.Sum(r => r.Xp) + adjustments.Sum(a => a.Xp), stats, adjustments.Sum(a => a.BonusPoints), now);
    }

    private sealed record ProgressSnapshot(int Level, Dictionary<string, int> Stats);

    private static ProgressSnapshot Snapshot(UserProgress p, GameBalance b) => new(
        Leveling.FromTotalXp(p.TotalXp, b.Leveling).Level,
        StatMap.Codes.ToDictionary(c => c, c => StatGrowth.FromProgress(p.TrainingProgress.TryGetValue(c, out var v) ? v : 0, b.StatGrowth).Value));

    private async Task<List<WorkoutReward>> CountedRewardsAsync(Guid userId, UserProgress progress, CancellationToken ct) =>
        await db.WorkoutRewards.AsNoTracking().Where(r => r.UserId == userId && r.Counted).ToListAsync(ct);

    private async Task<ProgressDto> BuildDtoAsync(UserProgress p, GameBalance b, CancellationToken ct)
    {
        var level = Leveling.FromTotalXp(p.TotalXp, b.Leveling);
        var stats = StatMap.Codes.Select(code =>
        {
            var growth = StatGrowth.FromProgress(p.TrainingProgress.TryGetValue(code, out var v) ? v : 0, b.StatGrowth);
            var allocated = p.Allocated.TryGetValue(code, out var a) ? a : 0;
            var breakdown = new StatBreakdown(code, growth.Value, allocated);
            return new StatDto(code, breakdown.Total, breakdown.Training, breakdown.Allocated, breakdown.Equipment, breakdown.Title,
                breakdown.Class, breakdown.Companion, Math.Round(growth.ProgressInto, 2), Math.Round(growth.CostForNext, 2));
        }).ToList();
        var totals = stats.ToDictionary(s => s.Code, s => s.Total);

        var rewards = await db.WorkoutRewards.AsNoTracking().Where(r => r.UserId == p.UserId).ToListAsync(ct);
        var tz = await TimeZoneAsync(p.UserId, ct);
        var today = LocalDate(clock.UtcNow, tz);
        var xpToday = rewards.Where(r => r.Counted && LocalDate(r.StartedAt, tz) == today).Sum(r => r.Xp);
        var held = rewards.Where(r => r.HeldReason == HeldPending).ToList();

        // Radar comparison (H1): stat totals 30 days ago from the same ledger.
        var monthAgo = clock.UtcNow.AddDays(-30);
        var adjustments = await db.ProgressAdjustments.AsNoTracking().Where(a => a.UserId == p.UserId && a.CreatedAt < monthAgo).ToListAsync(ct);
        var allocations = await db.StatAllocations.AsNoTracking().Where(a => a.UserId == p.UserId && a.CreatedAt < monthAgo).ToListAsync(ct);
        var then = new Dictionary<string, double>();
        foreach (var r in rewards.Where(r => r.Counted && r.StartedAt < monthAgo)) then = StatMap.Add(then, r.StatProgress);
        foreach (var a in adjustments) then = StatMap.Add(then, a.StatProgress);
        var monthAgoStats = StatMap.Codes.ToDictionary(c => c, c =>
            StatGrowth.FromProgress(then.TryGetValue(c, out var v) ? v : 0, b.StatGrowth).Value
            + allocations.Sum(a => a.Points.TryGetValue(c, out var x) ? x : 0));

        return new ProgressDto(p.UserId, level.Level, level.TotalXp, level.XpIntoLevel, level.XpForNext, level.IsMax,
            p.FreePoints(b.Leveling), b.Leveling.PointsPerLevel, p.AcknowledgedLevel, xpToday, b.Leveling.DailyXpCap,
            held.Sum(r => r.Xp), held.Count, stats, monthAgoStats,
            DerivedStats.Compute(totals, level.Level, b.Derived).Select(DerivedValueDto.From).ToList(),
            StatMap.Codes.ToDictionary(c => c, c => (IReadOnlyList<StatEffectDto>)DerivedStats.EffectOfOnePoint(c, totals, level.Level, b.Derived)
                .Select(e => new StatEffectDto(e.Key, e.Delta)).ToList()),
            p.ResetAt);
    }

    private static List<StatHistoryPoint> History(string code, IReadOnlyList<WorkoutReward> rewards,
        IReadOnlyList<ProgressAdjustment> adjustments, IReadOnlyList<StatAllocation> allocations, GameBalance b, string? tz)
    {
        var events = rewards.Select(r => (Day: LocalDate(r.StartedAt, tz), Progress: r.StatProgress.TryGetValue(code, out var v) ? v : 0, Points: 0))
            .Concat(adjustments.Select(a => (Day: LocalDate(a.CreatedAt, tz), Progress: a.StatProgress.TryGetValue(code, out var v) ? v : 0, Points: 0)))
            .Concat(allocations.Select(a => (Day: LocalDate(a.CreatedAt, tz), Progress: 0.0, Points: a.Points.TryGetValue(code, out var v) ? v : 0)))
            .Where(e => e.Progress != 0 || e.Points != 0)
            .GroupBy(e => e.Day).OrderBy(g => g.Key).ToList();

        var points = new List<StatHistoryPoint>();
        double progress = 0;
        var allocated = 0;
        foreach (var g in events)
        {
            progress += g.Sum(e => e.Progress);
            allocated += g.Sum(e => e.Points);
            points.Add(new StatHistoryPoint(g.Key, StatGrowth.FromProgress(progress, b.StatGrowth).Value + allocated));
        }
        return points.Count > 120 ? points.Skip(points.Count - 120).ToList() : points;
    }

    private async Task<string?> TimeZoneAsync(Guid userId, CancellationToken ct) =>
        await db.UserSettings.AsNoTracking().Where(s => s.UserId == userId).Select(s => s.TimeZoneId).FirstOrDefaultAsync(ct);

    private async Task<(Dictionary<Guid, Sport>, Dictionary<Guid, Exercise>)> CatalogAsync(CancellationToken ct) =>
        (await db.Sports.AsNoTracking().ToDictionaryAsync(s => s.Id, ct), await db.Exercises.AsNoTracking().ToDictionaryAsync(e => e.Id, ct));

    public static DateOnly LocalDate(DateTimeOffset instant, string? timeZoneId)
    {
        var tz = TimeZoneInfo.Utc;
        if (!string.IsNullOrWhiteSpace(timeZoneId))
        {
            try { tz = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId); }
            catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException) { }
        }
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, tz).DateTime);
    }
}
