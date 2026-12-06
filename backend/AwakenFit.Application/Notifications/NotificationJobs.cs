using AwakenFit.Application.Combat;
using AwakenFit.Application.Common;
using AwakenFit.Application.Motivation;
using AwakenFit.Application.Progression;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Social;
using AwakenFit.Domain.Combat;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Notifications;
using AwakenFit.Domain.Workouts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AwakenFit.Application.Notifications;

/// <summary>Background work run by a hosted service: scheduled notifications (N1, N4, streak, boss, events) and push delivery.</summary>
public interface INotificationJobs
{
    /// <summary>Walks every user once and sends what is due. Each notification has a dedup key, so running often is safe.</summary>
    Task<int> RunScheduledAsync(CancellationToken ct = default);
    /// <summary>Sends push copies whose quiet hours are over.</summary>
    Task<int> DispatchPushAsync(CancellationToken ct = default);
}

public sealed class NotificationJobs(
    IAppDbContext db,
    IClock clock,
    IUserDirectory users,
    ISystemSettingsService settings,
    INotifier notifier,
    NotificationService notifications,
    IProgressionService progression,
    ICombatService combat,
    ICombatBonusService combatCatalog,
    ISocialService social,
    IPushSender push,
    ILogger<NotificationJobs> log) : INotificationJobs
{
    /// <summary>A job fires only within this many hours after its hour, so a server that slept does not send stale notices.</summary>
    public const int Window = 3;

    public async Task<int> RunScheduledAsync(CancellationToken ct = default)
    {
        var s = await settings.GetNotificationsAsync(ct);
        var catalog = await combatCatalog.CatalogAsync(ct);
        var sent = 0;
        try
        {
            await social.SettleInvitesAsync(null, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogWarning(e, "Invite settlement failed");
        }

        foreach (var u in await users.ListActiveAsync(ct))
        {
            try
            {
                sent += await ForUserAsync(u, s, catalog, ct);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                db.DiscardChanges();
                log.LogWarning(e, "Scheduled notifications failed for {UserId}", u.Id);
            }
        }

        // Housekeeping.
        var cutoff = clock.UtcNow.AddDays(-s.KeepDays);
        var old = await db.Notifications.Where(n => n.CreatedAt < cutoff).Take(1000).ToListAsync(ct);
        if (old.Count > 0)
        {
            db.Notifications.RemoveRange(old);
            await db.SaveChangesAsync(ct);
        }
        return sent;
    }

    private static bool Due(int hour, int at) => hour >= at && hour < at + Window;

    private async Task<int> ForUserAsync(UserSummary u, NotificationSettings s, CombatCatalog catalog, CancellationToken ct)
    {
        var row = await db.UserSettings.AsNoTracking().Where(x => x.UserId == u.Id).Select(x => new { x.Notifications, x.TimeZoneId }).FirstOrDefaultAsync(ct);
        var prefs = row?.Notifications ?? new NotificationPreferences();
        var tz = row?.TimeZoneId;
        var now = clock.UtcNow;
        var local = LocalTime.Local(now, tz);
        var today = DateOnly.FromDateTime(local);
        var sent = 0;
        async Task Send(string type, Dictionary<string, string> args, string link, string key)
        {
            if (await notifier.NotifyAsync(u.Id, type, args, link, key, ct)) sent++;
        }

        // Users who never trained get only the reminder; everything else needs some history.
        var hasHistory = await db.Workouts.AnyAsync(w => w.UserId == u.Id && w.DeletedAt == null, ct);
        var trainedToday = hasHistory && await notifications.TrainedOnAsync(u.Id, today, tz, ct);

        // Streak in danger.
        if (hasHistory && !trainedToday && Due(local.Hour, s.StreakWarningHour) && prefs.Wants(NotificationTypes.StreakDanger))
        {
            var activity = await progression.GetActivityAsync(u.Id, ct);
            if (activity.Streak.Current >= 2)
                await Send(NotificationTypes.StreakDanger, new() { ["days"] = activity.Streak.Current.ToString() }, "/train", $"streak:{today:yyyy-MM-dd}");
        }

        // N1 — daily reminder at the habit hour (or the fixed hour).
        if (!trainedToday && prefs.Wants(NotificationTypes.Reminder)
            && await notifications.ReminderHourAsync(u.Id, prefs, tz, s, ct) is { } rh && local.Hour >= rh && local.Hour < rh + 2)
            await Send(NotificationTypes.Reminder, new(), "/train", $"reminder:{today:yyyy-MM-dd}");

        // N4 — weekly summary on the chosen day.
        if (hasHistory && (int)local.DayOfWeek == s.WeeklySummaryDay && Due(local.Hour, s.WeeklySummaryHour) && prefs.Wants(NotificationTypes.WeeklySummary))
        {
            var start = LocalTime.WeekStart(today);
            var (workouts, minutes, xp) = await WeekAsync(u.Id, start, tz, ct);
            await Send(NotificationTypes.WeeklySummary,
                new() { ["workouts"] = workouts.ToString(), ["minutes"] = minutes.ToString(), ["xp"] = xp.ToString() },
                "/quests/report", $"weekly:{Calendar.IsoWeek(today)}");
        }

        // New weekly boss (Monday).
        if (hasHistory && local.DayOfWeek == DayOfWeek.Monday && Due(local.Hour, s.NewBossHour) && prefs.Wants(NotificationTypes.NewBoss)
            && WeeklyBoss.Pick(catalog.BossPool, today) is { } bossKey && catalog.Bosses.TryGetValue(bossKey, out var boss))
            await Send(NotificationTypes.NewBoss, new() { ["boss"] = Text(boss.Name, u.Language) }, "/combat", $"boss:{Calendar.IsoWeek(today)}");

        // A2 — penalty dungeon opened today.
        if (prefs.Wants(NotificationTypes.Penalty))
        {
            var penalty = await db.UserQuests.AsNoTracking()
                .Where(q => q.UserId == u.Id && q.Kind == UserQuestKind.Penalty && !q.Closed && q.Status == QuestStatus.Active)
                .Select(q => (Guid?)q.Id).FirstOrDefaultAsync(ct);
            if (penalty is { } pid) await Send(NotificationTypes.Penalty, new(), "/quests", $"penalty:{pid}");
        }

        // J2 — a random event that has started.
        if (hasHistory && prefs.Wants(NotificationTypes.Event) && await combat.EventForUserAsync(u.Id, ct) is { Status: "active" } ev)
        {
            var until = LocalTime.Local(ev.EndsAt, tz).ToString("HH:mm");
            await Send(NotificationTypes.Event,
                new() { ["event"] = Text(ev.Name, u.Language), ["description"] = Text(ev.Description, u.Language), ["until"] = until },
                "/", $"event:{ev.Id}");
        }
        return sent;
    }

    private static string Text(AwakenFit.Domain.Catalog.LocalizedText t, string? lang) => lang == "en" && !string.IsNullOrWhiteSpace(t.En) ? t.En! : t.Tr;

    private async Task<(int Workouts, int Minutes, long Xp)> WeekAsync(Guid uid, DateOnly start, string? tz, CancellationToken ct)
    {
        var since = clock.UtcNow.AddDays(-8);
        var rows = await (from w in db.Workouts.AsNoTracking()
                          join r in db.WorkoutRewards.AsNoTracking() on w.Id equals r.WorkoutId into rs
                          from r in rs.DefaultIfEmpty()
                          where w.UserId == uid && w.DeletedAt == null && w.StartedAt >= since && w.ReviewStatus == ReviewStatus.Approved
                          select new { w.StartedAt, w.TimeZoneId, w.DurationSeconds, Xp = r == null || !r.Counted ? 0 : r.Xp }).ToListAsync(ct);
        var week = rows.Where(x => LocalTime.Date(x.StartedAt, x.TimeZoneId ?? tz) >= start).ToList();
        return (week.Count, week.Sum(x => x.DurationSeconds) / 60, week.Sum(x => x.Xp));
    }

    public async Task<int> DispatchPushAsync(CancellationToken ct = default)
    {
        if (push.PublicKey is null) return 0;
        var now = clock.UtcNow;
        var since = now.AddDays(-1);
        var due = await db.Notifications.Where(n => n.PushedAt == null && !n.PushSkipped && n.DeliverAfter <= now && n.CreatedAt >= since)
            .OrderBy(n => n.CreatedAt).Take(100).ToListAsync(ct);
        if (due.Count == 0) return 0;
        var ids = due.Select(n => n.UserId).Distinct().ToList();
        var subs = await db.PushSubscriptions.Where(p => ids.Contains(p.UserId)).ToListAsync(ct);
        var sent = 0;
        foreach (var n in due)
        {
            var mine = subs.Where(p => p.UserId == n.UserId).ToList();
            if (mine.Count == 0)
            {
                n.SkipPush();
                continue;
            }
            foreach (var sub in mine)
            {
                var result = await push.SendAsync(sub, new PushMessage(n.Title, n.Body, n.Link, n.Type), ct);
                if (result == PushResult.Sent) sub.Succeeded(now);
                else if (result == PushResult.Gone || sub.Failures >= 5) db.PushSubscriptions.Remove(sub);
                else sub.Failed();
            }
            n.MarkPushed(now);
            sent++;
        }
        await db.SaveChangesAsync(ct);
        return sent;
    }
}
