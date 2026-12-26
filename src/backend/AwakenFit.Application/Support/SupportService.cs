using AwakenFit.Application.Auditing;
using AwakenFit.Application.Body;
using AwakenFit.Application.Common;
using AwakenFit.Application.Notifications;
using AwakenFit.Application.Photos;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Social;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Notifications;
using AwakenFit.Domain.Support;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Support;

public sealed record CreateTicketRequest(TicketKind Kind, string Subject, string Body, string? Page, string? AppVersion, string? Platform);

public sealed record TicketReplyRequest(string Body);

public sealed record TicketStatusRequest(TicketStatus Status);

public sealed record TicketMessageDto(Guid Id, bool FromStaff, string Author, string Body, DateTimeOffset CreatedAt);

public sealed record TicketSummaryDto(Guid Id, TicketKind Kind, string Subject, TicketStatus Status, bool Unread, bool HasScreenshot,
    int Messages, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, Guid UserId, string UserName);

public sealed record TicketDto(Guid Id, TicketKind Kind, string Subject, TicketStatus Status, bool HasScreenshot, string? Page, string? AppVersion,
    string? Platform, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, Guid UserId, string UserName, IReadOnlyList<TicketMessageDto> Messages);

public sealed record AdminTicketQuery(TicketStatus? Status = null, TicketKind? Kind = null, string? Search = null, int Page = 1, int PageSize = 25);

/// <summary>P4 — "report a bug / suggest something" for users.</summary>
public interface ISupportService
{
    Task<TicketDto> CreateAsync(CreateTicketRequest request, Stream? screenshot, long screenshotLength, CancellationToken ct = default);
    Task<IReadOnlyList<TicketSummaryDto>> MineAsync(CancellationToken ct = default);
    Task<TicketDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<TicketDto> ReplyAsync(Guid id, TicketReplyRequest request, CancellationToken ct = default);
    Task<byte[]> ScreenshotAsync(Guid id, CancellationToken ct = default);
}

/// <summary>P4 — the staff side: list, read, reply, change status.</summary>
public interface IAdminSupportService
{
    Task<PagedResult<TicketSummaryDto>> ListAsync(AdminTicketQuery query, CancellationToken ct = default);
    Task<TicketDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<TicketDto> ReplyAsync(Guid id, TicketReplyRequest request, CancellationToken ct = default);
    Task<TicketDto> SetStatusAsync(Guid id, TicketStatusRequest request, CancellationToken ct = default);
    Task<byte[]> ScreenshotAsync(Guid id, CancellationToken ct = default);
}

