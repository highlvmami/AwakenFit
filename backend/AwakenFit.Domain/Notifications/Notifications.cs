namespace AwakenFit.Domain.Notifications;

/// <summary>G2 — notification types. Each one can be turned off by the user.</summary>
public static class NotificationTypes
{
    public const string StreakDanger = "streak-danger";
    public const string Penalty = "penalty";
    public const string NewBoss = "new-boss";
    public const string FriendRequest = "friend-request";
    public const string FriendAccepted = "friend-accepted";
    public const string Message = "message";
    public const string Reaction = "reaction";
    public const string Event = "event";
    public const string Reminder = "reminder";
    public const string WeeklySummary = "weekly-summary";
    public const string InviteReward = "invite-reward";
    /// <summary>Stage 10 types.</summary>
    public const string Challenge = "challenge";
    public const string Raid = "raid";
    public const string Guild = "guild";
    public const string WorldBoss = "world-boss";
    public const string Pvp = "pvp";
    public const string Tag = "tag";
    public const string Partner = "partner";
    public const string System = "system";
    /// <summary>Stage 13 — admin announcements (P1) and support ticket updates (P4).</summary>
    public const string Announcement = "announcement";
    public const string Support = "support";

    public static readonly IReadOnlyList<string> All =
        [StreakDanger, Penalty, NewBoss, FriendRequest, FriendAccepted, Message, Reaction, Event, Reminder, WeeklySummary, InviteReward, Challenge, Raid, Guild, WorldBoss, Pvp, Tag, Partner, System, Announcement, Support];

    /// <summary>N2 — time-critical types still go out during quiet hours.</summary>
    public static bool IsUrgent(string type) => type is StreakDanger;

    public static bool IsKnown(string type) => All.Contains(type);
}

/// <summary>N1 — when the daily training reminder fires.</summary>
public enum ReminderMode { Smart, Fixed, Off }

/// <summary>Per-user notification choices (G2, N1, N2), stored with the user's settings.</summary>
public sealed record NotificationPreferences
{
    /// <summary>Types the user turned off.</summary>
    public List<string> Muted { get; init; } = new();
    public bool QuietHours { get; init; } = true;
    public int QuietFrom { get; init; } = 23;
    public int QuietUntil { get; init; } = 8;
    public ReminderMode Reminder { get; init; } = ReminderMode.Smart;
    /// <summary>Hour for <see cref="ReminderMode.Fixed"/> (local time).</summary>
    public int ReminderHour { get; init; } = 18;
    public bool Push { get; init; } = true;

    public void Validate()
    {
        if (QuietFrom is < 0 or > 23 || QuietUntil is < 0 or > 23 || ReminderHour is < 0 or > 23)
            throw new DomainException("Hours must be 0-23", "NOTIFY_INVALID");
        if (Muted.Any(m => !NotificationTypes.IsKnown(m))) throw new DomainException("Unknown notification type", "NOTIFY_INVALID");
    }

    public bool Wants(string type) => !Muted.Contains(type);
}

public static class QuietHours
{
    /// <summary>True when the local hour is inside [from, until), which may wrap past midnight (23 → 8).</summary>
    public static bool IsQuiet(int hour, int from, int until) =>
        from == until ? false : from < until ? hour >= from && hour < until : hour >= from || hour < until;

    /// <summary>The first local moment at or after <paramref name="local"/> outside quiet hours.</summary>
    public static DateTime NextAllowed(DateTime local, int from, int until)
    {
        if (!IsQuiet(local.Hour, from, until)) return local;
        var end = local.Date.AddHours(until);
        return end > local ? end : end.AddDays(1);
    }
}

/// <summary>N1 — the "habit hour": the hour the user usually starts training.</summary>
public static class HabitHour
{
    /// <summary>
    /// The most common local start hour among recent workouts (ties go to the earlier hour), or null with too little history.
    /// The reminder fires an hour before it, so there is time to get ready.
    /// </summary>
    public static int? From(IEnumerable<int> localStartHours, int minWorkouts)
    {
        var hours = localStartHours.ToList();
        if (hours.Count < Math.Max(1, minWorkouts)) return null;
        return hours.GroupBy(h => h).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;
    }

    public static int ReminderHour(int habitHour) => (habitHour + 23) % 24;
}

