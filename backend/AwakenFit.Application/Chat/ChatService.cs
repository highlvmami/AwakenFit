using AwakenFit.Application.Common;
using AwakenFit.Application.Notifications;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Social;
using AwakenFit.Domain;
using AwakenFit.Domain.Notifications;
using AwakenFit.Domain.Social;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Chat;

public sealed record MessageDto(Guid Id, Guid ConversationId, Guid SenderId, string? Text, DateTimeOffset SentAt, bool Removed);

public sealed record ConversationDto(Guid Id, UserCardDto Other, MessageDto? LastMessage, int Unread, DateTimeOffset LastMessageAt,
    DateTimeOffset? OtherReadAt, bool CanSend);

public sealed record MessagePageDto(IReadOnlyList<MessageDto> Items, bool HasMore, DateTimeOffset? OtherReadAt);

public sealed record SendMessageRequest(string Text);

public sealed record OpenConversationRequest(string? UserName, Guid? UserId);

public sealed record ReportMessageRequest(string Reason, string? Note);

public sealed record ChatInfoDto(int Unread, int MaxLength, IReadOnlyList<string> ReportReasons);

public interface IChatService
{
    Task<IReadOnlyList<ConversationDto>> ListAsync(CancellationToken ct = default);
    Task<ConversationDto> OpenAsync(OpenConversationRequest request, CancellationToken ct = default);
    Task<ConversationDto> GetAsync(Guid conversationId, CancellationToken ct = default);
    Task<MessagePageDto> MessagesAsync(Guid conversationId, DateTimeOffset? before, CancellationToken ct = default);
    Task<MessageDto> SendAsync(Guid conversationId, string text, CancellationToken ct = default);
    Task MarkReadAsync(Guid conversationId, CancellationToken ct = default);
    Task TypingAsync(Guid conversationId, CancellationToken ct = default);
    Task ReportAsync(Guid messageId, ReportMessageRequest request, CancellationToken ct = default);
    Task<ChatInfoDto> InfoAsync(CancellationToken ct = default);
}

