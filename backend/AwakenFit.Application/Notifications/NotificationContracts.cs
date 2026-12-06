using AwakenFit.Domain.Notifications;

namespace AwakenFit.Application.Notifications;

public sealed record NotificationDto(Guid Id, string Type, string Title, string Body, string? Link, DateTimeOffset CreatedAt, bool Read);

public sealed record NotificationListDto(IReadOnlyList<NotificationDto> Items, int Unread, bool HasMore);

/// <summary>The settings screen: preferences, every type, the computed habit hour and the Web Push public key.</summary>
public sealed record NotificationPrefsDto(NotificationPreferences Preferences, IReadOnlyList<string> Types, int? HabitHour, int ReminderHour,
    string? VapidPublicKey, int StreakWarningHour);

public sealed record PushSubscribeRequest(string Endpoint, string P256dh, string Auth);

/// <summary>For the APK: local notifications scheduled on the phone (no push service there).</summary>
public sealed record LocalScheduleItem(string Type, string Title, string Body, DateTimeOffset At, string? Link);

public sealed record MarkReadRequest(List<Guid>? Ids);

public sealed record PushMessage(string Title, string Body, string? Link, string Tag);

public enum PushResult { Sent, Gone, Failed }

/// <summary>Sends one Web Push message (RFC 8291 encryption, RFC 8292 VAPID) to one browser.</summary>
public interface IPushSender
{
    string? PublicKey { get; }
    Task<PushResult> SendAsync(PushSubscription subscription, PushMessage message, CancellationToken ct = default);
}

/// <summary>Used when push is not configured.</summary>
public sealed class NullPushSender : IPushSender
{
    public string? PublicKey => null;
    public Task<PushResult> SendAsync(PushSubscription subscription, PushMessage message, CancellationToken ct = default) =>
        Task.FromResult(PushResult.Failed);
}

public sealed record AdminNotificationStatsDto(int Last24h, int Unread, int PushPending, int PushSent24h, int Subscriptions,
    IReadOnlyDictionary<string, int> ByType);

public sealed record NotificationTextDto(string Lang, string Type, string DefaultTitle, string DefaultBody, string? Title, string? Body);

public sealed record AdminNotificationsDto(NotificationSettings Settings, IReadOnlyList<NotificationTextDto> Texts, AdminNotificationStatsDto Stats,
    bool PushConfigured);

public sealed record AdminTestNotification(Guid UserId, string Title, string Body);
