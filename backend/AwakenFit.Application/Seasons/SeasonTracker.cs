using System.Globalization;
using AwakenFit.Application.Common;
using AwakenFit.Application.Competition;
using AwakenFit.Application.Notifications;
using AwakenFit.Application.Progression;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Notifications;
using AwakenFit.Domain.Seasons;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Seasons;

/// <summary>Season XP and event quest progress, read from the progression ledger.</summary>
public static class SeasonMath
{
    private static readonly string[] NotSeasonXp = [GrantKinds.SeasonPass, GrantKinds.Prestige];

    /// <summary>E4 — counted workout XP inside the season plus quest/event/competition reward XP granted inside it.</summary>
    public static async Task<long> SeasonXpAsync(IAppDbContext db, Guid uid, Season s, CancellationToken ct)
    {
        var workouts = await db.WorkoutRewards.AsNoTracking()
            .Where(r => r.UserId == uid && r.Counted && r.StartedAt >= s.StartsAt && r.StartedAt < s.EndsAt).SumAsync(r => (long)r.Xp, ct);
        var grants = await db.RewardGrants.AsNoTracking()
            .Where(g => g.UserId == uid && g.GrantedAt >= s.StartsAt && g.GrantedAt < s.EndsAt && !NotSeasonXp.Contains(g.Kind))
            .SumAsync(g => (long)g.Xp, ct);
        return workouts + grants;
    }

    /// <summary>F1 — each quest's progress from counted workouts started (and logged) inside the event.</summary>
    public static async Task<List<EventQuestProgressDto>> QuestsAsync(IAppDbContext db, Guid uid, SeasonEvent e, CancellationToken ct)
    {
        if (e.Quests.Count == 0) return [];
        var rows = await CompetitionLedger.RowsAsync(db, [uid], e.StartsAt, e.EndsAt, e.StartsAt, ct);
        var exerciseKeys = e.Quests.Where(q => q.ExerciseKey is not null).Select(q => q.ExerciseKey!).Distinct().ToList();
        var sportKeys = e.Quests.Where(q => q.SportKey is not null).Select(q => q.SportKey!).Distinct().ToList();
        var exercises = exerciseKeys.Count == 0 ? new Dictionary<string, Guid>()
            : await db.Exercises.AsNoTracking().Where(x => exerciseKeys.Contains(x.Key)).ToDictionaryAsync(x => x.Key, x => x.Id, ct);
        var sports = sportKeys.Count == 0 ? new Dictionary<string, Guid>()
            : await db.Sports.AsNoTracking().Where(x => sportKeys.Contains(x.Key)).ToDictionaryAsync(x => x.Key, x => x.Id, ct);

        var list = new List<EventQuestProgressDto>();
        foreach (var q in e.Quests)
        {
            double progress = q.Metric switch
            {
                EventQuestMetric.Workouts => rows.Count,
                EventQuestMetric.Minutes => rows.Sum(r => r.DurationSeconds) / 60.0,
                EventQuestMetric.Xp => rows.Sum(r => r.Xp),
                EventQuestMetric.DistanceKm => rows.Sum(r => r.DistanceMeters ?? 0) / 1000.0,
                EventQuestMetric.ActiveDays => rows.Select(r => DateOnly.FromDateTime(r.StartedAt.UtcDateTime)).Distinct().Count(),
                EventQuestMetric.SportWorkouts => q.SportKey is { } sk && sports.TryGetValue(sk, out var sid) ? rows.Count(r => r.SportId == sid) : 0,
                EventQuestMetric.ExerciseReps => q.ExerciseKey is { } ek && exercises.TryGetValue(ek, out var eid)
                    ? (await CompetitionLedger.RepsAsync(db, rows.Select(r => r.WorkoutId).ToList(), eid, ct)).Values.Sum()
                    : 0,
                _ => 0,
            };
            progress = Math.Round(progress, 1);
            list.Add(new EventQuestProgressDto(q.Key, q.Name, q.Icon, q.Metric, q.Target, Math.Min(progress, q.Target), progress >= q.Target, q.Reward));
        }
        return list;
    }

