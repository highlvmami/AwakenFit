using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Application.Progression;
using AwakenFit.Application.Settings;
using AwakenFit.Domain;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Progression;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Motivation;

public interface IMotivationService
{
    Task<TodayDto> GetTodayAsync(CancellationToken ct = default);
    Task<ClaimBonusResult> ClaimBonusAsync(CancellationToken ct = default);
    Task<TodayDto> DeclareRestDayAsync(CancellationToken ct = default);
    Task<TodayDto> LogSleepAsync(SleepRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<AchievementDto>> GetAchievementsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ChainDto>> GetChainsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<GoalDto>> GetGoalsAsync(CancellationToken ct = default);
    Task<GoalDto> CreateGoalAsync(CreateGoalRequest request, CancellationToken ct = default);
    Task CancelGoalAsync(Guid id, CancellationToken ct = default);
    Task<WeeklyReportDto> GetWeeklyReportAsync(DateOnly? weekStart, CancellationToken ct = default);
    Task<CalendarDto> GetCalendarAsync(int days, CancellationToken ct = default);

    Task<AdminMotivationDto> AdminGetAsync(Guid userId, CancellationToken ct = default);
    Task<AdminMotivationDto> AdminClearPenaltyAsync(Guid userId, CancellationToken ct = default);
    Task<AdminMotivationDto> AdminRerollAsync(Guid userId, CancellationToken ct = default);
    Task<AdminMotivationDto> AdminGrantAsync(Guid userId, AdminGrantRequest request, CancellationToken ct = default);
    Task<AdminMotivationDto> AdminSetDifficultyAsync(Guid userId, AdminDifficultyRequest request, CancellationToken ct = default);
}

/// <summary>Stage 4 user and admin endpoints (spec §6). All rewards go through the progression ledger.</summary>
public sealed class MotivationService(
    IAppDbContext db,
    ICurrentUser user,
    IClock clock,
    ISystemSettingsService settings,
    IContentService content,
    IProgressionService progression,
    IAuditService audit) : IMotivationService
{
    public async Task<TodayDto> GetTodayAsync(CancellationToken ct = default) => await TodayAsync(user.RequireUserId(), ct);

    public async Task<ClaimBonusResult> ClaimBonusAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        await TodayAsync(uid, ct);
        var b = await settings.GetMotivationBalanceAsync(ct);
        var tz = await TimeZoneAsync(uid, ct);
        var now = clock.UtcNow;
        var today = LocalTime.Date(now, tz);
        var state = await db.UserMotivations.FirstAsync(m => m.UserId == uid, ct);
        var day = DailyBonusRules.NextCalendarDay(state.LastBonusDay, state.BonusCalendarDay, today, b.DailyBonus.Calendar.Count);
        state.ClaimBonus(today, day, now);
        var reward = b.DailyBonus.Calendar[day - 1];
        db.RewardGrants.Add(RewardGrant.Create(uid, GrantKinds.DailyBonus, null, today.ToString("yyyy-MM-dd"), reward, today, now));
        await db.SaveChangesAsync(ct);
        await progression.RebuildAsync(uid, now, ct);
        return new ClaimBonusResult(day, reward, await TodayAsync(uid, ct));
    }

