using AwakenFit.Application.Auditing;
using AwakenFit.Application.Chat;
using AwakenFit.Application.Common;
using AwakenFit.Application.Notifications;
using AwakenFit.Application.Settings;
using AwakenFit.Domain;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Notifications;
using AwakenFit.Domain.Social;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Social;

public sealed record ReportDto(Guid Id, string Reason, string? Note, ReportStatus Status, DateTimeOffset CreatedAt, Guid ConversationId, Guid MessageId,
    Guid ReporterId, string Reporter, Guid ReportedUserId, string ReportedUser, int ReportsAgainstUser, string? Resolution, DateTimeOffset? ResolvedAt);

public sealed record ResolveReportRequest(ReportStatus Status, string? Resolution, bool RemoveMessage);

public sealed record ModerationMessageDto(Guid Id, Guid SenderId, string Sender, string? Text, DateTimeOffset SentAt, bool Removed, bool Reported);

/// <summary>A decrypted conversation for moderators; building it writes an audit entry.</summary>
public sealed record ModerationConversationDto(Guid Id, IReadOnlyList<string> Members, IReadOnlyList<ModerationMessageDto> Messages, bool HasMore);

public sealed record AdminConversationSummaryDto(Guid Id, string Other, int Messages, DateTimeOffset LastMessageAt);

public sealed record SocialDashboardDto(int Users, int Friendships, int PendingRequests, int Blocks, int Messages24h, int Conversations,
    int OpenReports, int OnlineNow, int FeedItems24h, int Reactions24h, int Invited, int InvitesRewarded, AdminNotificationStatsDto Notifications);

public sealed record ProfanityTestRequest(string Text);

public sealed record ProfanityTestDto(string Masked, bool Contains, bool OffensiveName, string Normalized);

public interface IAdminSocialService
{
    Task<SocialDashboardDto> DashboardAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ReportDto>> ReportsAsync(ReportStatus? status, CancellationToken ct = default);
    Task<ReportDto> ResolveAsync(Guid reportId, ResolveReportRequest request, CancellationToken ct = default);
    Task<ModerationConversationDto> ConversationAsync(Guid conversationId, DateTimeOffset? before, string reason, CancellationToken ct = default);
    Task<IReadOnlyList<AdminConversationSummaryDto>> UserConversationsAsync(Guid userId, CancellationToken ct = default);
    Task RemoveMessageAsync(Guid messageId, CancellationToken ct = default);
    Task<SocialSettings> GetSettingsAsync(CancellationToken ct = default);
    Task<SocialSettings> SaveSettingsAsync(SocialSettings value, CancellationToken ct = default);
    Task<ProfanitySettings> GetProfanityAsync(CancellationToken ct = default);
    Task<ProfanitySettings> SaveProfanityAsync(ProfanitySettings value, CancellationToken ct = default);
    Task<ProfanityTestDto> TestProfanityAsync(string text, CancellationToken ct = default);
    Task<AdminNotificationsDto> GetNotificationsAsync(CancellationToken ct = default);
    Task<AdminNotificationsDto> SaveNotificationsAsync(NotificationSettings value, CancellationToken ct = default);
    Task<bool> SendTestAsync(AdminTestNotification request, CancellationToken ct = default);
}