public sealed class SupportService(
    IAppDbContext db,
    ICurrentUser user,
    IClock clock,
    ISystemSettingsService settings,
    IUserDirectory users,
    IImageProcessor images,
    IFileStorage storage,
    IBlobCipher cipher,
    INotifier notifier,
    IRealtime realtime,
    IAuditService audit) : ISupportService, IAdminSupportService
{
    // ------------------------------------------------------------------------------------------------ user

    public async Task<TicketDto> CreateAsync(CreateTicketRequest request, Stream? screenshot, long screenshotLength, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var s = (await settings.GetAdminOpsAsync(ct)).Support;
        if (!s.Enabled) throw new ForbiddenAppException("SUPPORT_DISABLED", "Support tickets are turned off");
        var now = clock.UtcNow;
        var dayAgo = now.AddDays(-1);
        if (await db.SupportTickets.CountAsync(t => t.UserId == me && t.Status != TicketStatus.Solved, ct) >= s.MaxOpenTickets)
            throw new ValidationAppException("SUPPORT_TOO_MANY_OPEN", $"You can have at most {s.MaxOpenTickets} open tickets");
        if (await db.SupportTickets.CountAsync(t => t.UserId == me && t.CreatedAt >= dayAgo, ct) >= s.MaxTicketsPerDay)
            throw new ValidationAppException("SUPPORT_DAILY_LIMIT", "Too many tickets today");

        var ticket = SupportTicket.Create(me, request.Kind, request.Subject ?? "", request.Body ?? "", request.Page, request.AppVersion, request.Platform, now);
        string? path = null;
        if (screenshot is not null && screenshotLength > 0)
        {
            var maxBytes = s.ScreenshotMaxMegabytes * 1024L * 1024L;
            if (screenshotLength > maxBytes) throw new ValidationAppException("PHOTO_TOO_LARGE", $"Screenshot must be at most {s.ScreenshotMaxMegabytes} MB");
            using var buffer = new MemoryStream();
            await screenshot.CopyToAsync(buffer, ct);
            if (buffer.Length > maxBytes) throw new ValidationAppException("PHOTO_TOO_LARGE", $"Screenshot must be at most {s.ScreenshotMaxMegabytes} MB");
            // Re-encoding drops metadata; the file is encrypted at rest like progress photos (it can show personal data).
            var processed = images.Process(buffer.ToArray(), s.ScreenshotMaxDimension, s.ScreenshotJpegQuality);
            var blob = cipher.Encrypt(processed.Jpeg, Context(ticket.Id));
            path = $"support/{me:N}/{ticket.Id:N}.bin";
            await storage.SaveAsync(path, blob.Cipher, ct);
            ticket.AttachScreenshot(path, blob.Nonce, blob.Tag, blob.KeyVersion);
        }
        db.SupportTickets.Add(ticket);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            if (path is not null) await storage.DeleteAsync(path, ct);
            throw;
        }
        return await BuildAsync(ticket, ct);
    }

    public async Task<IReadOnlyList<TicketSummaryDto>> MineAsync(CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var rows = await db.SupportTickets.AsNoTracking().Where(t => t.UserId == me).OrderByDescending(t => t.UpdatedAt).Take(100).ToListAsync(ct);
        return await SummariesAsync(rows, staffView: false, ct);
    }

    async Task<TicketDto> ISupportService.GetAsync(Guid id, CancellationToken ct)
    {
        var t = await MineTrackedAsync(id, ct);
        if (t.UserUnread)
        {
            t.SeenByUser();
            await db.SaveChangesAsync(ct);
        }
        return await BuildAsync(t, ct);
    }

    async Task<TicketDto> ISupportService.ReplyAsync(Guid id, TicketReplyRequest request, CancellationToken ct)
    {
        var me = user.RequireUserId();
        var s = (await settings.GetAdminOpsAsync(ct)).Support;
        var dayAgo = clock.UtcNow.AddDays(-1);
        if (await db.SupportMessages.CountAsync(m => m.AuthorId == me && !m.FromStaff && m.CreatedAt >= dayAgo, ct) >= s.MaxMessagesPerDay)
            throw new ValidationAppException("SUPPORT_DAILY_LIMIT", "Too many messages today");
        var t = await MineTrackedAsync(id, ct);
        db.SupportMessages.Add(t.Reply(me, false, request.Body ?? "", clock.UtcNow));
        t.SeenByUser();
        await db.SaveChangesAsync(ct);
        return await BuildAsync(t, ct);
    }

    async Task<byte[]> ISupportService.ScreenshotAsync(Guid id, CancellationToken ct)
    {
        var me = user.RequireUserId();
        var t = await db.SupportTickets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.UserId == me, ct) ?? throw new NotFoundException("Ticket not found");
        return await ReadScreenshotAsync(t, ct);
    }

    // ------------------------------------------------------------------------------------------------ staff

    public async Task<PagedResult<TicketSummaryDto>> ListAsync(AdminTicketQuery query, CancellationToken ct = default)
    {
        var page = new PageRequest(query.Page, query.PageSize);
        var q = db.SupportTickets.AsNoTracking();
        if (query.Status is { } st) q = q.Where(t => t.Status == st);
        if (query.Kind is { } k) q = q.Where(t => t.Kind == k);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            var found = await users.FindByUserNameAsync(term, ct);
            q = found is not null ? q.Where(t => t.UserId == found.Id || t.Subject.Contains(term)) : q.Where(t => t.Subject.Contains(term));
        }
        var total = await q.CountAsync(ct);
        // Unanswered first, then most recently changed.
        var rows = await q.OrderByDescending(t => t.StaffUnread).ThenByDescending(t => t.UpdatedAt).Skip(page.Skip).Take(page.SafePageSize).ToListAsync(ct);
        return new PagedResult<TicketSummaryDto>(await SummariesAsync(rows, staffView: true, ct), page.SafePage, page.SafePageSize, total);
    }

    async Task<TicketDto> IAdminSupportService.GetAsync(Guid id, CancellationToken ct)
    {
        var t = await TrackedAsync(id, ct);
        if (t.StaffUnread)
        {
            t.SeenByStaff();
            await db.SaveChangesAsync(ct);
        }
        return await BuildAsync(t, ct);
    }

    async Task<TicketDto> IAdminSupportService.ReplyAsync(Guid id, TicketReplyRequest request, CancellationToken ct)
    {
        var me = user.RequireUserId();
        var t = await TrackedAsync(id, ct);
        var now = clock.UtcNow;
        db.SupportMessages.Add(t.Reply(me, true, request.Body ?? "", now));
        // Answering moves a fresh ticket to "in review" so the user sees someone is on it.
        if (t.Status is TicketStatus.Open) t.SetStatus(TicketStatus.InReview, now);
        audit.Record(AuditActions.TicketReplied, nameof(SupportTicket), t.Id.ToString(), null, new { length = request.Body?.Length ?? 0 });
        await db.SaveChangesAsync(ct);
        await TellUserAsync(t, "support", new Dictionary<string, string> { ["subject"] = t.Subject }, $"support-reply:{t.Messages.Count}", ct);
        return await BuildAsync(t, ct);
    }

    public async Task<TicketDto> SetStatusAsync(Guid id, TicketStatusRequest request, CancellationToken ct = default)
    {
        var t = await TrackedAsync(id, ct);
        var before = t.Status;
        if (!t.SetStatus(request.Status, clock.UtcNow)) return await BuildAsync(t, ct);
        audit.Record(AuditActions.TicketStatusChanged, nameof(SupportTicket), t.Id.ToString(), new { status = before.ToString() },
            new { status = t.Status.ToString() });
        await db.SaveChangesAsync(ct);
        var lang = (await users.GetAsync(t.UserId, ct))?.Language;
        await TellUserAsync(t, "support-status", new Dictionary<string, string>
        {
            ["subject"] = t.Subject, ["status"] = NotificationTexts.Label(lang, "_ticketStatus", t.Status.ToString()),
        }, $"support-status:{t.Id:N}:{t.UpdatedAt.ToUnixTimeMilliseconds()}", ct);
        return await BuildAsync(t, ct);
    }

    async Task<byte[]> IAdminSupportService.ScreenshotAsync(Guid id, CancellationToken ct)
    {
        var t = await db.SupportTickets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Ticket not found");
        return await ReadScreenshotAsync(t, ct);
    }

    // ------------------------------------------------------------------------------------------------ helpers

    private async Task TellUserAsync(SupportTicket t, string textKey, Dictionary<string, string> args, string dedup, CancellationToken ct)
    {
        await notifier.NotifyAsync(t.UserId, NotificationTypes.Support, textKey, args, $"/support/{t.Id}", $"{dedup}:{t.Id:N}", ct);
        await realtime.ToUserAsync(t.UserId, RealtimeEvents.Support, new { id = t.Id, status = t.Status.ToString() }, ct);
    }

    private async Task<SupportTicket> MineTrackedAsync(Guid id, CancellationToken ct)
    {
        var me = user.RequireUserId();
        return await db.SupportTickets.Include(t => t.Messages).FirstOrDefaultAsync(t => t.Id == id && t.UserId == me, ct)
               ?? throw new NotFoundException("Ticket not found");
    }

    private async Task<SupportTicket> TrackedAsync(Guid id, CancellationToken ct) =>
        await db.SupportTickets.Include(t => t.Messages).FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw new NotFoundException("Ticket not found");

    private async Task<byte[]> ReadScreenshotAsync(SupportTicket t, CancellationToken ct)
    {
        if (t.ScreenshotPath is null || t.ScreenshotNonce is null || t.ScreenshotTag is null) throw new NotFoundException("No screenshot");
        await using var stream = await storage.OpenReadAsync(t.ScreenshotPath, ct) ?? throw new NotFoundException("No screenshot");
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms, ct);
        return cipher.Decrypt(new EncryptedBlob(ms.ToArray(), t.ScreenshotNonce, t.ScreenshotTag, t.ScreenshotKeyVersion), Context(t.Id));
    }

    private static string Context(Guid id) => $"support-screenshot:{id:N}";

    private async Task<List<TicketSummaryDto>> SummariesAsync(IReadOnlyList<SupportTicket> rows, bool staffView, CancellationToken ct)
    {
        var ids = rows.Select(t => t.Id).ToList();
        var counts = await db.SupportMessages.AsNoTracking().Where(m => ids.Contains(m.TicketId)).GroupBy(m => m.TicketId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var names = await users.GetUserNamesAsync(rows.Select(t => t.UserId), ct);
        return rows.Select(t => new TicketSummaryDto(t.Id, t.Kind, t.Subject, t.Status, staffView ? t.StaffUnread : t.UserUnread,
            t.ScreenshotPath is not null, counts.GetValueOrDefault(t.Id), t.CreatedAt, t.UpdatedAt, t.UserId, names.GetValueOrDefault(t.UserId, "?"))).ToList();
    }

    private async Task<TicketDto> BuildAsync(SupportTicket t, CancellationToken ct)
    {
        var names = await users.GetUserNamesAsync(t.Messages.Select(m => m.AuthorId).Append(t.UserId), ct);
        var messages = t.Messages.OrderBy(m => m.CreatedAt)
            .Select(m => new TicketMessageDto(m.Id, m.FromStaff, names.GetValueOrDefault(m.AuthorId, "?"), m.Body, m.CreatedAt)).ToList();
        return new TicketDto(t.Id, t.Kind, t.Subject, t.Status, t.ScreenshotPath is not null, t.Page, t.AppVersion, t.Platform, t.CreatedAt, t.UpdatedAt,
            t.UserId, names.GetValueOrDefault(t.UserId, "?"), messages);
    }
}
