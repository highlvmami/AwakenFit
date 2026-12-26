using AwakenFit.Application.Common;
using AwakenFit.Application.Settings;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Progression;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Motivation;

/// <summary>Everything the progression rebuild needs from motivation before computing workout rewards.</summary>
public sealed record MotivationContext(MotivationBalance Balance, IReadOnlySet<DateOnly> RestDays, IReadOnlyDictionary<DateOnly, double> Sleep);

public sealed record MotivationInput(
    Guid UserId,
    string? TimeZone,
    DateTimeOffset Now,
    IReadOnlyList<ActivityFact> Facts,
    StreakState Streak,
    long BaseXp,
    LevelingBalance Leveling);

/// <summary>Something the user just earned, for "System" windows ([Quest Completed], [Achievement Unlocked]...).</summary>
public sealed record EarnedDto(string Kind, LocalizedText Name, string Icon, string? Detail, Reward Reward);

public interface IMotivationEngine
{
    Task<MotivationContext> LoadContextAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Brings quests up to date (rollover, H10 difficulty, A2 penalty, F5 helper quests), tracks progress and syncs the
    /// reward grants of quests, hidden quests, achievements, chains, combos, streak milestones and goals.
    /// Adds and removes tracked entities; the caller saves.
    /// </summary>
    Task<IReadOnlyList<RewardGrant>> EvaluateAsync(MotivationInput input, List<EarnedDto> earned, CancellationToken ct = default);
}

public sealed class MotivationEngine(IAppDbContext db, ISystemSettingsService settings, IContentService content) : IMotivationEngine
{
    public async Task<MotivationContext> LoadContextAsync(Guid userId, CancellationToken ct = default)
    {
        var balance = await settings.GetMotivationBalanceAsync(ct);
        var rest = await db.RestDays.AsNoTracking().Where(r => r.UserId == userId).Select(r => r.Day).ToListAsync(ct);
        var sleep = await db.SleepLogs.AsNoTracking().Where(s => s.UserId == userId).ToDictionaryAsync(s => s.Day, s => s.Hours, ct);
        return new MotivationContext(balance, rest.ToHashSet(), sleep);
    }