    /// <summary>F1 — keys of events the user took part in (completed at least one event quest).</summary>
    public static async Task<IReadOnlySet<string>> ParticipatedAsync(IAppDbContext db, Guid userId, CancellationToken ct)
    {
        var ids = await db.RewardGrants.AsNoTracking().Where(g => g.UserId == userId && g.Kind == GrantKinds.EventQuest && g.SourceId != null)
            .Select(g => g.SourceId!.Value).Distinct().ToListAsync(ct);
        if (ids.Count == 0) return new HashSet<string>();
        return (await db.SeasonEvents.AsNoTracking().Where(e => ids.Contains(e.Id)).Select(e => e.Key).ToListAsync(ct)).ToHashSet();
    }

    public static SeasonEventStatus Status(SeasonEvent e, DateTimeOffset now) =>
        now < e.StartsAt ? SeasonEventStatus.Upcoming : now < e.EndsAt ? SeasonEventStatus.Running : SeasonEventStatus.Ended;
}

/// <summary>Pays completed event quests (F1) and announces seasons and events when they start.</summary>
public interface ISeasonTracker
{
    /// <summary>After the user's workouts changed: completed quests of running events pay out at once.</summary>
    Task RefreshAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Background job: tells everyone a season or event has started (once each).</summary>
    Task<int> RunDueAsync(CancellationToken ct = default);
}

public sealed class SeasonTracker(IAppDbContext db, IClock clock, IProgressionService progression, IUserDirectory users, INotifier notifier) : ISeasonTracker
{
    public async Task RefreshAsync(Guid userId, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var running = await db.SeasonEvents.AsNoTracking().Where(e => e.StartsAt <= now && e.EndsAt > now).ToListAsync(ct);
        if (running.Count == 0) return;
        var ids = running.Select(e => e.Id).ToList();
        var have = (await db.RewardGrants.AsNoTracking()
                .Where(g => g.UserId == userId && g.Kind == GrantKinds.EventQuest && g.SourceId != null && ids.Contains(g.SourceId.Value))
                .Select(g => new { g.SourceId, g.Key }).ToListAsync(ct))
            .Select(g => (g.SourceId!.Value, g.Key)).ToHashSet();
        var paid = new List<(SeasonEvent Event, EventQuestProgressDto Quest)>();
        foreach (var e in running)
        foreach (var q in (await SeasonMath.QuestsAsync(db, userId, e, ct)).Where(q => q.Completed && !have.Contains((e.Id, q.Key))))
        {
            db.RewardGrants.Add(RewardGrant.Create(userId, GrantKinds.EventQuest, e.Id, q.Key, q.Reward, DateOnly.FromDateTime(now.UtcDateTime), now));
            paid.Add((e, q));
        }
        if (paid.Count == 0) return;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.DiscardChanges(); // a parallel request paid first
            return;
        }
        await progression.RebuildAsync(userId, now, ct);
        var lang = (await users.GetAsync(userId, ct))?.Language;
        foreach (var (e, q) in paid)
            await notifier.NotifyAsync(userId, NotificationTypes.Event, "event-quest", new Dictionary<string, string>
            {
                ["event"] = Text(e.Name, lang), ["quest"] = Text(q.Name, lang),
            }, "/season", $"event-quest:{e.Id}:{q.Key}", ct);
    }

    public async Task<int> RunDueAsync(CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var seasons = await db.Seasons.Where(s => s.AnnouncedAt == null && s.StartsAt <= now && s.EndsAt > now).ToListAsync(ct);
        var events = await db.SeasonEvents.Where(e => e.AnnouncedAt == null && e.StartsAt <= now && e.EndsAt > now).ToListAsync(ct);
        if (seasons.Count == 0 && events.Count == 0) return 0;
        foreach (var s in seasons) s.MarkAnnounced(now);
        foreach (var e in events) e.MarkAnnounced(now);
        await db.SaveChangesAsync(ct);
        foreach (var u in await users.ListActiveAsync(ct))
        {
            foreach (var s in seasons)
                await notifier.NotifyAsync(u.Id, NotificationTypes.Event, "season-started", new Dictionary<string, string> { ["season"] = Text(s.Name, u.Language) },
                    "/season", $"season:{s.Id}", ct);
            foreach (var e in events)
                await notifier.NotifyAsync(u.Id, NotificationTypes.Event, "season-event", new Dictionary<string, string>
                {
                    ["event"] = Text(e.Name, u.Language), ["until"] = e.EndsAt.ToString("dd.MM HH:mm", CultureInfo.InvariantCulture) + " UTC",
                }, "/season", $"season-event:{e.Id}", ct);
        }
        return seasons.Count + events.Count;
    }

    private static string Text(LocalizedText t, string? lang) => lang == "en" ? t.En ?? t.Tr : t.Tr;
}
