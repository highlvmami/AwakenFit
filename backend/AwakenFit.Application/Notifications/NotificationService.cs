using AwakenFit.Application.Common;
using AwakenFit.Application.Motivation;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Social;
using AwakenFit.Domain.Notifications;
using AwakenFit.Domain.Workouts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AwakenFit.Application.Notifications;

/// <summary>G2 — creates a notification for a user (respecting their choices and quiet hours) and pushes it live.</summary>
public interface INotifier
{
    /// <summary>Returns false when the user muted the type or the dedup key was already used.</summary>
    Task<bool> NotifyAsync(Guid userId, string type, IReadOnlyDictionary<string, string> args, string? link, string? dedupKey,
        CancellationToken ct = default);

    /// <summary>Same, with a text variant of the type (texts.*.json key, e.g. "raid-won" for the type "raid").</summary>
    Task<bool> NotifyAsync(Guid userId, string type, string textKey, IReadOnlyDictionary<string, string> args, string? link, string? dedupKey,
        CancellationToken ct = default, bool push = true);
}

public interface INotificationService
{
    Task<NotificationListDto> ListAsync(int page, CancellationToken ct = default);
    Task<int> UnreadAsync(CancellationToken ct = default);
    Task MarkReadAsync(MarkReadRequest request, CancellationToken ct = default);
    Task<NotificationPrefsDto> GetPrefsAsync(CancellationToken ct = default);
    Task<NotificationPrefsDto> UpdatePrefsAsync(NotificationPreferences prefs, CancellationToken ct = default);
    Task SubscribeAsync(PushSubscribeRequest request, CancellationToken ct = default);
    Task UnsubscribeAsync(string endpoint, CancellationToken ct = default);
    Task<IReadOnlyList<LocalScheduleItem>> LocalScheduleAsync(CancellationToken ct = default);
}