    public async Task<IReadOnlyList<RewardGrant>> EvaluateAsync(MotivationInput input, List<EarnedDto> earned, CancellationToken ct = default)
    {
        var b = await settings.GetMotivationBalanceAsync(ct);
        var uid = input.UserId;
        var now = input.Now;
        var today = LocalTime.Date(now, input.TimeZone);
        var facts = input.Facts;

        var state = await db.UserMotivations.FirstOrDefaultAsync(m => m.UserId == uid, ct);
        if (state is null)
        {
            state = UserMotivation.Create(uid, now);
            db.UserMotivations.Add(state);
        }
        var recentFrom = today.AddDays(-10);
        var quests = await db.UserQuests.Where(q => q.UserId == uid && (!q.Closed || q.PeriodEnd >= recentFrom)).ToListAsync(ct);
        var grants = await db.RewardGrants.Where(g => g.UserId == uid).ToListAsync(ct);
        var goals = await db.UserGoals.Where(g => g.UserId == uid && g.Status == GoalStatus.Active).ToListAsync(ct);
        var restDays = (await db.RestDays.AsNoTracking().Where(r => r.UserId == uid).Select(r => r.Day).ToListAsync(ct)).ToHashSet();

        var questSpecs = await content.ActiveAsync<QuestSpec>(ContentTypes.Quest, ct);
        var locks = await content.ActiveAsync<LockSpec>(ContentTypes.Lock, ct);
        int LevelNow() => Leveling.FromTotalXp(input.BaseXp + grants.Sum(g => g.Xp), input.Leveling).Level;
        bool Unlocked(string feature, int level) => Locks.IsUnlocked(locks, feature, level);

        void Track(IEnumerable<UserQuest> list)
        {
            foreach (var q in list.Where(q => !q.Closed))
            {
                var window = facts.Where(f => f.Day >= q.PeriodStart && f.Day <= q.PeriodEnd);
                q.Track(MetricEvaluator.Evaluate(q.Metric, q.Filter, window, null, b.TimeOfDay.DawnHour, b.TimeOfDay.NightHour), now);
            }
        }

        // 1) Rollover: close finished periods, judge yesterday (H10 + A2), hand out today's quests.
        Track(quests);
        var level = LevelNow();
        if (state.LastRolloverDay is { } last && last < today)
        {
            var yesterday = today.AddDays(-1);
            if (last < yesterday && !quests.Any(q => q.Kind == UserQuestKind.Daily && q.PeriodStart == yesterday))
            {
                // The user skipped opening the app: yesterday still had its daily quests.
                var late = NewDaily(uid, yesterday, level, state.Difficulty, facts, questSpecs, b, now);
                quests.AddRange(late);
                Track(late);
            }
            foreach (var q in quests.Where(q => !q.Closed && q.PeriodEnd < today)) q.Close();

            var judged = quests.Where(q => q.Kind == UserQuestKind.Daily && q.PeriodStart == yesterday).ToList();
            var done = judged.Count(q => q.Status == QuestStatus.Completed);
            if (judged.Count > 0)
            {
                var rpe = facts.Where(f => f.Day == yesterday && f.Rpe is not null).Select(f => f.Rpe!.Value).ToList();
                state.SetDifficulty(DynamicDifficulty.Next(state.Difficulty, (double)done / judged.Count, rpe.Count > 0 ? rpe.Average() : null, b.Difficulty), now);
            }
            var penaltyOpen = quests.Any(q => q.Kind == UserQuestKind.Penalty && !q.Closed);
            if (!penaltyOpen && PenaltyRules.Triggers(b.Penalty.Rule, judged.Count, done, facts.Any(f => f.Day == yesterday), restDays.Contains(yesterday)))
            {
                var penalty = UserQuest.Create(uid, UserQuestKind.Penalty, null, null, PenaltyName, PenaltyDescription, "⛓️",
                    QuestMetric.Minutes, new MetricFilter(), PenaltyRules.TargetMinutes(level, b.Penalty), b.Penalty.ClearReward,
                    today, today.AddDays(b.Penalty.MaxDays - 1), now);
                db.UserQuests.Add(penalty);
                quests.Add(penalty);
            }
        }
        if (!quests.Any(q => q.Kind == UserQuestKind.Daily && q.PeriodStart == today))
            quests.AddRange(NewDaily(uid, today, level, state.Difficulty, facts, questSpecs, b, now, state.Rerolls));
        var weekStart = LocalTime.WeekStart(today);
        if (b.Quests.WeeklyCount > 0 && Unlocked(LockedFeatures.WeeklyQuests, level)
            && !quests.Any(q => q.Kind == UserQuestKind.Weekly && q.PeriodStart == weekStart))
            quests.AddRange(NewWeekly(uid, weekStart, level, state.Difficulty, facts, questSpecs, b, now));
        foreach (var goal in goals.Where(g => g.Deadline >= today))
        {
            if (quests.Any(q => q.GoalId == goal.Id && q.PeriodStart == today)) continue;
            var helper = UserQuest.Create(uid, UserQuestKind.Goal, null, goal.Id, new LocalizedText(goal.Title), new LocalizedText(""), "🎯",
                GoalRules.HelperMetric(goal.Metric), goal.Filter, GoalRules.HelperTarget(goal.Metric, goal.Target, goal.Progress, today, goal.Deadline),
                b.Goals.HelperQuestReward, today, today, now);
            db.UserQuests.Add(helper);
            quests.Add(helper);
        }
        state.RolledOver(today, now);
        Track(quests);

        // 2) Desired grants.
        var removed = new HashSet<RewardGrant>();
        var byIdentity = grants.ToDictionary(g => g.Identity);
        void Grant(string kind, Guid? sourceId, string key, Reward reward, DateOnly day, LocalizedText name, string icon, string? detail)
        {
            var g = RewardGrant.Create(uid, kind, sourceId, key, reward, day, now);
            if (byIdentity.ContainsKey(g.Identity)) return;
            db.RewardGrants.Add(g);
            grants.Add(g);
            byIdentity[g.Identity] = g;
            earned.Add(new EarnedDto(kind, name, icon, detail, reward));
        }
        void Revoke(RewardGrant g)
        {
            db.RewardGrants.Remove(g);
            grants.Remove(g);
            byIdentity.Remove(g.Identity);
            removed.Add(g);
        }

        foreach (var q in quests)
        {
            var id = $"{GrantKinds.Quest}|{q.Id}|";
            if (q.Status == QuestStatus.Completed)
                Grant(GrantKinds.Quest, q.Id, "", q.Reward, LocalTime.Date(q.CompletedAt ?? now, input.TimeZone), q.Name, q.Icon, q.Kind.ToString());
            else if (byIdentity.TryGetValue(id, out var g) && !q.Closed) Revoke(g);
        }

        // Goals (F5): sticky once reached.
        foreach (var goal in goals)
        {
            var since = facts.Where(f => f.Day >= goal.StartDay);
            var snapshot = new MotivationSnapshot(input.Streak.Current, input.Streak.Longest, level, 0, 0, 0);
            if (goal.Track(MetricEvaluator.Evaluate(goal.Metric, goal.Filter, since, snapshot, b.TimeOfDay.DawnHour, b.TimeOfDay.NightHour), today, now))
                Grant(GrantKinds.Goal, goal.Id, "", b.Goals.CompleteReward, today, new LocalizedText(goal.Title), "🎯", null);
        }

        // Combos (J1): per local day, revocable when the day's workouts change.
        var combos = Unlocked(LockedFeatures.Combos, level) ? await content.ActiveAsync<ComboSpec>(ContentTypes.Combo, ct) : [];
        var comboKeys = new HashSet<string>();
        foreach (var day in facts.GroupBy(f => f.Day))
        {
            var sports = day.Select(f => (f.SportId, f.Category)).ToList();
            foreach (var c in combos.Where(c => c.Spec.Matches(sports)))
            {
                var key = day.Key.ToString("yyyy-MM-dd");
                comboKeys.Add($"{GrantKinds.Combo}|{c.Id}|{key}");
                Grant(GrantKinds.Combo, c.Id, key, c.Spec.Reward, day.Key, c.Spec.Name, c.Spec.Icon, key);
            }
        }
        foreach (var g in grants.Where(g => g.Kind == GrantKinds.Combo && !comboKeys.Contains(g.Identity)).ToList()) Revoke(g);

        // Streak milestones: once per milestone, ever.
        foreach (var m in b.Streak.Milestones.Where(m => input.Streak.Longest >= m.Days))
            Grant(GrantKinds.StreakMilestone, null, m.Days.ToString(), m.Reward, today, new LocalizedText($"{m.Days}"), "🔥", m.Days.ToString());

        // Hidden quests (A10), achievements (H6, I12) and chains (H8). Level achievements can unlock after XP from the
        // others, so this runs until the level stops changing.
        var hidden = await content.ActiveAsync<QuestSpec>(ContentTypes.Quest, ct);
        var achievements = await content.ActiveAsync<AchievementSpec>(ContentTypes.Achievement, ct);
        var chains = await content.ActiveAsync<ChainSpec>(ContentTypes.Chain, ct);
        var penaltiesCleared = await db.UserQuests.CountAsync(q => q.UserId == uid && q.Kind == UserQuestKind.Penalty && q.Status == QuestStatus.Completed && q.Closed, ct)
                               + quests.Count(q => q.Kind == UserQuestKind.Penalty && q.Status == QuestStatus.Completed && !q.Closed);
        var questsDone = await db.UserQuests.CountAsync(q => q.UserId == uid && q.Kind != UserQuestKind.Penalty && q.Status == QuestStatus.Completed && q.Closed, ct)
                         + quests.Count(q => q.Kind != UserQuestKind.Penalty && q.Status == QuestStatus.Completed && !q.Closed);
        for (var pass = 0; pass < 3; pass++)
        {
            var lvl = LevelNow();
            var snapshot = new MotivationSnapshot(input.Streak.Current, input.Streak.Longest, lvl, penaltiesCleared, questsDone,
                grants.Count(g => g.Kind == GrantKinds.Combo));
            double Value(QuestMetric m, MetricFilter? f, IEnumerable<ActivityFact> list) =>
                MetricEvaluator.Evaluate(m, f, list, snapshot, b.TimeOfDay.DawnHour, b.TimeOfDay.NightHour);

            if (Unlocked(LockedFeatures.HiddenQuests, lvl))
            {
                foreach (var h in hidden.Where(h => h.Spec.Kind == QuestKind.Hidden && h.Spec.MinLevel <= lvl))
                {
                    var s = h.Spec;
                    var best = QuestMetrics.IsStateMetric(s.Metric) || s.Window == QuestWindow.AllTime
                        ? Value(s.Metric, s.Filter, facts)
                        : facts.GroupBy(f => s.Window == QuestWindow.Day ? f.Day : LocalTime.WeekStart(f.Day))
                            .Select(g => Value(s.Metric, s.Filter, g)).DefaultIfEmpty(0).Max();
                    if (best >= s.BaseTarget) Grant(GrantKinds.Hidden, h.Id, "", s.Reward, today, s.Name, s.Icon, null);
                }
            }
            foreach (var a in achievements)
            {
                var value = Value(a.Spec.Metric, a.Spec.Filter, facts);
                foreach (var t in a.Spec.Tiers.Where(t => value >= t.Threshold))
                    Grant(GrantKinds.Achievement, a.Id, t.Tier.ToString(), t.Reward, today, a.Spec.Name, a.Spec.Icon, t.Tier.ToString());
            }
            if (Unlocked(LockedFeatures.Chains, lvl))
            {
                foreach (var c in chains.Where(c => c.Spec.MinLevel <= lvl))
                {
                    for (var i = 0; i < c.Spec.Steps.Count; i++)
                    {
                        var step = c.Spec.Steps[i];
                        if (Value(step.Metric, step.Filter, facts) < step.Target) break;
                        Grant(GrantKinds.Chain, c.Id, i.ToString(), step.Reward, today, step.Name, c.Spec.Icon, c.Spec.Name.Tr);
                    }
                }
            }
            if (LevelNow() == lvl) break;
        }

        return grants;
    }