/// <summary>Moderation (reports, audited chat viewing) and the admin screens of the social features.</summary>
public sealed class AdminSocialService(
    IAppDbContext db,
    ICurrentUser user,
    IClock clock,
    IUserDirectory users,
    ISystemSettingsService settings,
    IAuditService audit,
    IMessageCipher cipher,
    IProfanityService profanity,
    IPresenceTracker presence,
    INotifier notifier,
    IPushSender push) : IAdminSocialService
{
    public const int ModerationPage = 60;

    public async Task<SocialDashboardDto> DashboardAsync(CancellationToken ct = default)
    {
        var day = clock.UtcNow.AddDays(-1);
        return new SocialDashboardDto(
            (await users.ListActiveAsync(ct)).Count,
            await db.Friendships.CountAsync(f => f.Status == FriendshipStatus.Accepted, ct),
            await db.Friendships.CountAsync(f => f.Status == FriendshipStatus.Pending, ct),
            await db.UserBlocks.CountAsync(ct),
            await db.ChatMessages.CountAsync(m => m.SentAt >= day, ct),
            await db.Conversations.CountAsync(ct),
            await db.MessageReports.CountAsync(r => r.Status == ReportStatus.Open, ct),
            presence.OnlineCount,
            await db.FeedEvents.CountAsync(e => e.CreatedAt >= day, ct),
            await db.FeedReactions.CountAsync(r => r.CreatedAt >= day, ct),
            await db.UserProfiles.CountAsync(p => p.InvitedById != null, ct),
            await db.UserProfiles.CountAsync(p => p.InviteRewardedAt != null, ct),
            await NotificationStatsAsync(ct));
    }

    public async Task<IReadOnlyList<ReportDto>> ReportsAsync(ReportStatus? status, CancellationToken ct = default)
    {
        var q = db.MessageReports.AsNoTracking();
        if (status is { } s) q = q.Where(r => r.Status == s);
        var rows = await q.OrderBy(r => r.Status).ThenByDescending(r => r.CreatedAt).Take(200).ToListAsync(ct);
        return await ToDtosAsync(rows, ct);
    }

    public async Task<ReportDto> ResolveAsync(Guid reportId, ResolveReportRequest r, CancellationToken ct = default)
    {
        var report = await db.MessageReports.FirstOrDefaultAsync(x => x.Id == reportId, ct) ?? throw new NotFoundException("Report not found");
        var before = new { report.Status, report.Resolution };
        report.Resolve(r.Status, user.RequireUserId(), r.Resolution, clock.UtcNow);
        if (r.RemoveMessage)
        {
            var msg = await db.ChatMessages.FirstOrDefaultAsync(m => m.Id == report.MessageId, ct);
            if (msg is not null && msg.RemovedAt is null)
            {
                msg.Remove(clock.UtcNow);
                audit.Record(AuditActions.MessageRemoved, nameof(ChatMessage), msg.Id.ToString(), null, new { msg.ConversationId, reportId });
            }
        }
        audit.Record(AuditActions.ReportResolved, nameof(MessageReport), report.Id.ToString(), before,
            new { report.Status, report.Resolution, r.RemoveMessage });
        await db.SaveChangesAsync(ct);
        return (await ToDtosAsync([report], ct))[0];
    }

    public async Task<ModerationConversationDto> ConversationAsync(Guid conversationId, DateTimeOffset? before, string reason, CancellationToken ct = default)
    {
        var conv = await db.Conversations.AsNoTracking().Include(c => c.Members).FirstOrDefaultAsync(c => c.Id == conversationId, ct)
            ?? throw new NotFoundException("Conversation not found");
        var q = db.ChatMessages.AsNoTracking().Where(m => m.ConversationId == conversationId);
        if (before is { } b) q = q.Where(m => m.SentAt < b);
        var rows = await q.OrderByDescending(m => m.SentAt).Take(ModerationPage + 1).ToListAsync(ct);
        var page = rows.Take(ModerationPage).Reverse().ToList();
        // Guild rooms: people who wrote and left the guild still get a name.
        var names = await users.GetUserNamesAsync(conv.Members.Select(m => m.UserId).Concat(page.Select(m => m.SenderId)).Distinct(), ct);
        var ids = page.Select(m => m.Id).ToList();
        var reported = (await db.MessageReports.AsNoTracking().Where(r => ids.Contains(r.MessageId)).Select(r => r.MessageId).ToListAsync(ct)).ToHashSet();

        // Spec §9 — every view of decrypted messages is written to the append-only audit log: who, when, which conversation.
        audit.Record(AuditActions.ChatViewed, nameof(Conversation), conversationId.ToString(), null, new
        {
            members = names.Values, messages = page.Count, from = page.FirstOrDefault()?.SentAt, to = page.LastOrDefault()?.SentAt,
            reason = string.IsNullOrWhiteSpace(reason) ? "moderation" : reason.Trim()[..Math.Min(reason.Trim().Length, 200)],
        });
        await db.SaveChangesAsync(ct);

        return new ModerationConversationDto(conversationId, names.Values.ToList(), page.Select(m => new ModerationMessageDto(m.Id, m.SenderId,
            names.GetValueOrDefault(m.SenderId, "?"), m.RemovedAt is null ? cipher.Decrypt(m.Encrypted) : null, m.SentAt, m.RemovedAt is not null,
            reported.Contains(m.Id))).ToList(), rows.Count > ModerationPage);
    }

    public async Task<IReadOnlyList<AdminConversationSummaryDto>> UserConversationsAsync(Guid userId, CancellationToken ct = default)
    {
        // Metadata only: no message text, so no audit entry.
        var convs = await db.Conversations.AsNoTracking().Include(c => c.Members).Where(c => c.Members.Any(m => m.UserId == userId))
            .OrderByDescending(c => c.LastMessageAt).Take(100).ToListAsync(ct);
        var ids = convs.Select(c => c.Id).ToList();
        var counts = await db.ChatMessages.AsNoTracking().Where(m => ids.Contains(m.ConversationId)).GroupBy(m => m.ConversationId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var names = await users.GetUserNamesAsync(convs.SelectMany(c => c.Members.Select(m => m.UserId)), ct);
        return convs.Select(c => new AdminConversationSummaryDto(c.Id,
            string.Join(", ", c.Members.Where(m => m.UserId != userId).Select(m => names.GetValueOrDefault(m.UserId, "?"))),
            counts.GetValueOrDefault(c.Id), c.LastMessageAt)).ToList();
    }

    public async Task RemoveMessageAsync(Guid messageId, CancellationToken ct = default)
    {
        var msg = await db.ChatMessages.FirstOrDefaultAsync(m => m.Id == messageId, ct) ?? throw new NotFoundException("Message not found");
        if (msg.RemovedAt is not null) return;
        msg.Remove(clock.UtcNow);
        audit.Record(AuditActions.MessageRemoved, nameof(ChatMessage), msg.Id.ToString(), null, new { msg.ConversationId });
        await db.SaveChangesAsync(ct);
    }

    public Task<SocialSettings> GetSettingsAsync(CancellationToken ct = default) => settings.GetSocialAsync(ct);

    public Task<SocialSettings> SaveSettingsAsync(SocialSettings value, CancellationToken ct = default) => settings.UpdateSocialAsync(value, ct);

    public Task<ProfanitySettings> GetProfanityAsync(CancellationToken ct = default) => settings.GetProfanityAsync(ct);

    public Task<ProfanitySettings> SaveProfanityAsync(ProfanitySettings value, CancellationToken ct = default) =>
        settings.UpdateProfanityAsync(new ProfanitySettings
        {
            Enabled = value.Enabled,
            Words = value.Words.Select(w => w.Trim()).Where(w => w.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
        }, ct);

    public async Task<ProfanityTestDto> TestProfanityAsync(string text, CancellationToken ct = default)
    {
        var f = await profanity.GetAsync(ct);
        var t = text ?? "";
        return new ProfanityTestDto(f.Mask(t), f.ContainsProfanity(t), f.IsOffensiveName(t), ProfanityFilter.Normalize(t));
    }

    public async Task<AdminNotificationsDto> GetNotificationsAsync(CancellationToken ct = default)
    {
        var s = await settings.GetNotificationsAsync(ct);
        return new AdminNotificationsDto(s, Texts(s), await NotificationStatsAsync(ct), push.PublicKey is not null);
    }

    public async Task<AdminNotificationsDto> SaveNotificationsAsync(NotificationSettings value, CancellationToken ct = default)
    {
        // Empty overrides fall back to the built-in text, so they are not stored.
        var clean = new NotificationSettings
        {
            StreakWarningHour = value.StreakWarningHour, WeeklySummaryDay = value.WeeklySummaryDay, WeeklySummaryHour = value.WeeklySummaryHour,
            NewBossHour = value.NewBossHour, ReminderLookbackDays = value.ReminderLookbackDays, ReminderMinWorkouts = value.ReminderMinWorkouts,
            ReminderFallbackHour = value.ReminderFallbackHour, KeepDays = value.KeepDays,
            Texts = value.Texts.Where(kv => !string.IsNullOrWhiteSpace(kv.Value)).ToDictionary(kv => kv.Key, kv => kv.Value.Trim()),
        };
        var saved = await settings.UpdateNotificationsAsync(clean, ct);
        return new AdminNotificationsDto(saved, Texts(saved), await NotificationStatsAsync(ct), push.PublicKey is not null);
    }

    public async Task<bool> SendTestAsync(AdminTestNotification r, CancellationToken ct = default)
    {
        if (await users.GetAsync(r.UserId, ct) is null) throw new NotFoundException("User not found");
        if (string.IsNullOrWhiteSpace(r.Title) || r.Title.Length > 100 || (r.Body ?? "").Length > 300)
            throw new DomainException("Title 1-100, body up to 300 characters", "NOTIFY_INVALID");
        audit.Record(AuditActions.NotificationSent, "Notification", r.UserId.ToString(), null, new { r.Title, r.Body });
        await db.SaveChangesAsync(ct);
        return await notifier.NotifyAsync(r.UserId, NotificationTypes.System,
            new Dictionary<string, string> { ["title"] = r.Title.Trim(), ["body"] = (r.Body ?? "").Trim() }, "/notifications", null, ct);
    }

    private static List<NotificationTextDto> Texts(NotificationSettings s) =>
        NotificationTexts.Languages.SelectMany(lang => NotificationTexts.Keys.Select(type =>
        {
            var (title, body) = NotificationTexts.Default(lang, type);
            return new NotificationTextDto(lang, type, title, body, s.Texts.GetValueOrDefault($"{lang}.{type}.title"),
                s.Texts.GetValueOrDefault($"{lang}.{type}.body"));
        })).ToList();

    private async Task<AdminNotificationStatsDto> NotificationStatsAsync(CancellationToken ct)
    {
        var day = clock.UtcNow.AddDays(-1);
        var byType = await db.Notifications.AsNoTracking().Where(n => n.CreatedAt >= day).GroupBy(n => n.Type)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        return new AdminNotificationStatsDto(byType.Values.Sum(), await db.Notifications.CountAsync(n => n.ReadAt == null, ct),
            await db.Notifications.CountAsync(n => n.PushedAt == null && !n.PushSkipped, ct),
            await db.Notifications.CountAsync(n => n.PushedAt >= day, ct), await db.PushSubscriptions.CountAsync(ct), byType);
    }

    private async Task<List<ReportDto>> ToDtosAsync(IReadOnlyList<MessageReport> rows, CancellationToken ct)
    {
        var names = await users.GetUserNamesAsync(rows.SelectMany(r => new[] { r.ReporterId, r.ReportedUserId }), ct);
        var reportedIds = rows.Select(r => r.ReportedUserId).Distinct().ToList();
        var counts = await db.MessageReports.AsNoTracking().Where(r => reportedIds.Contains(r.ReportedUserId)).GroupBy(r => r.ReportedUserId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        return rows.Select(r => new ReportDto(r.Id, r.Reason, r.Note, r.Status, r.CreatedAt, r.ConversationId, r.MessageId, r.ReporterId,
            names.GetValueOrDefault(r.ReporterId, "?"), r.ReportedUserId, names.GetValueOrDefault(r.ReportedUserId, "?"),
            counts.GetValueOrDefault(r.ReportedUserId), r.Resolution, r.ResolvedAt)).ToList();
    }
}