/// <summary>An in-app notification; a push copy is sent when the user allows it and it is not quiet time.</summary>
public class Notification
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public string Type { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string Body { get; private set; } = string.Empty;
    /// <summary>In-app link opened on tap.</summary>
    public string? Link { get; private set; }
    /// <summary>Stops repeats, e.g. "streak:2026-12-07". Unique per user.</summary>
    public string? DedupKey { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    /// <summary>N2 — the push copy waits until quiet hours end.</summary>
    public DateTimeOffset DeliverAfter { get; private set; }
    public DateTimeOffset? PushedAt { get; private set; }
    public bool PushSkipped { get; private set; }
    public DateTimeOffset? ReadAt { get; private set; }

    private Notification() { }

    public static Notification Create(Guid userId, string type, string title, string body, string? link, string? dedupKey,
        DateTimeOffset now, DateTimeOffset deliverAfter) => new()
    {
        UserId = userId, Type = type, Title = title.Length > 140 ? title[..140] : title, Body = body.Length > 500 ? body[..500] : body,
        Link = link, DedupKey = dedupKey, CreatedAt = now, DeliverAfter = deliverAfter < now ? now : deliverAfter,
    };

    public void MarkRead(DateTimeOffset now) => ReadAt ??= now;
    public void MarkPushed(DateTimeOffset now) => PushedAt ??= now;
    public void SkipPush() => PushSkipped = true;
}

/// <summary>A browser's Web Push subscription (endpoint and keys from PushManager.subscribe).</summary>
public class PushSubscription
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public string Endpoint { get; private set; } = string.Empty;
    public string P256dh { get; private set; } = string.Empty;
    public string Auth { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? LastUsedAt { get; private set; }
    public int Failures { get; private set; }

    private PushSubscription() { }

    public static PushSubscription Create(Guid userId, string endpoint, string p256dh, string auth, DateTimeOffset now)
    {
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != "https" || endpoint.Length > 1000)
            throw new DomainException("Invalid push endpoint", "PUSH_INVALID");
        if (string.IsNullOrWhiteSpace(p256dh) || p256dh.Length > 200 || string.IsNullOrWhiteSpace(auth) || auth.Length > 100)
            throw new DomainException("Invalid push keys", "PUSH_INVALID");
        return new PushSubscription { UserId = userId, Endpoint = endpoint, P256dh = p256dh, Auth = auth, CreatedAt = now };
    }

    public void Rebind(Guid userId, string p256dh, string auth)
    {
        UserId = userId;
        P256dh = p256dh;
        Auth = auth;
        Failures = 0;
    }

    public void Succeeded(DateTimeOffset now)
    {
        LastUsedAt = now;
        Failures = 0;
    }

    public void Failed() => Failures++;
}

/// <summary>Admin-editable timing of the scheduled notifications and text overrides (N3).</summary>
public sealed class NotificationSettings
{
    public const string SettingKey = "notifications";

    /// <summary>Local hour after which "your streak ends tonight" is sent if the user has not trained today.</summary>
    public int StreakWarningHour { get; init; } = 20;
    /// <summary>N4 — weekly summary: day (0 = Sunday) and local hour.</summary>
    public int WeeklySummaryDay { get; init; } = 0;
    public int WeeklySummaryHour { get; init; } = 19;
    /// <summary>Local hour of the Monday "new boss" notice.</summary>
    public int NewBossHour { get; init; } = 9;
    /// <summary>N1 — days of history and minimum workouts for the smart reminder.</summary>
    public int ReminderLookbackDays { get; init; } = 30;
    public int ReminderMinWorkouts { get; init; } = 3;
    /// <summary>Used when the user has too little history for a habit hour.</summary>
    public int ReminderFallbackHour { get; init; } = 18;
    /// <summary>Notifications older than this many days are deleted.</summary>
    public int KeepDays { get; init; } = 60;
    /// <summary>
    /// N3 — overrides of the built-in texts: "{lang}.{type}.title" / "{lang}.{type}.body" → text with {placeholders}.
    /// </summary>
    public Dictionary<string, string> Texts { get; init; } = new();

    public void Validate()
    {
        if (StreakWarningHour is < 0 or > 23 || WeeklySummaryHour is < 0 or > 23 || NewBossHour is < 0 or > 23 || ReminderFallbackHour is < 0 or > 23)
            throw new DomainException("Hours must be 0-23", "NOTIFY_INVALID");
        if (WeeklySummaryDay is < 0 or > 6) throw new DomainException("Day must be 0-6", "NOTIFY_INVALID");
        if (ReminderLookbackDays is < 7 or > 365 || ReminderMinWorkouts is < 1 or > 50 || KeepDays is < 7 or > 365)
            throw new DomainException("Reminder history 7-365 days, 1-50 workouts; keep 7-365 days", "NOTIFY_INVALID");
        if (Texts.Count > 200 || Texts.Any(kv => kv.Key.Length > 80 || kv.Value.Length > 500))
            throw new DomainException("Too many or too long texts", "NOTIFY_INVALID");
    }
}