    private static readonly LocalizedText PenaltyName = new("Ceza Zindanı", "Penalty Dungeon");
    private static readonly LocalizedText PenaltyDescription = new(
        "Dünkü günlük görevler tamamlanmadı. Hayatta kalmak için antrenman yap.",
        "Yesterday's daily quests were not completed. Train to survive.");

    private List<UserQuest> NewDaily(Guid uid, DateOnly day, int level, double difficulty, IReadOnlyList<ActivityFact> facts,
        IReadOnlyList<Content<QuestSpec>> specs, MotivationBalance b, DateTimeOffset now, int rerolls = 0)
    {
        var pool = Relevant(specs.Where(s => s.Spec.Kind == QuestKind.Daily && s.Spec.MinLevel <= level), facts, day);
        return Create(uid, UserQuestKind.Daily, pool, b.Quests.DailyCount, rerolls == 0 ? "daily" : $"daily-{rerolls}", day, day, level, difficulty, now);
    }

    private List<UserQuest> NewWeekly(Guid uid, DateOnly weekStart, int level, double difficulty, IReadOnlyList<ActivityFact> facts,
        IReadOnlyList<Content<QuestSpec>> specs, MotivationBalance b, DateTimeOffset now)
    {
        var pool = Relevant(specs.Where(s => s.Spec.Kind == QuestKind.Weekly && s.Spec.MinLevel <= level), facts, weekStart);
        return Create(uid, UserQuestKind.Weekly, pool, b.Quests.WeeklyCount, "weekly", weekStart, weekStart.AddDays(6), level, difficulty, now);
    }

