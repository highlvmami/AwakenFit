using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Application.Motivation;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Workouts;
using AwakenFit.Domain;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Motivation;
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
    Task<IReadOnlyList<PersonalRecordDto>> GetRecordsForUserAsync(Guid userId, CancellationToken ct = default);
    Task<BodyStatusDto> GetBodyAsync(CancellationToken ct = default);
    Task<RewardSummaryDto?> GetRewardAsync(Guid workoutId, CancellationToken ct = default);

    /// <summary>Recomputes rewards of the user's workouts from <paramref name="from"/> on and refreshes the totals.</summary>
    Task<ProgressChange> RebuildAsync(Guid userId, DateTimeOffset? from, CancellationToken ct = default);

    /// <summary>B7 rules for a workout about to be saved; returns a review reason or null.</summary>
    Task<string?> CheckAntiCheatAsync(Workout workout, Sport sport, IReadOnlyDictionary<Guid, Exercise> exercises, CancellationToken ct = default);

    /// <summary>Counted workouts as motivation facts, with the streak and level (quests, achievements, reports).</summary>
    Task<ActivitySnapshot> GetActivityAsync(Guid userId, CancellationToken ct = default);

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
    IAuditService audit,
    IMotivationEngine motivation,
    AwakenFit.Application.Economy.IGearService gear,
    AwakenFit.Application.Combat.ICombatBonusService combat,
    AwakenFit.Application.Feed.IFeedPublisher feed) : IProgressionService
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

    public Task<IReadOnlyList<PersonalRecordDto>> GetRecordsAsync(CancellationToken ct = default) => GetRecordsForUserAsync(user.RequireUserId(), ct);

    public async Task<IReadOnlyList<PersonalRecordDto>> GetRecordsForUserAsync(Guid uid, CancellationToken ct = default)
    {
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
        var reliefs = (await EffectsAsync(uid, null, ct)).Reliefs;
        var fatigue = FatigueModel.At(now, rewards.Select(r => new FatigueModel.LoadEvent(r.StartedAt, r.MuscleLoads)), b.Fatigue, reliefs);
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
        try
        {
            return await RebuildOnceAsync(userId, from, ct);
        }
        catch (DbUpdateException)
        {
            // A parallel request (e.g. the first screens of a new user) created the same rows first. Callers save their own
            // changes before rebuilding, so dropping ours and rebuilding from the stored state is safe.
            db.DiscardChanges();
            return await RebuildOnceAsync(userId, from, ct);
        }
    }

    private async Task<ProgressChange> RebuildOnceAsync(Guid userId, DateTimeOffset? from, CancellationToken ct)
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
        var staleRewards = rewards.Where(r => !alive.Contains(r.WorkoutId)).ToList();
        foreach (var stale in staleRewards) db.WorkoutRewards.Remove(stale);
        var byWorkout = rewards.Where(r => alive.Contains(r.WorkoutId)).ToDictionary(r => r.WorkoutId);

        var mctx = await motivation.LoadContextAsync(userId, ct);
        var mb = mctx.Balance;
        // Stage 11 — weather (I11) and camera (B2) bonuses.
        var adv = await settings.GetAdvancedTrainingAsync(ct);
        // Stage 12 — permanent prestige XP bonus (J5) and season event multipliers (F1).
        var seasonSettings = await settings.GetSeasonsAsync(ct);
        var seasonEvents = await db.SeasonEvents.AsNoTracking().Where(e => e.XpMultiplier > 1)
            .Select(e => new { e.StartsAt, e.EndsAt, e.XpMultiplier }).ToListAsync(ct);
        double SeasonXp(DateTimeOffset at) => seasonEvents.Where(e => at >= e.StartsAt && at < e.EndsAt).Aggregate(1.0, (m, e) => m * e.XpMultiplier)
            * AwakenFit.Domain.Seasons.PrestigeRules.XpMultiplier(progress.Prestiges, at, seasonSettings.Prestige.XpBonusPerPrestige);
        string? Held(Workout w) => w.ReviewStatus switch
        {
            ReviewStatus.PendingReview => HeldPending,
            ReviewStatus.Rejected => HeldRejected,
            _ => progress.ResetAt is { } reset && w.StartedAt < reset ? HeldBeforeReset : null,
        };
        string Zone(Workout w) => w.TimeZoneId ?? tz ?? "UTC";

        // Streak (spec §6) over the days with counted workouts; WIL's streak protection (§4.1) can save a missed day.
        var today = LocalDate(now, tz);
        var protect = DerivedStats.Compute(CurrentTotals(progress, b), Leveling.FromTotalXp(progress.TotalXp, b.Leveling).Level, b.Derived)
            .FirstOrDefault(d => d.Key == "streakProtect")?.Value ?? 0;
        var activeDays = workouts.Where(w => sports.ContainsKey(w.SportId) && Held(w) is null).Select(w => LocalDate(w.StartedAt, Zone(w))).ToHashSet();
        var effects = await EffectsAsync(userId, tz, ct);
        // J2 — a random event multiplies XP of workouts started inside its window.
        var events = await db.UserEvents.AsNoTracking().Where(e => e.UserId == userId).Select(e => new { e.StartsAt, e.EndsAt, e.XpMultiplier }).ToListAsync(ct);
        double EventXp(DateTimeOffset at) => events.Where(e => at >= e.StartsAt && at < e.EndsAt).Aggregate(1.0, (m, e) => m * e.XpMultiplier);
        // Rank perks: the rank held when the workout started (from the exams passed) plus the boost after an exam.
        var combatBalance = await settings.GetCombatAsync(ct);
        var passedExams = (await db.Battles.AsNoTracking().Where(x => x.UserId == userId && x.Kind == AwakenFit.Domain.Combat.BattleKinds.Exam && x.Won)
            .Select(x => new { x.SourceKey, x.CreatedAt }).ToListAsync(ct)).Select(x => (x.SourceKey, x.CreatedAt)).ToList();
        double RankMul(string kind, DateTimeOffset at) => AwakenFit.Domain.Combat.RankPerkRules.Multiplier(combatBalance.RankPerks, passedExams, at, kind,
            combatBalance.RankBoostFactor, combatBalance.RankBoostHours);
        var streak = StreakCalculator.Compute(activeDays, WithShields(mctx.RestDays, effects, activeDays, today), today, _ => protect / 100, userId);

        var loadHistory = new List<FatigueModel.LoadEvent>();
        var bests = new Dictionary<string, RecordValue>();
        var dailyXp = new Dictionary<DateOnly, long>();
        var facts = new List<ActivityFact>();
        DateOnly? lastCountedDay = null;

        foreach (var w in workouts)
        {
            if (!sports.TryGetValue(w.SportId, out var sport)) continue;
            var load = TrainingLoad.Compute(w, sport, exercises, b);
            var local = LocalTime.Local(w.StartedAt, Zone(w));
            var day = DateOnly.FromDateTime(local);
            var held = Held(w);
            var counted = held is null;
            var values = PersonalRecords.Extract(w, sport, exercises);
            byWorkout.TryGetValue(w.Id, out var reward);

            var frozen = from is { } f && w.StartedAt < f && reward is not null;
            if (!frozen)
            {
                var earlierToday = dailyXp.TryGetValue(day, out var x) ? x : 0;
                var firstToday = !dailyXp.ContainsKey(day);
                var afterRest = lastCountedDay is { } last && earlierToday == 0
                    && day.DayNumber - last.DayNumber >= 2 && day.DayNumber - last.DayNumber <= b.Bonuses.RecoveryMaxGapDays;
                var hits = counted ? PersonalRecords.Detect(bests, values) : [];
                var streakLength = streak.LengthOn.TryGetValue(day, out var len) ? len : 1;
                var sleep = StatusEffects.FromSleep(mctx.Sleep.TryGetValue(day, out var h) ? h : null, now, mb.Effects);
                var timeOfDay = local.Hour < mb.TimeOfDay.DawnHour || local.Hour >= mb.TimeOfDay.NightHour;
                var weather = w.WeatherBonusKey is { } wk && sport.IsOutdoor ? adv.Weather.Bonuses.FirstOrDefault(x => x.Key == wk) : null;
                var verified = w.Exercises.Where(e => e.CameraVerified && exercises.TryGetValue(e.ExerciseId, out var exDef)
                    && adv.Camera.Exercises.Contains(exDef.Key)).Select(e => e.ExerciseId).ToHashSet();
                var ctx = new RewardContext(FatigueModel.At(w.StartedAt, loadHistory, b.Fatigue, effects.Reliefs), earlierToday, afterRest, hits.Count)
                {
                    StreakMultiplier = StreakCalculator.XpMultiplier(streakLength, mb.Streak),
                    // J3 sleep effect × J4 XP potions active when the workout started.
                    EffectMultiplier = (sleep?.XpMultiplier ?? 1) * effects.XpAt(w.StartedAt) * EventXp(w.StartedAt) * SeasonXp(w.StartedAt) * RankMul("xp", w.StartedAt),
                    GoldMultiplier = RankMul("gold", w.StartedAt),
                    TimeOfDayXp = timeOfDay ? mb.TimeOfDay.BonusXp : 0,
                    TimeOfDayWil = timeOfDay ? mb.TimeOfDay.WilProgress : 0,
                    StreakWil = counted && firstToday && streakLength >= 2 ? mb.Streak.WilPerDay : 0,
                    WeatherXp = weather?.BonusXp ?? 0,
                    WeatherStats = weather?.Stats,
                    VerifiedExercises = verified,
                    VerifiedBonus = adv.Camera.VerifiedBonus,
                    VerifiedWil = adv.Camera.VerifiedWil,
                };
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
                facts.Add(Fact(w, sport, exercises, reward, local, day));
            }
            if (w.ReviewStatus != ReviewStatus.Rejected) loadHistory.Add(new FatigueModel.LoadEvent(w.StartedAt, load.MuscleLoads));
        }

        // Stage 4: quests, achievements, chains, combos, goals and streak milestones (spec §6) join the ledger as grants.
        var adjustments = await db.ProgressAdjustments.AsNoTracking().Where(a => a.UserId == userId).ToListAsync(ct);
        var baseXp = byWorkout.Values.Where(r => r.Counted).Sum(r => r.Xp) + adjustments.Sum(a => a.Xp);
        var earned = new List<EarnedDto>();
        var grants = await motivation.EvaluateAsync(new MotivationInput(userId, tz, now, facts, streak, baseXp, b.Leveling), earned, ct);

        await RefreshTotalsAsync(progress, byWorkout.Values, grants, now, ct);
        await db.SaveChangesAsync(ct);
        var after = Snapshot(progress, b);
        await PublishFeedAsync(userId, workouts, sports, byWorkout, staleRewards.Select(r => r.WorkoutId), before.Level, after.Level, earned, now, ct);
        var gains = after.Stats.Where(kv => kv.Value > (before.Stats.TryGetValue(kv.Key, out var v) ? v : 0))
            .ToDictionary(kv => kv.Key, kv => kv.Value - (before.Stats.TryGetValue(kv.Key, out var v) ? v : 0));
        return new ProgressChange(before.Level, after.Level, gains, progress.FreePoints(b.Leveling), earned);
    }

    /// <summary>
    /// D6 — feed items for new workouts, records, level-ups and achievements. Only recent workouts are posted, so the first
    /// rebuild of an old account does not flood friends' feeds; ref keys keep it idempotent across rebuilds.
    /// </summary>
    private async Task PublishFeedAsync(Guid userId, IReadOnlyList<Workout> workouts, IReadOnlyDictionary<Guid, Sport> sports,
        IReadOnlyDictionary<Guid, WorkoutReward> rewards, IEnumerable<Guid> deleted, int levelBefore, int levelAfter, IReadOnlyList<EarnedDto> earned,
        DateTimeOffset now, CancellationToken ct)
    {
        await feed.RetractAsync(userId, deleted.SelectMany(id => new[] { $"workout:{id}", $"record:{id}" }), ct);
        var recent = now.AddDays(-2);
        foreach (var w in workouts.Where(w => w.CreatedAt >= recent))
        {
            if (!rewards.TryGetValue(w.Id, out var r) || !r.Counted || !sports.TryGetValue(w.SportId, out var sport)) continue;
            var data = new Dictionary<string, string>
            {
                ["sport"] = sport.Key, ["sportTr"] = sport.Name.Tr, ["sportEn"] = sport.Name.En ?? sport.Name.Tr, ["icon"] = sport.Icon,
                ["minutes"] = (w.DurationSeconds / 60).ToString(), ["xp"] = r.Xp.ToString(),
            };
            if (w.DistanceMeters is { } m && m > 0) data["km"] = Math.Round(m / 1000, 2).ToString(System.Globalization.CultureInfo.InvariantCulture);
            await feed.PublishAsync(userId, AwakenFit.Domain.Social.FeedKinds.Workout, $"workout:{w.Id}", data, w.StartedAt, w.Id, ct);
            if (r.Records.Count > 0)
            {
                var first = r.Records[0];
                await feed.PublishAsync(userId, AwakenFit.Domain.Social.FeedKinds.Record, $"record:{w.Id}", new Dictionary<string, string>
                {
                    ["count"] = r.Records.Count.ToString(), ["kind"] = first.Kind, ["type"] = first.Type, ["sourceId"] = first.SourceId.ToString(),
                    ["value"] = first.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                }, w.StartedAt.AddSeconds(1), w.Id, ct);
            }
        }
        if (levelAfter > levelBefore)
            await feed.PublishAsync(userId, AwakenFit.Domain.Social.FeedKinds.LevelUp, $"level:{levelAfter}",
                new Dictionary<string, string> { ["level"] = levelAfter.ToString() }, now, null, ct);
        foreach (var e in earned.Where(e => e.Kind is GrantKinds.Achievement or GrantKinds.Hidden or GrantKinds.Chain))
            await feed.PublishAsync(userId, AwakenFit.Domain.Social.FeedKinds.Achievement, $"{e.Kind}:{e.Name.Tr}:{e.Detail}", new Dictionary<string, string>
            {
                ["kind"] = e.Kind, ["nameTr"] = e.Name.Tr, ["nameEn"] = e.Name.En ?? e.Name.Tr, ["icon"] = e.Icon, ["detail"] = e.Detail ?? "",
            }, now, null, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<ActivitySnapshot> GetActivityAsync(Guid userId, CancellationToken ct = default)
    {
        var progress = await EnsureAsync(userId, ct);
        var b = await settings.GetGameBalanceAsync(ct);
        var tz = await TimeZoneAsync(userId, ct);
        var (sports, exercises) = await CatalogAsync(ct);
        var rewards = await db.WorkoutRewards.AsNoTracking().Where(r => r.UserId == userId && r.Counted).ToDictionaryAsync(r => r.WorkoutId, ct);
        var ids = rewards.Keys.ToList();
        var workouts = await db.Workouts.AsNoTracking().Include(w => w.Exercises).ThenInclude(e => e.Sets)
            .Where(w => w.UserId == userId && w.DeletedAt == null && ids.Contains(w.Id)).OrderBy(w => w.StartedAt).ToListAsync(ct);
        var facts = new List<ActivityFact>();
        foreach (var w in workouts)
        {
            if (!sports.TryGetValue(w.SportId, out var sport)) continue;
            var local = LocalTime.Local(w.StartedAt, w.TimeZoneId ?? tz ?? "UTC");
            facts.Add(Fact(w, sport, exercises, rewards[w.Id], local, DateOnly.FromDateTime(local)));
        }
        var mctx = await motivation.LoadContextAsync(userId, ct);
        var level = Leveling.FromTotalXp(progress.TotalXp, b.Leveling).Level;
        var protect = DerivedStats.Compute(CurrentTotals(progress, b), level, b.Derived).FirstOrDefault(d => d.Key == "streakProtect")?.Value ?? 0;
        var today = LocalDate(clock.UtcNow, tz);
        var days = facts.Select(f => f.Day).ToHashSet();
        var streak = StreakCalculator.Compute(days, WithShields(mctx.RestDays, await EffectsAsync(userId, tz, ct), days, today), today,
            _ => protect / 100, userId);
        return new ActivitySnapshot(facts, streak, level, tz, today, protect, progress.Gold, progress.Diamonds, rewards.Values.ToList());
    }

    private static ActivityFact Fact(Workout w, Sport sport, IReadOnlyDictionary<Guid, Exercise> exercises, WorkoutReward reward, DateTime local, DateOnly day)
    {
        var list = new List<ExerciseFact>();
        foreach (var g in w.Exercises.GroupBy(e => e.ExerciseId))
        {
            var sets = g.SelectMany(e => e.Sets).Where(s => !s.IsWarmup).ToList();
            var muscles = exercises.TryGetValue(g.Key, out var ex) ? ex.PrimaryMuscles : [];
            list.Add(new ExerciseFact(g.Key, muscles, sets.Sum(s => s.Reps ?? 0), sets.Count,
                Math.Round(sets.Sum(s => (s.WeightKg ?? 0) * (s.Reps ?? 0)), 1),
                sets.Select(s => s.Reps ?? 0).DefaultIfEmpty(0).Max(), sets.Select(s => s.WeightKg ?? 0).DefaultIfEmpty(0).Max()));
        }
        var setDistance = w.Exercises.SelectMany(e => e.Sets).Where(s => !s.IsWarmup).Sum(s => s.DistanceMeters ?? 0);
        var distanceKm = Math.Round(((w.DistanceMeters ?? 0) + setDistance) / 1000, 2);
        var rpes = w.Exercises.SelectMany(e => e.Sets).Where(s => s.Rpe is not null).Select(s => (double)s.Rpe!.Value).ToList();
        double? rpe = w.Rpe is { } wr ? wr : rpes.Count > 0 ? rpes.Average() : null;
        return new ActivityFact(w.Id, w.StartedAt, day, local.Hour, sport.Id, sport.Category, sport.Muscles, Math.Round(w.DurationSeconds / 60.0, 1),
            distanceKm, w.WarmupDone, w.CooldownDone, reward.Xp, reward.Records.Count, rpe, list);
    }

    private static Dictionary<string, int> CurrentTotals(UserProgress p, GameBalance b) => StatMap.Codes.ToDictionary(c => c, c =>
        StatGrowth.FromProgress(p.TrainingProgress.TryGetValue(c, out var v) ? v : 0, b.StatGrowth).Value + (p.Allocated.TryGetValue(c, out var a) ? a : 0));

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
        await RefreshTotalsAsync(progress, rewards, null, clock.UtcNow, ct);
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
        // Stage 4 game progress: quests, achievements, goals, bonuses and currencies.
        db.RewardGrants.RemoveRange(await db.RewardGrants.Where(a => a.UserId == userId).ToListAsync(ct));
        db.UserQuests.RemoveRange(await db.UserQuests.Where(a => a.UserId == userId).ToListAsync(ct));
        db.UserGoals.RemoveRange(await db.UserGoals.Where(a => a.UserId == userId).ToListAsync(ct));
        (await db.UserMotivations.FirstOrDefaultAsync(m => m.UserId == userId, ct))?.Reset(now);
        // Stage 6: the character is part of game progress (spec §2), so it goes back to the default look.
        db.UserCharacters.RemoveRange(await db.UserCharacters.Where(c => c.UserId == userId).ToListAsync(ct));
        // Stage 7: inventory, worn gear, potions and the wallet history.
        db.InventoryItems.RemoveRange(await db.InventoryItems.Where(i => i.UserId == userId).ToListAsync(ct));
        db.UserLoadouts.RemoveRange(await db.UserLoadouts.Where(l => l.UserId == userId).ToListAsync(ct));
        db.ActiveEffects.RemoveRange(await db.ActiveEffects.Where(e => e.UserId == userId).ToListAsync(ct));
        db.WalletTransactions.RemoveRange(await db.WalletTransactions.Where(t => t.UserId == userId).ToListAsync(ct));
        db.ItemDeliveries.RemoveRange(await db.ItemDeliveries.Where(d => d.UserId == userId).ToListAsync(ct));
        // Stage 8: rank, class, skills, title, battles, codex and events.
        db.UserCombats.RemoveRange(await db.UserCombats.Where(c => c.UserId == userId).ToListAsync(ct));
        db.Battles.RemoveRange(await db.Battles.Where(c => c.UserId == userId).ToListAsync(ct));
        db.CodexEntries.RemoveRange(await db.CodexEntries.Where(c => c.UserId == userId).ToListAsync(ct));
        db.UserEvents.RemoveRange(await db.UserEvents.Where(c => c.UserId == userId).ToListAsync(ct));
        // Stage 9 — feed items describe the old progress; reactions on them go too.
        var feedIds = await db.FeedEvents.Where(e => e.UserId == userId).Select(e => e.Id).ToListAsync(ct);
        db.FeedReactions.RemoveRange(await db.FeedReactions.Where(r => feedIds.Contains(r.EventId)).ToListAsync(ct));
        db.FeedEvents.RemoveRange(await db.FeedEvents.Where(e => e.UserId == userId).ToListAsync(ct));
        // Stage 10 — the PvP rating and the user's own duels (their replays were removed with the battles). Guild membership
        // stays (it is social, like friends); guild and raid contributions follow the ledger again from now on.
        db.PvpProfiles.RemoveRange(await db.PvpProfiles.Where(p => p.UserId == userId).ToListAsync(ct));
        db.PvpMatches.RemoveRange(await db.PvpMatches.Where(m => m.AttackerId == userId).ToListAsync(ct));
        if (mode == ResetMode.Everything)
        {
            // "Everything" also drops friends, blocks and notifications (the account itself stays). Conversations stay: they
            // belong to the other side too.
            db.Friendships.RemoveRange(await db.Friendships.Where(f => f.RequesterId == userId || f.AddresseeId == userId).ToListAsync(ct));
            db.UserBlocks.RemoveRange(await db.UserBlocks.Where(b => b.BlockerId == userId).ToListAsync(ct));
            db.FeedReactions.RemoveRange(await db.FeedReactions.Where(r => r.UserId == userId).ToListAsync(ct));
            db.Notifications.RemoveRange(await db.Notifications.Where(n => n.UserId == userId).ToListAsync(ct));
            db.RestDays.RemoveRange(await db.RestDays.Where(a => a.UserId == userId).ToListAsync(ct));
            db.SleepLogs.RemoveRange(await db.SleepLogs.Where(a => a.UserId == userId).ToListAsync(ct));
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

    private async Task RefreshTotalsAsync(UserProgress progress, IEnumerable<WorkoutReward> rewards, IReadOnlyList<RewardGrant>? grants,
        DateTimeOffset now, CancellationToken ct)
    {
        var counted = rewards.Where(r => r.Counted).ToList();
        var adjustments = await db.ProgressAdjustments.AsNoTracking().Where(a => a.UserId == progress.UserId).ToListAsync(ct);
        grants ??= await db.RewardGrants.AsNoTracking().Where(g => g.UserId == progress.UserId).ToListAsync(ct);
        var stats = new Dictionary<string, double>();
        foreach (var r in counted) stats = StatMap.Add(stats, r.StatProgress);
        foreach (var a in adjustments) stats = StatMap.Add(stats, a.StatProgress);
        foreach (var g in grants) stats = StatMap.Add(stats, g.StatProgress);
        // J5 — XP set aside by prestiges does not count towards the current level.
        progress.SetTotals(counted.Sum(r => r.Xp) + adjustments.Sum(a => a.Xp) + grants.Sum(g => g.Xp) - progress.PrestigeXp, stats,
            adjustments.Sum(a => a.BonusPoints) + grants.Sum(g => g.BonusPoints), now);
        // E1 — wallet = reward grants + workout gold + market, chest, enhancement and admin transactions.
        var wallet = await db.WalletTransactions.AsNoTracking().Where(t => t.UserId == progress.UserId)
            .GroupBy(t => t.UserId).Select(g => new { Gold = g.Sum(t => t.Gold), Diamonds = g.Sum(t => t.Diamonds) }).FirstOrDefaultAsync(ct);
        progress.SetWallet(grants.Sum(g => g.Gold) + counted.Sum(r => r.Gold) + (wallet?.Gold ?? 0),
            grants.Sum(g => g.Diamonds) + (wallet?.Diamonds ?? 0));
        await gear.DeliverAsync(progress.UserId, grants, progress.TotalXp, ct);
    }

    /// <summary>J4 — potion and shield windows from the user's used consumables.</summary>
    private sealed record EffectWindows(
        IReadOnlyList<(DateTimeOffset From, DateTimeOffset Until, double Multiplier)> XpBoosts,
        IReadOnlyList<FatigueModel.Relief> Reliefs,
        IReadOnlyList<(DateOnly From, DateOnly Until)> Shields)
    {
        public double XpAt(DateTimeOffset at) => XpBoosts.Where(x => at >= x.From && at < x.Until).Aggregate(1.0, (m, x) => m * x.Multiplier);
    }

    private async Task<EffectWindows> EffectsAsync(Guid userId, string? tz, CancellationToken ct)
    {
        var rows = await db.ActiveEffects.AsNoTracking().Where(e => e.UserId == userId).ToListAsync(ct);
        return new EffectWindows(
            rows.Where(e => e.Type == AwakenFit.Domain.Economy.EffectType.XpBoost).Select(e => (e.StartsAt, e.EndsAt, e.Amount)).ToList(),
            rows.Where(e => e.Type == AwakenFit.Domain.Economy.EffectType.FatigueRelief).Select(e => new FatigueModel.Relief(e.StartsAt, e.Amount)).ToList(),
            // A shield also covers the day before it was used, so "I missed yesterday" can still be saved.
            rows.Where(e => e.Type == AwakenFit.Domain.Economy.EffectType.StreakShield)
                .Select(e => (LocalDate(e.StartsAt, tz).AddDays(-1), LocalDate(e.EndsAt, tz))).ToList());
    }

    private static HashSet<DateOnly> WithShields(IReadOnlySet<DateOnly> rest, EffectWindows effects, IReadOnlySet<DateOnly> active, DateOnly today)
    {
        var all = rest.ToHashSet();
        all.UnionWith(AwakenFit.Domain.Economy.Shields.ProtectedDays(effects.Shields, active, rest, today));
        return all;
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
        // J3 — an open Penalty Dungeon (A2) lowers stats until it is cleared.
        var mb = await settings.GetMotivationBalanceAsync(ct);
        var penalized = await db.UserQuests.AnyAsync(q => q.UserId == p.UserId && q.Kind == UserQuestKind.Penalty && !q.Closed
                                                          && q.Status == QuestStatus.Active, ct);
        var statMultiplier = penalized ? mb.Penalty.StatMultiplier : 1;
        var gearState = await gear.ReadAsync(p.UserId, p.TotalXp, ct);
        var g = gearState.Totals;
        // Stage 8 — class, passive skills (A6/A7) and the active title (A9).
        var cb = await combat.ReadAsync(p.UserId, ct);
        var bonuses = new Dictionary<string, double>(g.Bonuses);
        foreach (var (k, v) in cb.Bonuses) bonuses[k] = Math.Round((bonuses.TryGetValue(k, out var x) ? x : 0) + v, 2);
        var stats = StatMap.Codes.Select(code =>
        {
            var growth = StatGrowth.FromProgress(p.TrainingProgress.TryGetValue(code, out var v) ? v : 0, b.StatGrowth);
            var allocated = p.Allocated.TryGetValue(code, out var a) ? a : 0;
            var breakdown = new StatBreakdown(code, growth.Value, allocated,
                Equipment: g.EquipmentStats.TryGetValue(code, out var e) ? e : 0,
                Title: cb.TitleStats.TryGetValue(code, out var t) ? t : 0,
                Class: cb.ClassStats.TryGetValue(code, out var k) ? k : 0,
                Companion: g.CompanionStats.TryGetValue(code, out var c) ? c : 0).WithMultiplier(statMultiplier);
            return new StatDto(code, breakdown.Total, breakdown.Training, breakdown.Allocated, breakdown.Equipment, breakdown.Title,
                breakdown.Class, breakdown.Companion, Math.Round(growth.ProgressInto, 2), Math.Round(growth.CostForNext, 2), breakdown.Effects);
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
            DerivedStats.Compute(totals, level.Level, b.Derived, bonuses).Select(DerivedValueDto.From).ToList(),
            StatMap.Codes.ToDictionary(c => c, c => (IReadOnlyList<StatEffectDto>)DerivedStats.EffectOfOnePoint(c, totals, level.Level, b.Derived, bonuses)
                .Select(e => new StatEffectDto(e.Key, e.Delta)).ToList()),
            p.ResetAt, p.Gold, p.Diamonds, statMultiplier, p.PrestigeLevel, p.LifetimeXp);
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