/// <summary>
/// Private chat between friends (spec §9). Text is masked by the profanity filter (O7), encrypted at rest with AES-256-GCM and
/// delivered live over SignalR. Moderators can read conversations; every such view is audited (AdminModerationService).
/// </summary>
public sealed class ChatService(
    IAppDbContext db,
    ICurrentUser user,
    IClock clock,
    IUserDirectory users,
    ISystemSettingsService settings,
    IMessageCipher cipher,
    IFriendGraph graph,
    IProfanityService profanity,
    ISocialService social,
    IPresenceTracker presence,
    INotifier notifier,
    IRealtime realtime) : IChatService
{
    public async Task<IReadOnlyList<ConversationDto>> ListAsync(CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var convs = await db.Conversations.AsNoTracking().Include(c => c.Members)
            .Where(c => c.Kind == ConversationKind.Direct && c.Members.Any(m => m.UserId == me))
            .OrderByDescending(c => c.LastMessageAt).Take(100).ToListAsync(ct);
        return await ToDtosAsync(me, convs, ct);
    }

    public async Task<ConversationDto> OpenAsync(OpenConversationRequest r, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        Guid other;
        if (r.UserId is { } id) other = id;
        else
        {
            other = (await users.FindByUserNameAsync(r.UserName ?? "", ct))?.Id ?? throw new NotFoundException("User not found");
        }
        if (other == me) throw new DomainException("You cannot message yourself", "CHAT_SELF");
        var key = Conversation.DirectKeyOf(me, other);
        var conv = await db.Conversations.Include(c => c.Members).FirstOrDefaultAsync(c => c.DirectKey == key, ct);
        if (conv is null)
        {
            await EnsureCanSendAsync(me, other, ct);
            conv = Conversation.Direct(me, other, clock.UtcNow);
            db.Conversations.Add(conv);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                db.DiscardChanges();
                conv = await db.Conversations.Include(c => c.Members).FirstAsync(c => c.DirectKey == key, ct);
            }
        }
        return (await ToDtosAsync(me, [conv], ct))[0];
    }

    public async Task<ConversationDto> GetAsync(Guid conversationId, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var conv = await MemberConversationAsync(me, conversationId, ct);
        return (await ToDtosAsync(me, [conv], ct))[0];
    }

    public async Task<MessagePageDto> MessagesAsync(Guid conversationId, DateTimeOffset? before, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var conv = await MemberConversationAsync(me, conversationId, ct);
        var s = await settings.GetSocialAsync(ct);
        var q = db.ChatMessages.AsNoTracking().Where(m => m.ConversationId == conversationId);
        if (before is { } b) q = q.Where(m => m.SentAt < b);
        var rows = await q.OrderByDescending(m => m.SentAt).Take(s.MessagePageSize + 1).ToListAsync(ct);
        var other = conv.Members.FirstOrDefault(m => m.UserId != me);
        return new MessagePageDto(rows.Take(s.MessagePageSize).Reverse().Select(ToDto).ToList(), rows.Count > s.MessagePageSize, other?.LastReadAt);
    }

    public async Task<MessageDto> SendAsync(Guid conversationId, string text, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var conv = await db.Conversations.Include(c => c.Members).FirstOrDefaultAsync(c => c.Id == conversationId && c.Members.Any(m => m.UserId == me), ct)
            ?? throw new NotFoundException("Conversation not found");
        var others = conv.Members.Where(m => m.UserId != me).Select(m => m.UserId).ToList();
        // L4 — a guild room is open to its members (kept in step with the guild); a direct chat needs a friendship.
        if (conv.Kind == ConversationKind.Direct)
            foreach (var o in others) await EnsureCanSendAsync(me, o, ct);

        var s = await settings.GetSocialAsync(ct);
        var clean = (text ?? "").Trim();
        if (clean.Length == 0) throw new DomainException("Message is empty", "CHAT_EMPTY");
        if (clean.Length > s.MaxMessageLength) throw new DomainException($"At most {s.MaxMessageLength} characters", "CHAT_TOO_LONG");
        var now = clock.UtcNow;
        var minuteAgo = now.AddMinutes(-1);
        if (await db.ChatMessages.CountAsync(m => m.SenderId == me && m.SentAt >= minuteAgo, ct) >= s.MessagesPerMinute)
            throw new DomainException("Slow down a little", "CHAT_RATE_LIMIT");

        clean = (await profanity.GetAsync(ct)).Mask(clean);
        var message = ChatMessage.Create(conv.Id, me, cipher.Encrypt(clean), now);
        db.ChatMessages.Add(message);
        conv.Touch(now);
        conv.Members.First(m => m.UserId == me).MarkRead(now);
        await db.SaveChangesAsync(ct);

        var dto = new MessageDto(message.Id, conv.Id, me, clean, now, false);
        await realtime.ToUsersAsync(conv.Members.Select(m => m.UserId), RealtimeEvents.Message, dto, ct);
        // Guild rooms do not send a notice per message (too noisy); members see the unread count in the app.
        foreach (var o in others.Where(o => conv.Kind == ConversationKind.Direct && !presence.IsOnline(o)))
        {
            // One "new message" notice per unread conversation, not one per message.
            var link = $"/chat/{conv.Id}";
            if (await db.Notifications.AnyAsync(n => n.UserId == o && n.Type == NotificationTypes.Message && n.Link == link && n.ReadAt == null, ct))
                continue;
            await notifier.NotifyAsync(o, NotificationTypes.Message, new Dictionary<string, string> { ["user"] = user.UserName ?? "?" }, link, null, ct);
        }
        return dto;
    }

    public async Task MarkReadAsync(Guid conversationId, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var member = await db.ConversationMembers.FirstOrDefaultAsync(m => m.ConversationId == conversationId && m.UserId == me, ct)
            ?? throw new NotFoundException("Conversation not found");
        var now = clock.UtcNow;
        if (!member.MarkRead(now)) return;
        // Reading the chat also clears its "new message" notice.
        var link = $"/chat/{conversationId}";
        foreach (var n in await db.Notifications.Where(n => n.UserId == me && n.Link == link && n.ReadAt == null).ToListAsync(ct)) n.MarkRead(now);
        await db.SaveChangesAsync(ct);
        var others = await db.ConversationMembers.AsNoTracking().Where(m => m.ConversationId == conversationId && m.UserId != me)
            .Select(m => m.UserId).ToListAsync(ct);
        await realtime.ToUsersAsync(others, RealtimeEvents.Read, new { conversationId, userId = me, at = now }, ct);
    }

    public async Task TypingAsync(Guid conversationId, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var others = await db.ConversationMembers.AsNoTracking().Where(m => m.ConversationId == conversationId && m.UserId != me)
            .Select(m => m.UserId).ToListAsync(ct);
        if (!await db.ConversationMembers.AnyAsync(m => m.ConversationId == conversationId && m.UserId == me, ct)) return;
        await realtime.ToUsersAsync(others, RealtimeEvents.Typing, new { conversationId, userId = me }, ct);
    }

    public async Task ReportAsync(Guid messageId, ReportMessageRequest r, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var message = await db.ChatMessages.AsNoTracking().FirstOrDefaultAsync(m => m.Id == messageId, ct) ?? throw new NotFoundException("Message not found");
        if (!await db.ConversationMembers.AnyAsync(m => m.ConversationId == message.ConversationId && m.UserId == me, ct))
            throw new NotFoundException("Message not found");
        var s = await settings.GetSocialAsync(ct);
        if (!s.ReportReasons.Contains(r.Reason)) throw new DomainException("Unknown reason", "REPORT_INVALID");
        if (await db.MessageReports.AnyAsync(x => x.MessageId == messageId && x.ReporterId == me, ct))
            throw new DomainException("Already reported", "REPORT_EXISTS");
        db.MessageReports.Add(MessageReport.Create(message, me, r.Reason, r.Note, clock.UtcNow));
        await db.SaveChangesAsync(ct);
    }

    public async Task<ChatInfoDto> InfoAsync(CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var s = await settings.GetSocialAsync(ct);
        var unread = await UnreadCountsAsync(me, null, ct);
        return new ChatInfoDto(unread.Values.Count(v => v > 0), s.MaxMessageLength, s.ReportReasons);
    }

    // ------------------------------------------------------------------------------------------------ internals

    private async Task EnsureCanSendAsync(Guid me, Guid other, CancellationToken ct)
    {
        if (await graph.BlockedEitherWayAsync(me, other, ct)) throw new ForbiddenAppException("CHAT_BLOCKED", "You cannot message this user");
        if (!await graph.AreFriendsAsync(me, other, ct)) throw new ForbiddenAppException("CHAT_NOT_FRIENDS", "You can only message friends");
    }

    private async Task<Conversation> MemberConversationAsync(Guid me, Guid id, CancellationToken ct) =>
        await db.Conversations.AsNoTracking().Include(c => c.Members).FirstOrDefaultAsync(c => c.Id == id && c.Members.Any(m => m.UserId == me), ct)
        ?? throw new NotFoundException("Conversation not found");

    private async Task<Dictionary<Guid, int>> UnreadCountsAsync(Guid me, IReadOnlyCollection<Guid>? ids, CancellationToken ct)
    {
        var q = from m in db.ConversationMembers.AsNoTracking()
                where m.UserId == me
                join msg in db.ChatMessages.AsNoTracking() on m.ConversationId equals msg.ConversationId
                where msg.SenderId != me && (m.LastReadAt == null || msg.SentAt > m.LastReadAt)
                select msg.ConversationId;
        if (ids is not null) q = q.Where(c => ids.Contains(c));
        return await q.GroupBy(c => c).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
    }

    private async Task<List<ConversationDto>> ToDtosAsync(Guid me, IReadOnlyList<Conversation> convs, CancellationToken ct)
    {
        var otherIds = convs.Select(c => c.Members.FirstOrDefault(m => m.UserId != me)?.UserId ?? me).Distinct().ToList();
        var cards = await social.CardsAsync(me, otherIds, ct);
        var ids = convs.Select(c => c.Id).ToList();
        var unread = await UnreadCountsAsync(me, ids, ct);
        var lastIds = await db.ChatMessages.AsNoTracking().Where(m => ids.Contains(m.ConversationId))
            .GroupBy(m => m.ConversationId).Select(g => g.OrderByDescending(m => m.SentAt).Select(m => m.Id).First()).ToListAsync(ct);
        var last = await db.ChatMessages.AsNoTracking().Where(m => lastIds.Contains(m.Id)).ToDictionaryAsync(m => m.ConversationId, ct);
        var friends = (await graph.FriendIdsAsync(me, ct)).ToHashSet();
        var list = new List<ConversationDto>();
        foreach (var c in convs)
        {
            var other = c.Members.FirstOrDefault(m => m.UserId != me);
            if (other is null || !cards.TryGetValue(other.UserId, out var card)) continue;
            list.Add(new ConversationDto(c.Id, card, last.TryGetValue(c.Id, out var lm) ? ToDto(lm) : null, unread.GetValueOrDefault(c.Id),
                c.LastMessageAt, other.LastReadAt, friends.Contains(other.UserId) && card.Relation == Relations.Friend));
        }
        return list;
    }

    private MessageDto ToDto(ChatMessage m) =>
        new(m.Id, m.ConversationId, m.SenderId, m.RemovedAt is null ? cipher.Decrypt(m.Encrypted) : null, m.SentAt, m.RemovedAt is not null);
}