    private List<UserQuest> Create(Guid uid, UserQuestKind kind, List<Content<QuestSpec>> pool, int count, string purpose, DateOnly start,
        DateOnly end, int level, double difficulty, DateTimeOffset now)
    {
        var picked = SeededRandom.Pick(pool.Select(p => (p, p.Spec.Weight)).ToList(), count, uid, purpose, start);
        var list = picked.Select(p => UserQuest.Create(uid, kind, p.Id, null, p.Spec.Name, p.Spec.Description, p.Spec.Icon, p.Spec.Metric,
            p.Spec.Filter, DynamicDifficulty.Target(p.Spec, level, difficulty), p.Spec.Reward, start, end, now)).ToList();
        db.UserQuests.AddRange(list);
        return list;
    }

    /// <summary>
    /// H10 also means relevance: a quest tied to a sport, category, exercise or muscle is offered only when the user trained
    /// it in the last 30 days. Generic quests and quests marked <see cref="QuestSpec.AlwaysOffered"/> are always eligible.
    /// </summary>
    internal static List<Content<QuestSpec>> Relevant(IEnumerable<Content<QuestSpec>> specs, IReadOnlyList<ActivityFact> facts, DateOnly day)
    {
        var recent = facts.Where(f => f.Day > day.AddDays(-30) && f.Day <= day).ToList();
        var sports = recent.Select(f => f.SportId).ToHashSet();
        var categories = recent.Select(f => f.Category).ToHashSet();
        var exercises = recent.SelectMany(f => f.Exercises).Select(e => e.ExerciseId).ToHashSet();
        var muscles = recent.SelectMany(f => f.Exercises.SelectMany(e => e.Muscles).Concat(f.SportMuscles)).ToHashSet();
        return specs.Where(s =>
        {
            var f = s.Spec.Filter;
            if (f.IsEmpty || s.Spec.AlwaysOffered) return true;
            return (f.SportId is null || sports.Contains(f.SportId.Value))
                   && (f.Category is null || categories.Contains(f.Category.Value))
                   && (f.ExerciseId is null || exercises.Contains(f.ExerciseId.Value))
                   && (f.Muscle is null || muscles.Contains(f.Muscle));
        }).ToList();
    }
}

public static class Locks
{
    public static bool IsUnlocked(IEnumerable<Content<LockSpec>> locks, string feature, int level) =>
        !locks.Any(l => l.Spec.Feature == feature && level < l.Spec.MinLevel);
}

/// <summary>Local calendar helpers (users train in their own time zone).</summary>
public static class LocalTime
{
    public static TimeZoneInfo Zone(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId)) return TimeZoneInfo.Utc;
        try { return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId); }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException) { return TimeZoneInfo.Utc; }
    }

    public static DateTime Local(DateTimeOffset instant, string? timeZoneId) => TimeZoneInfo.ConvertTime(instant, Zone(timeZoneId)).DateTime;

    public static DateOnly Date(DateTimeOffset instant, string? timeZoneId) => DateOnly.FromDateTime(Local(instant, timeZoneId));

    /// <summary>ISO week start (Monday).</summary>
    public static DateOnly WeekStart(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    /// <summary>The UTC instant a local day ends.</summary>
    public static DateTimeOffset DayEnd(DateOnly day, string? timeZoneId)
    {
        var zone = Zone(timeZoneId);
        var local = day.AddDays(1).ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(local, zone.GetUtcOffset(local));
    }
}