    public async Task<TodayDto> DeclareRestDayAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var b = await settings.GetMotivationBalanceAsync(ct);
        var tz = await TimeZoneAsync(uid, ct);
        var now = clock.UtcNow;
        var today = LocalTime.Date(now, tz);
        var week = LocalTime.WeekStart(today);
        var used = await db.RestDays.Where(r => r.UserId == uid && r.Day >= week && r.Day <= week.AddDays(6)).Select(r => r.Day).ToListAsync(ct);
        if (used.Contains(today)) throw new DomainException("Today is already a rest day", "REST_DAY_EXISTS");
        if (used.Count >= b.Streak.RestDaysPerWeek) throw new DomainException("No rest days left this week", "REST_DAY_LIMIT");
        db.RestDays.Add(RestDay.Create(uid, today, now));
        await db.SaveChangesAsync(ct);
        await progression.RebuildAsync(uid, now, ct);
        return await TodayAsync(uid, ct);
    }

    public async Task<TodayDto> LogSleepAsync(SleepRequest request, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var tz = await TimeZoneAsync(uid, ct);
        var now = clock.UtcNow;
        var today = LocalTime.Date(now, tz);
        var row = await db.SleepLogs.FirstOrDefaultAsync(s => s.UserId == uid && s.Day == today, ct);
        if (row is null) db.SleepLogs.Add(SleepLog.Create(uid, today, request.Hours, now));
        else row.Update(request.Hours);
        await db.SaveChangesAsync(ct);
        // J3: the sleep buff/debuff applies to today's workouts, so today's rewards are recomputed.
        await progression.RebuildAsync(uid, LocalTime.DayEnd(today.AddDays(-1), tz), ct);
        return await TodayAsync(uid, ct);
    }

    public async Task<IReadOnlyList<AchievementDto>> GetAchievementsAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var activity = await progression.GetActivityAsync(uid, ct);
        var b = await settings.GetMotivationBalanceAsync(ct);
        var snapshot = await SnapshotAsync(uid, activity, ct);
        var grants = await db.RewardGrants.AsNoTracking().Where(g => g.UserId == uid && g.Kind == GrantKinds.Achievement).ToListAsync(ct);
        var list = new List<AchievementDto>();
        foreach (var a in await content.ActiveAsync<AchievementSpec>(ContentTypes.Achievement, ct))
        {
            var value = MetricEvaluator.Evaluate(a.Spec.Metric, a.Spec.Filter, activity.Facts, snapshot, b.TimeOfDay.DawnHour, b.TimeOfDay.NightHour);
            var tiers = a.Spec.Tiers.Select(t =>
            {
                var g = grants.FirstOrDefault(x => x.SourceId == a.Id && x.Key == t.Tier.ToString());
                return new AchievementTierDto(t.Tier.ToString(), t.Threshold, t.Reward, g is not null, g?.GrantedAt);
            }).ToList();
            var masked = a.Spec.Secret && !tiers.Any(t => t.Unlocked);
            list.Add(new AchievementDto(a.Id, a.Key, masked ? new LocalizedText("???") : a.Spec.Name, masked ? new LocalizedText("") : a.Spec.Description,
                masked ? "❔" : a.Spec.Icon, a.Spec.Category, a.Spec.Metric, a.Spec.Filter, masked ? 0 : value, a.Spec.Secret, tiers));
        }
        return list;
    }

    public async Task<IReadOnlyList<ChainDto>> GetChainsAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var activity = await progression.GetActivityAsync(uid, ct);
        var b = await settings.GetMotivationBalanceAsync(ct);
        var locks = await content.ActiveAsync<LockSpec>(ContentTypes.Lock, ct);
        var featureLocked = !Locks.IsUnlocked(locks, LockedFeatures.Chains, activity.Level);
        var grants = await db.RewardGrants.AsNoTracking().Where(g => g.UserId == uid && g.Kind == GrantKinds.Chain).ToListAsync(ct);
        var list = new List<ChainDto>();
        foreach (var c in await content.ActiveAsync<ChainSpec>(ContentTypes.Chain, ct))
        {
            var steps = c.Spec.Steps.Select((s, i) => new ChainStepDto(s.Name, s.Metric, s.Filter, s.Target,
                MetricEvaluator.Evaluate(s.Metric, s.Filter, activity.Facts, null, b.TimeOfDay.DawnHour, b.TimeOfDay.NightHour), s.Reward,
                grants.Any(g => g.SourceId == c.Id && g.Key == i.ToString()))).ToList();
            var current = steps.FindIndex(s => !s.Done);
            list.Add(new ChainDto(c.Id, c.Key, c.Spec.Name, c.Spec.Description, c.Spec.Icon, c.Spec.MinLevel,
                featureLocked || activity.Level < c.Spec.MinLevel, current < 0 ? steps.Count : current, steps));
        }
        return list;
    }

    public async Task<IReadOnlyList<GoalDto>> GetGoalsAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var goals = await db.UserGoals.AsNoTracking().Where(g => g.UserId == uid).OrderByDescending(g => g.CreatedAt).Take(50).ToListAsync(ct);
        return goals.Select(GoalDto.From).ToList();
    }

    public async Task<GoalDto> CreateGoalAsync(CreateGoalRequest request, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var b = await settings.GetMotivationBalanceAsync(ct);
        var activity = await progression.GetActivityAsync(uid, ct);
        var locks = await content.ActiveAsync<LockSpec>(ContentTypes.Lock, ct);
        if (!Locks.IsUnlocked(locks, LockedFeatures.Goals, activity.Level)) throw new DomainException("Goals are locked", "FEATURE_LOCKED");
        var active = await db.UserGoals.CountAsync(g => g.UserId == uid && g.Status == GoalStatus.Active, ct);
        if (active >= b.Goals.MaxActive) throw new DomainException("Too many active goals", "GOAL_LIMIT");
        var filter = request.Filter ?? new MetricFilter();
        if (filter.Muscle is not null) MuscleGroups.Validate([filter.Muscle]);
        var goal = UserGoal.Create(uid, request.Title, request.Metric, filter, request.Target, activity.Today, request.Deadline, b.Goals, clock.UtcNow);
        db.UserGoals.Add(goal);
        await db.SaveChangesAsync(ct);
        await progression.RebuildAsync(uid, clock.UtcNow, ct);
        return GoalDto.From(await db.UserGoals.AsNoTracking().FirstAsync(g => g.Id == goal.Id, ct));
    }

    public async Task CancelGoalAsync(Guid id, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var goal = await db.UserGoals.FirstOrDefaultAsync(g => g.Id == id && g.UserId == uid, ct) ?? throw new NotFoundException();
        goal.Cancel();
        var today = LocalTime.Date(clock.UtcNow, await TimeZoneAsync(uid, ct));
        // Its helper quest for today goes too (unless already completed).
        db.UserQuests.RemoveRange(await db.UserQuests.Where(q => q.GoalId == id && q.PeriodStart == today && q.Status != QuestStatus.Completed).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
    }

    public async Task<WeeklyReportDto> GetWeeklyReportAsync(DateOnly? weekStart, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var activity = await progression.GetActivityAsync(uid, ct);
        var game = await settings.GetGameBalanceAsync(ct);
        var start = LocalTime.WeekStart(weekStart ?? activity.Today);
        var end = start.AddDays(6);
        var prevStart = start.AddDays(-7);

        var quests = await db.UserQuests.AsNoTracking()
            .Where(q => q.UserId == uid && q.Status == QuestStatus.Completed && q.PeriodStart >= prevStart && q.PeriodStart <= end)
            .Select(q => q.PeriodStart).ToListAsync(ct);
        WeekNumbers Numbers(DateOnly from, DateOnly to)
        {
            var f = activity.Facts.Where(x => x.Day >= from && x.Day <= to).ToList();
            return new WeekNumbers(f.Count, Math.Round(f.Sum(x => x.Minutes)), Math.Round(f.Sum(x => x.Exercises.Sum(e => e.VolumeKg))),
                Math.Round(f.Sum(x => x.DistanceKm), 1), f.Sum(x => x.Xp), f.Select(x => x.Day).Distinct().Count(),
                quests.Count(d => d >= from && d <= to));
        }

        // Stat points gained: stat value from the ledger at the end of the week minus at its start.
        var grants = await db.RewardGrants.AsNoTracking().Where(g => g.UserId == uid).ToListAsync(ct);
        var allocations = await db.StatAllocations.AsNoTracking().Where(a => a.UserId == uid).ToListAsync(ct);
        var tz = activity.TimeZone;
        Dictionary<string, int> ValuesAt(DateOnly before)
        {
            var progress = new Dictionary<string, double>();
            foreach (var r in activity.Rewards.Where(r => LocalTime.Date(r.StartedAt, tz) < before)) progress = StatMap.Add(progress, r.StatProgress);
            foreach (var g in grants.Where(g => g.Day < before)) progress = StatMap.Add(progress, g.StatProgress);
            return StatMap.Codes.ToDictionary(c => c, c => StatGrowth.FromProgress(progress.TryGetValue(c, out var v) ? v : 0, game.StatGrowth).Value
                + allocations.Where(a => LocalTime.Date(a.CreatedAt, tz) < before).Sum(a => a.Points.TryGetValue(c, out var p) ? p : 0));
        }
        var atStart = ValuesAt(start);
        var atEnd = ValuesAt(end.AddDays(1));
        var gains = StatMap.Codes.Where(c => atEnd[c] > atStart[c]).ToDictionary(c => c, c => atEnd[c] - atStart[c]);

        var weekRewards = activity.Rewards.Where(r => LocalTime.Date(r.StartedAt, tz) is var d && d >= start && d <= end).ToList();
        var topMuscle = weekRewards.SelectMany(r => r.MuscleLoads).GroupBy(kv => kv.Key)
            .OrderByDescending(g => g.Sum(kv => kv.Value)).Select(g => g.Key).FirstOrDefault();
        var weekFacts = activity.Facts.Where(x => x.Day >= start && x.Day <= end).ToList();
        var streakAtEnd = activity.Streak.LengthOn.Where(kv => kv.Key <= end).OrderByDescending(kv => kv.Key).Select(kv => kv.Value).FirstOrDefault();
        return new WeeklyReportDto(start, end, Numbers(start, end), Numbers(prevStart, start.AddDays(-1)), gains, topMuscle,
            weekFacts.GroupBy(f => f.SportId).ToDictionary(g => g.Key, g => g.Count()), streakAtEnd, weekFacts.Sum(f => f.Records));
    }

    public async Task<CalendarDto> GetCalendarAsync(int days, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var activity = await progression.GetActivityAsync(uid, ct);
        days = Math.Clamp(days, 7, 371);
        var from = activity.Today.AddDays(-(days - 1));
        var list = activity.Facts.Where(f => f.Day >= from).GroupBy(f => f.Day).OrderBy(g => g.Key).Select(g =>
        {
            var minutes = g.Sum(f => f.Minutes);
            var level = minutes >= 90 ? 4 : minutes >= 60 ? 3 : minutes >= 30 ? 2 : 1;
            return new CalendarDayDto(g.Key, g.Count(), Math.Round(minutes), g.Sum(f => f.Xp), level);
        }).ToList();
        var rest = await db.RestDays.AsNoTracking().Where(r => r.UserId == uid && r.Day >= from).Select(r => r.Day).ToListAsync(ct);
        return new CalendarDto(from, activity.Today, list, rest);
    }

    // ---------------------------------------------------------------------------------------------------- admin

    public async Task<AdminMotivationDto> AdminGetAsync(Guid userId, CancellationToken ct = default)
    {
        var state = await db.UserMotivations.AsNoTracking().FirstOrDefaultAsync(m => m.UserId == userId, ct);
        var activity = await progression.GetActivityAsync(userId, ct);
        var quests = await db.UserQuests.AsNoTracking().Where(q => q.UserId == userId && !q.Closed).OrderBy(q => q.Kind).ToListAsync(ct);
        var goals = await db.UserGoals.AsNoTracking().Where(g => g.UserId == userId).OrderByDescending(g => g.CreatedAt).Take(20).ToListAsync(ct);
        var achievements = await db.RewardGrants.CountAsync(g => g.UserId == userId && g.Kind == GrantKinds.Achievement, ct);
        return new AdminMotivationDto(userId, state?.Difficulty ?? 1, state?.Rerolls ?? 0, activity.Gold, activity.Diamonds,
            quests.Select(QuestDto.From).ToList(), goals.Select(GoalDto.From).ToList(), achievements, activity.Streak.Current, activity.Streak.Longest);
    }

    public async Task<AdminMotivationDto> AdminClearPenaltyAsync(Guid userId, CancellationToken ct = default)
    {
        var open = await db.UserQuests.Where(q => q.UserId == userId && q.Kind == UserQuestKind.Penalty && !q.Closed).ToListAsync(ct);
        if (open.Count == 0) throw new DomainException("No open penalty", "NO_PENALTY");
        foreach (var q in open) q.Close();
        audit.Record(AuditActions.MotivationAdjusted, "UserMotivation", userId.ToString(), new { penalty = "open" }, new { penalty = "cleared" });
        await db.SaveChangesAsync(ct);
        return await AdminGetAsync(userId, ct);
    }

    public async Task<AdminMotivationDto> AdminRerollAsync(Guid userId, CancellationToken ct = default)
    {
        var tz = await TimeZoneAsync(userId, ct);
        var today = LocalTime.Date(clock.UtcNow, tz);
        await progression.RebuildAsync(userId, clock.UtcNow, ct); // make sure today's set exists
        var state = await db.UserMotivations.FirstAsync(m => m.UserId == userId, ct);
        var todays = await db.UserQuests.Where(q => q.UserId == userId && q.Kind == UserQuestKind.Daily && q.PeriodStart == today).ToListAsync(ct);
        db.RewardGrants.RemoveRange(await db.RewardGrants.Where(g => g.UserId == userId && g.Kind == GrantKinds.Quest)
            .Where(g => todays.Select(q => (Guid?)q.Id).Contains(g.SourceId)).ToListAsync(ct));
        db.UserQuests.RemoveRange(todays);
        state.Reroll(clock.UtcNow);
        audit.Record(AuditActions.MotivationAdjusted, "UserMotivation", userId.ToString(), new { rerolls = state.Rerolls - 1 }, new { rerolls = state.Rerolls });
        await db.SaveChangesAsync(ct);
        await progression.RebuildAsync(userId, clock.UtcNow, ct);
        return await AdminGetAsync(userId, ct);
    }

    public async Task<AdminMotivationDto> AdminGrantAsync(Guid userId, AdminGrantRequest request, CancellationToken ct = default)
    {
        if (request.Xp is < 0 or > 1_000_000 || request.Gold is < 0 or > 10_000_000 || request.Diamonds is < 0 or > 100_000
            || request.Xp + request.Gold + request.Diamonds == 0)
            throw new DomainException("Grant amounts are invalid", "GRANT_INVALID");
        var today = LocalTime.Date(clock.UtcNow, await TimeZoneAsync(userId, ct));
        var reward = new Reward { Xp = request.Xp, Gold = request.Gold, Diamonds = request.Diamonds };
        db.RewardGrants.Add(RewardGrant.Create(userId, GrantKinds.Admin, null, Guid.NewGuid().ToString("N"), reward, today, clock.UtcNow));
        audit.Record(AuditActions.MotivationAdjusted, "UserMotivation", userId.ToString(), null,
            new { request.Xp, request.Gold, request.Diamonds, reason = request.Reason?.Trim() });
        await db.SaveChangesAsync(ct);
        await progression.RebuildAsync(userId, clock.UtcNow, ct);
        return await AdminGetAsync(userId, ct);
    }

    public async Task<AdminMotivationDto> AdminSetDifficultyAsync(Guid userId, AdminDifficultyRequest request, CancellationToken ct = default)
    {
        var b = await settings.GetMotivationBalanceAsync(ct);
        if (request.Difficulty < b.Difficulty.Min || request.Difficulty > b.Difficulty.Max)
            throw new DomainException("Difficulty out of range", "DIFFICULTY_INVALID");
        await progression.RebuildAsync(userId, clock.UtcNow, ct);
        var state = await db.UserMotivations.FirstAsync(m => m.UserId == userId, ct);
        var before = state.Difficulty;
        state.SetDifficulty(Math.Round(request.Difficulty, 3), clock.UtcNow);
        audit.Record(AuditActions.MotivationAdjusted, "UserMotivation", userId.ToString(), new { difficulty = before }, new { difficulty = state.Difficulty });
        await db.SaveChangesAsync(ct);
        return await AdminGetAsync(userId, ct);
    }

    // ---------------------------------------------------------------------------------------------------- helpers

    private async Task<TodayDto> TodayAsync(Guid uid, CancellationToken ct)
    {
        var tz = await TimeZoneAsync(uid, ct);
        var now = clock.UtcNow;
        var today = LocalTime.Date(now, tz);
        var state = await db.UserMotivations.AsNoTracking().FirstOrDefaultAsync(m => m.UserId == uid, ct);
        if (state?.LastRolloverDay != today)
        {
            await progression.RebuildAsync(uid, now, ct);
            state = await db.UserMotivations.AsNoTracking().FirstAsync(m => m.UserId == uid, ct);
        }
        var b = await settings.GetMotivationBalanceAsync(ct);
        var game = await settings.GetGameBalanceAsync(ct);
        var activity = await progression.GetActivityAsync(uid, ct);
        var quests = await db.UserQuests.AsNoTracking().Where(q => q.UserId == uid && q.PeriodEnd >= today && q.PeriodStart <= today).ToListAsync(ct);
        var penalty = await db.UserQuests.AsNoTracking().Where(q => q.UserId == uid && q.Kind == UserQuestKind.Penalty && !q.Closed)
            .OrderByDescending(q => q.CreatedAt).FirstOrDefaultAsync(ct);
        var locks = await content.ActiveAsync<LockSpec>(ContentTypes.Lock, ct);

        // A10 hidden quests: secret until done.
        var hiddenSpecs = (await content.ActiveAsync<QuestSpec>(ContentTypes.Quest, ct)).Where(q => q.Spec.Kind == QuestKind.Hidden).ToList();
        var hiddenDone = await db.RewardGrants.AsNoTracking().Where(g => g.UserId == uid && g.Kind == GrantKinds.Hidden)
            .Select(g => g.SourceId).ToListAsync(ct);
        var hidden = Locks.IsUnlocked(locks, LockedFeatures.HiddenQuests, activity.Level)
            ? hiddenSpecs.Where(h => h.Spec.MinLevel <= activity.Level).Select(h =>
            {
                var done = hiddenDone.Contains(h.Id);
                return new HiddenQuestDto(h.Id, done, done ? h.Spec.Name : null, done ? h.Spec.Description : null, h.Spec.Hint, done ? h.Spec.Icon : "❔",
                    done ? h.Spec.Reward : null);
            }).ToList()
            : [];

        // J3 effects.
        var effects = new List<StatusEffect>();
        var sleep = await db.SleepLogs.AsNoTracking().Where(s => s.UserId == uid && s.Day == today).Select(s => (double?)s.Hours).FirstOrDefaultAsync(ct);
        if (StatusEffects.FromSleep(sleep, LocalTime.DayEnd(today, tz), b.Effects) is { } se) effects.Add(se);
        if (penalty is not null && penalty.Status == QuestStatus.Active)
            effects.Add(StatusEffects.Penalized(LocalTime.DayEnd(penalty.PeriodEnd, tz), b.Penalty));
        var since = now.AddDays(-game.Fatigue.LookbackDays);
        var fatigue = FatigueModel.At(now, activity.Rewards.Where(r => r.StartedAt >= since)
            .Select(r => new FatigueModel.LoadEvent(r.StartedAt, r.MuscleLoads)), game.Fatigue);
        if (StatusEffects.FromFatigue(fatigue, b.Effects) is { } fe) effects.Add(fe);
        var streakNow = activity.Streak.LengthOn.ContainsKey(today) || activity.Streak.LengthOn.ContainsKey(today.AddDays(-1)) ? activity.Streak.Current : 0;
        if (StatusEffects.FromStreak(streakNow, b.Effects, b.Streak) is { } sf) effects.Add(sf);

        var week = LocalTime.WeekStart(today);
        var restDays = await db.RestDays.AsNoTracking().Where(r => r.UserId == uid && r.Day >= week && r.Day <= week.AddDays(6)).Select(r => r.Day).ToListAsync(ct);
        var nextMilestone = b.Streak.Milestones.Select(m => m.Days).Where(d => d > streakNow).OrderBy(d => d).Cast<int?>().FirstOrDefault();
        var streak = new StreakDto(streakNow, activity.Streak.Longest, StreakCalculator.XpMultiplier(Math.Max(1, streakNow + (activity.Streak.LengthOn.ContainsKey(today) ? 0 : 1)), b.Streak),
            Math.Round(activity.StreakProtectChance, 1), activity.Facts.Any(f => f.Day == today), restDays.Contains(today),
            Math.Max(0, b.Streak.RestDaysPerWeek - restDays.Count), nextMilestone);

        var nextDay = DailyBonusRules.NextCalendarDay(state.LastBonusDay, state.BonusCalendarDay, today, b.DailyBonus.Calendar.Count);
        var bonus = new DailyBonusDto(state.LastBonusDay != today, nextDay, state.LastBonusDay == today ? state.BonusCalendarDay : 0,
            b.DailyBonus.Calendar, state.LastBonusDay);

        return new TodayDto(today, activity.Level, state.Difficulty, activity.Gold, activity.Diamonds, await MessageOfDayAsync(today, ct), bonus, streak,
            quests.Where(q => q.Kind == UserQuestKind.Daily).OrderBy(q => q.CreatedAt).Select(QuestDto.From).ToList(),
            quests.Where(q => q.Kind == UserQuestKind.Weekly).OrderBy(q => q.CreatedAt).Select(QuestDto.From).ToList(),
            penalty is null ? null : QuestDto.From(penalty),
            quests.Where(q => q.Kind == UserQuestKind.Goal).Select(QuestDto.From).ToList(),
            hidden, effects.Select(EffectDto.From).ToList(),
            locks.Select(l => new LockDto(l.Spec.Feature, l.Spec.Name, l.Spec.MinLevel, activity.Level >= l.Spec.MinLevel)).OrderBy(l => l.MinLevel).ToList(),
            sleep);
    }

    /// <summary>H4 — the same message for everyone on a day; a dated message wins.</summary>
    private async Task<LocalizedText?> MessageOfDayAsync(DateOnly day, CancellationToken ct)
    {
        var messages = await content.ActiveAsync<MessageSpec>(ContentTypes.Message, ct);
        var dated = messages.FirstOrDefault(m => m.Spec.Date == day);
        if (dated is not null) return dated.Spec.Text;
        var pool = messages.Where(m => m.Spec.Date is null).Select(m => (m.Spec.Text, m.Spec.Weight)).ToList();
        return SeededRandom.Pick(pool, 1, Guid.Empty, "message", day).FirstOrDefault();
    }

    private async Task<MotivationSnapshot> SnapshotAsync(Guid uid, ActivitySnapshot activity, CancellationToken ct)
    {
        var penalties = await db.UserQuests.CountAsync(q => q.UserId == uid && q.Kind == UserQuestKind.Penalty && q.Status == QuestStatus.Completed, ct);
        var quests = await db.UserQuests.CountAsync(q => q.UserId == uid && q.Kind != UserQuestKind.Penalty && q.Status == QuestStatus.Completed, ct);
        var combos = await db.RewardGrants.CountAsync(g => g.UserId == uid && g.Kind == GrantKinds.Combo, ct);
        return new MotivationSnapshot(activity.Streak.Current, activity.Streak.Longest, activity.Level, penalties, quests, combos);
    }

    private async Task<string?> TimeZoneAsync(Guid userId, CancellationToken ct) =>
        await db.UserSettings.AsNoTracking().Where(s => s.UserId == userId).Select(s => s.TimeZoneId).FirstOrDefaultAsync(ct);
}