public sealed class NotificationService(
    IAppDbContext db,
    ICurrentUser user,
    IClock clock,
    IUserDirectory users,
    ISystemSettingsService settings,
    IPresenceTracker presence,
    IRealtime realtime,
    IPushSender push,
    ILogger<NotificationService> log) : INotifier, INotificationService
{
    public const int PageSize = 30;

    public Task<bool> NotifyAsync(Guid userId, string type, IReadOnlyDictionary<string, string> args, string? link, string? dedupKey,
        CancellationToken ct = default) => NotifyAsync(userId, type, type, args, link, dedupKey, ct);

    public async Task<bool> NotifyAsync(Guid userId, string type, string textKey, IReadOnlyDictionary<string, string> args, string? link,
        string? dedupKey, CancellationToken ct = default, bool push = true)
    {
        var row = await db.UserSettings.AsNoTracking().Where(s => s.UserId == userId).Select(s => new { s.Notifications, s.TimeZoneId })
            .FirstOrDefaultAsync(ct);
        var prefs = row?.Notifications ?? new NotificationPreferences();
        if (!prefs.Wants(type)) return false;
        if (dedupKey is not null && await db.Notifications.AnyAsync(n => n.UserId == userId && n.DedupKey == dedupKey, ct)) return false;

        var lang = (await users.GetAsync(userId, ct))?.Language;
        var s = await settings.GetNotificationsAsync(ct);
        var (title, body) = NotificationTexts.Render(lang, textKey, args, s.Texts);
        var now = clock.UtcNow;
        var deliverAfter = now;
        if (prefs.QuietHours && !NotificationTypes.IsUrgent(type))
        {
            // N2 — inside quiet hours the push waits; the in-app list still gets it.
            var zone = LocalTime.Zone(row?.TimeZoneId);
            var local = LocalTime.Local(now, row?.TimeZoneId);
            var next = QuietHours.NextAllowed(local, prefs.QuietFrom, prefs.QuietUntil);
            if (next != local) deliverAfter = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(next, DateTimeKind.Unspecified), zone));
        }
        var n = Notification.Create(userId, type, title, body, link, dedupKey, now, deliverAfter);
        // Someone with the app open sees it live; a phone push on top would be noise.
        if (!push || !prefs.Push || presence.IsOnline(userId)) n.SkipPush();
        db.Notifications.Add(n);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Lost a race on the dedup key.
            db.DiscardChanges();
            return false;
        }
        await realtime.ToUserAsync(userId, RealtimeEvents.Notification, ToDto(n), ct);
        log.LogInformation("Notification {Type} for {UserId}", type, userId);
        return true;
    }

    public async Task<NotificationListDto> ListAsync(int page, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        page = Math.Max(1, page);
        var items = await db.Notifications.AsNoTracking().Where(n => n.UserId == uid).OrderByDescending(n => n.CreatedAt)
            .Skip((page - 1) * PageSize).Take(PageSize + 1).ToListAsync(ct);
        var unread = await db.Notifications.CountAsync(n => n.UserId == uid && n.ReadAt == null, ct);
        return new NotificationListDto(items.Take(PageSize).Select(ToDto).ToList(), unread, items.Count > PageSize);
    }

    public Task<int> UnreadAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        return db.Notifications.CountAsync(n => n.UserId == uid && n.ReadAt == null, ct);
    }

    public async Task MarkReadAsync(MarkReadRequest request, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var q = db.Notifications.Where(n => n.UserId == uid && n.ReadAt == null);
        if (request.Ids is { Count: > 0 } ids) q = q.Where(n => ids.Contains(n.Id));
        var now = clock.UtcNow;
        foreach (var n in await q.Take(500).ToListAsync(ct)) n.MarkRead(now);
        await db.SaveChangesAsync(ct);
    }

    public async Task<NotificationPrefsDto> GetPrefsAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var row = await db.UserSettings.AsNoTracking().Where(s => s.UserId == uid).Select(s => new { s.Notifications, s.TimeZoneId }).FirstOrDefaultAsync(ct);
        return await PrefsDtoAsync(uid, row?.Notifications ?? new NotificationPreferences(), row?.TimeZoneId, ct);
    }

    public async Task<NotificationPrefsDto> UpdatePrefsAsync(NotificationPreferences prefs, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var row = await db.UserSettings.FirstOrDefaultAsync(s => s.UserId == uid, ct);
        if (row is null)
        {
            row = AwakenFit.Domain.Settings.UserSettings.CreateDefault(uid, clock.UtcNow);
            db.UserSettings.Add(row);
        }
        row.SetNotifications(prefs with { Muted = prefs.Muted.Distinct().ToList() }, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        return await PrefsDtoAsync(uid, row.Notifications, row.TimeZoneId, ct);
    }

    public async Task SubscribeAsync(PushSubscribeRequest r, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var existing = await db.PushSubscriptions.FirstOrDefaultAsync(p => p.Endpoint == r.Endpoint, ct);
        if (existing is not null) existing.Rebind(uid, r.P256dh, r.Auth);
        else db.PushSubscriptions.Add(PushSubscription.Create(uid, r.Endpoint, r.P256dh, r.Auth, clock.UtcNow));
        // A user keeps at most 10 browsers; the oldest go first.
        var all = await db.PushSubscriptions.Where(p => p.UserId == uid).OrderByDescending(p => p.CreatedAt).ToListAsync(ct);
        foreach (var old in all.Skip(9)) db.PushSubscriptions.Remove(old);
        await db.SaveChangesAsync(ct);
    }

    public async Task UnsubscribeAsync(string endpoint, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var row = await db.PushSubscriptions.FirstOrDefaultAsync(p => p.Endpoint == endpoint && p.UserId == uid, ct);
        if (row is null) return;
        db.PushSubscriptions.Remove(row);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// The phone app has no push service (that needs a Firebase project), so it schedules local notifications for the next
    /// reminder and streak warning itself. The server says when, using the same rules as the web push.
    /// </summary>
    public async Task<IReadOnlyList<LocalScheduleItem>> LocalScheduleAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var row = await db.UserSettings.AsNoTracking().Where(s => s.UserId == uid).Select(s => new { s.Notifications, s.TimeZoneId }).FirstOrDefaultAsync(ct);
        var prefs = row?.Notifications ?? new NotificationPreferences();
        var tz = row?.TimeZoneId;
        var zone = LocalTime.Zone(tz);
        var now = clock.UtcNow;
        var local = LocalTime.Local(now, tz);
        var s = await settings.GetNotificationsAsync(ct);
        var lang = (await users.GetAsync(uid, ct))?.Language;
        var trainedToday = await TrainedOnAsync(uid, DateOnly.FromDateTime(local), tz, ct);
        var list = new List<LocalScheduleItem>();
        DateTimeOffset At(DateOnly day, int hour) =>
            new(TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(day.ToDateTime(new TimeOnly(hour, 0)), DateTimeKind.Unspecified), zone));

        var reminderHour = await ReminderHourAsync(uid, prefs, tz, s, ct);
        if (reminderHour is { } rh && prefs.Wants(NotificationTypes.Reminder))
        {
            var (title, body) = NotificationTexts.Render(lang, NotificationTypes.Reminder, new Dictionary<string, string>(), s.Texts);
            for (var d = 0; d < 7; d++)
            {
                var day = DateOnly.FromDateTime(local).AddDays(d);
                if (d == 0 && trainedToday) continue;
                var at = At(day, rh);
                if (at > now) list.Add(new LocalScheduleItem(NotificationTypes.Reminder, title, body, at, "/train"));
            }
        }
        if (prefs.Wants(NotificationTypes.StreakDanger))
        {
            var (title, body) = NotificationTexts.Render(lang, NotificationTypes.StreakDanger, new Dictionary<string, string> { ["days"] = "…" }, s.Texts);
            var day = DateOnly.FromDateTime(local).AddDays(trainedToday ? 1 : 0);
            var at = At(day, s.StreakWarningHour);
            if (at > now) list.Add(new LocalScheduleItem(NotificationTypes.StreakDanger, title, body.Replace(" …", "").Replace("…", ""), at, "/train"));
        }
        return list.OrderBy(i => i.At).ToList();
    }

    // ------------------------------------------------------------------------------------------------ shared helpers

    internal async Task<int?> ReminderHourAsync(Guid uid, NotificationPreferences prefs, string? tz, NotificationSettings s, CancellationToken ct)
    {
        switch (prefs.Reminder)
        {
            case ReminderMode.Off: return null;
            case ReminderMode.Fixed: return prefs.ReminderHour;
            default:
                var habit = await HabitHourAsync(uid, tz, s, ct);
                return habit is { } h ? HabitHour.ReminderHour(h) : s.ReminderFallbackHour;
        }
    }

    internal async Task<int?> HabitHourAsync(Guid uid, string? tz, NotificationSettings s, CancellationToken ct)
    {
        var since = clock.UtcNow.AddDays(-s.ReminderLookbackDays);
        var starts = await db.Workouts.AsNoTracking().Where(w => w.UserId == uid && w.DeletedAt == null && w.StartedAt >= since)
            .Select(w => new { w.StartedAt, w.TimeZoneId }).ToListAsync(ct);
        return HabitHour.From(starts.Select(w => LocalTime.Local(w.StartedAt, w.TimeZoneId ?? tz).Hour), s.ReminderMinWorkouts);
    }

    internal async Task<bool> TrainedOnAsync(Guid uid, DateOnly day, string? tz, CancellationToken ct)
    {
        var from = clock.UtcNow.AddDays(-2);
        var starts = await db.Workouts.AsNoTracking()
            .Where(w => w.UserId == uid && w.DeletedAt == null && w.StartedAt >= from && w.ReviewStatus != ReviewStatus.Rejected)
            .Select(w => new { w.StartedAt, w.TimeZoneId }).ToListAsync(ct);
        return starts.Any(w => LocalTime.Date(w.StartedAt, w.TimeZoneId ?? tz) == day);
    }

    private async Task<NotificationPrefsDto> PrefsDtoAsync(Guid uid, NotificationPreferences prefs, string? tz, CancellationToken ct)
    {
        var s = await settings.GetNotificationsAsync(ct);
        var habit = await HabitHourAsync(uid, tz, s, ct);
        var reminder = prefs.Reminder switch
        {
            ReminderMode.Fixed => prefs.ReminderHour,
            _ => habit is { } h ? HabitHour.ReminderHour(h) : s.ReminderFallbackHour,
        };
        return new NotificationPrefsDto(prefs, NotificationTypes.All, habit, reminder, push.PublicKey, s.StreakWarningHour);
    }

    public static NotificationDto ToDto(Notification n) => new(n.Id, n.Type, n.Title, n.Body, n.Link, n.CreatedAt, n.ReadAt is not null);
}
