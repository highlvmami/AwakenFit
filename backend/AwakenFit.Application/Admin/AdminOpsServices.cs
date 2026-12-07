using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Application.Economy;
using AwakenFit.Application.Notifications;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Social;
using AwakenFit.Domain;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Notifications;
using AwakenFit.Domain.Operations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AwakenFit.Application.Admin;

/// <summary>P1 — announcements as the user sees them (banner list).</summary>
public sealed class AnnouncementService(IAppDbContext db, ICurrentUser user, IUserDirectory users, IClock clock) : IAnnouncementService
{
    public async Task<IReadOnlyList<UserAnnouncementDto>> ActiveAsync(CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var now = clock.UtcNow;
        var lang = (await users.GetAsync(me, ct))?.Language;
        var rows = await (from r in db.AdminJobReceipts.AsNoTracking()
                          join a in db.Announcements.AsNoTracking() on r.JobId equals a.Id
                          where r.UserId == me && r.Matched && r.DismissedAt == null && a.VisibleUntil > now && a.Status != AdminJobStatus.Cancelled
                          orderby r.CreatedAt descending
                          select new { a, r.CreatedAt }).Take(20).ToListAsync(ct);
        return rows.Select(x => new UserAnnouncementDto(x.a.Id, Announcement.Pick(x.a.Title, lang), Announcement.Pick(x.a.Body, lang), x.a.Link,
            x.CreatedAt, x.a.VisibleUntil)).ToList();
    }

    public async Task DismissAsync(Guid id, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var r = await db.AdminJobReceipts.FirstOrDefaultAsync(x => x.JobId == id && x.UserId == me && x.Matched, ct)
                ?? throw new NotFoundException("Announcement not found");
        r.Dismiss(clock.UtcNow);
        await db.SaveChangesAsync(ct);
    }
}

public sealed class AdminAnnouncementService(
    IAppDbContext db,
    ICurrentUser user,
    IUserDirectory users,
    IAudienceResolver audiences,
    ISystemSettingsService settings,
    IAdminJobs jobs,
    IAuditService audit,
    IClock clock) : IAdminAnnouncementService
{
    public async Task<PagedResult<AnnouncementDto>> ListAsync(int page, int pageSize, CancellationToken ct = default)
    {
        var p = new PageRequest(page, pageSize);
        var total = await db.Announcements.CountAsync(ct);
        var rows = await db.Announcements.AsNoTracking().OrderByDescending(a => a.CreatedAt).Skip(p.Skip).Take(p.SafePageSize).ToListAsync(ct);
        return new PagedResult<AnnouncementDto>(await ToDtosAsync(rows, ct), p.SafePage, p.SafePageSize, total);
    }

    public async Task<AnnouncementDto> GetAsync(Guid id, CancellationToken ct = default) =>
        (await ToDtosAsync([await FindAsync(id, ct, tracked: false)], ct))[0];

    public async Task<AnnouncementDto> CreateAsync(AnnouncementRequest r, CancellationToken ct = default)
    {
        var s = await settings.GetAdminOpsAsync(ct);
        var now = clock.UtcNow;
        var (title, body) = Texts(r);
        var start = r.ScheduledAt ?? now;
        var a = Announcement.Create(title, body, r.Link, r.Push, r.Audience ?? new Audience(), r.ScheduledAt is { } at && at > now ? at : null,
            r.VisibleUntil ?? start.AddDays(s.AnnouncementDefaultDays), user.RequireUserId(), now);
        db.Announcements.Add(a);
        audit.Record(AuditActions.AnnouncementCreated, nameof(Announcement), a.Id.ToString(), null,
            new { a.Title, a.Audience, a.ScheduledAt, a.VisibleUntil, a.Push });
        await db.SaveChangesAsync(ct);
        if (a.ScheduledAt is null) await jobs.RunDueAsync(ct); // small audiences finish right away; the worker does the rest
        return await GetAsync(a.Id, ct);
    }

    public async Task<AnnouncementDto> UpdateAsync(Guid id, AnnouncementRequest r, CancellationToken ct = default)
    {
        var a = await FindAsync(id, ct);
        var now = clock.UtcNow;
        var s = await settings.GetAdminOpsAsync(ct);
        var (title, body) = Texts(r);
        var before = new { a.Title, a.Audience, a.ScheduledAt, a.VisibleUntil, a.Push };
        var start = r.ScheduledAt ?? now;
        a.Update(title, body, r.Link, r.Push, r.Audience ?? new Audience(), r.ScheduledAt is { } at && at > now ? at : null,
            r.VisibleUntil ?? start.AddDays(s.AnnouncementDefaultDays), now);
        audit.Record(AuditActions.AnnouncementUpdated, nameof(Announcement), a.Id.ToString(), before,
            new { a.Title, a.Audience, a.ScheduledAt, a.VisibleUntil, a.Push });
        await db.SaveChangesAsync(ct);
        if (a.ScheduledAt is null) await jobs.RunDueAsync(ct);
        return await GetAsync(a.Id, ct);
    }

    public async Task<AnnouncementDto> CancelAsync(Guid id, CancellationToken ct = default)
    {
        var a = await FindAsync(id, ct);
        var status = a.Status;
        a.Cancel(clock.UtcNow); // a sent announcement can still be withdrawn: the banners disappear
        audit.Record(AuditActions.AnnouncementCancelled, nameof(Announcement), a.Id.ToString(), new { status }, new { a.Status });
        await db.SaveChangesAsync(ct);
        return await GetAsync(a.Id, ct);
    }

    public async Task<AudiencePreviewDto> PreviewAsync(Audience audience, CancellationToken ct = default)
    {
        audience.Validate();
        const int Limit = 5000;
        var batch = await users.NextForJobAsync(Guid.Empty, clock.UtcNow, audience.UserIds, Limit, ct);
        var match = await audiences.MatchAsync(audience, batch, ct);
        var matching = batch.Where(u => match[u.Id]).ToList();
        return new AudiencePreviewDto(matching.Count, batch.Count, batch.Count < Limit, matching.Take(10).Select(u => u.UserName).ToList());
    }

    private async Task<Announcement> FindAsync(Guid id, CancellationToken ct, bool tracked = true)
    {
        var q = tracked ? db.Announcements : db.Announcements.AsNoTracking();
        return await q.FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw new NotFoundException("Announcement not found");
    }

    private static (LocalizedText Title, LocalizedText Body) Texts(AnnouncementRequest r) =>
        (LocalizedText.Required(r.Title?.Tr, r.Title?.En, "Title", Announcement.TitleMax),
            LocalizedText.Required(r.Body?.Tr, r.Body?.En, "Body", Announcement.BodyMax));

    private async Task<List<AnnouncementDto>> ToDtosAsync(IReadOnlyList<Announcement> rows, CancellationToken ct)
    {
        var ids = rows.Select(a => a.Id).ToList();
        var dismissed = await db.AdminJobReceipts.AsNoTracking().Where(r => ids.Contains(r.JobId) && r.DismissedAt != null)
            .GroupBy(r => r.JobId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var names = await users.GetUserNamesAsync(rows.Select(a => a.CreatedBy), ct);
        return rows.Select(a => new AnnouncementDto(a.Id, a.Title, a.Body, a.Link, a.Push, a.Audience, a.Status, a.ScheduledAt, a.VisibleUntil,
            a.StartedAt, a.CompletedAt, a.Processed, a.Recipients, dismissed.GetValueOrDefault(a.Id), names.GetValueOrDefault(a.CreatedBy, "?"),
            a.CreatedAt)).ToList();
    }
}

public sealed class AdminBulkGrantService(
    IAppDbContext db,
    ICurrentUser user,
    IUserDirectory users,
    IGearService gear,
    ISystemSettingsService settings,
    IAdminJobs jobs,
    IAuditService audit,
    IClock clock) : IAdminBulkGrantService
{
    public async Task<PagedResult<BulkGrantDto>> ListAsync(int page, int pageSize, CancellationToken ct = default)
    {
        var p = new PageRequest(page, pageSize);
        var total = await db.BulkGrants.CountAsync(ct);
        var rows = await db.BulkGrants.AsNoTracking().OrderByDescending(a => a.CreatedAt).Skip(p.Skip).Take(p.SafePageSize).ToListAsync(ct);
        return new PagedResult<BulkGrantDto>(await ToDtosAsync(rows, ct), p.SafePage, p.SafePageSize, total);
    }

    public async Task<BulkGrantDto> GetAsync(Guid id, CancellationToken ct = default)
    {
        var g = await db.BulkGrants.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Bulk grant not found");
        return (await ToDtosAsync([g], ct))[0];
    }

    public async Task<BulkGrantDto> CreateAsync(BulkGrantRequest r, CancellationToken ct = default)
    {
        var s = await settings.GetAdminOpsAsync(ct);
        if (!string.IsNullOrWhiteSpace(r.ItemKey) && !(await gear.CatalogAsync(ct)).ContainsKey(r.ItemKey.Trim()))
            throw new DomainException($"Unknown item '{r.ItemKey}'", "ITEM_UNKNOWN");
        var message = r.Message is null || string.IsNullOrWhiteSpace(r.Message.Tr) ? null : LocalizedText.Optional(r.Message.Tr, r.Message.En, "Message", 300);
        var now = clock.UtcNow;
        var g = BulkGrant.Create(r.Gold, r.Diamonds, r.ItemKey, r.Quantity, r.Reason ?? "", r.Notify, message, r.Audience ?? new Audience(),
            r.ScheduledAt is { } at && at > now ? at : null, s, user.RequireUserId(), now);
        db.BulkGrants.Add(g);
        audit.Record(AuditActions.BulkGrantCreated, nameof(BulkGrant), g.Id.ToString(), null,
            new { g.Gold, g.Diamonds, g.ItemKey, g.ItemQuantity, g.Reason, g.Audience, g.ScheduledAt });
        await db.SaveChangesAsync(ct);
        if (g.ScheduledAt is null) await jobs.RunDueAsync(ct);
        return await GetAsync(g.Id, ct);
    }

    public async Task<BulkGrantDto> CancelAsync(Guid id, CancellationToken ct = default)
    {
        var g = await db.BulkGrants.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Bulk grant not found");
        var status = g.Status;
        g.Cancel(clock.UtcNow); // users already paid keep it; the rest get nothing
        audit.Record(AuditActions.BulkGrantCancelled, nameof(BulkGrant), g.Id.ToString(), new { status, g.Recipients }, new { g.Status });
        await db.SaveChangesAsync(ct);
        return await GetAsync(g.Id, ct);
    }

    private async Task<List<BulkGrantDto>> ToDtosAsync(IReadOnlyList<BulkGrant> rows, CancellationToken ct)
    {
        var names = await users.GetUserNamesAsync(rows.Select(a => a.CreatedBy), ct);
        return rows.Select(g => new BulkGrantDto(g.Id, g.Gold, g.Diamonds, g.ItemKey, g.ItemQuantity, g.Reason, g.Notify, g.Message, g.Audience,
            g.Status, g.ScheduledAt, g.StartedAt, g.CompletedAt, g.Processed, g.Recipients, names.GetValueOrDefault(g.CreatedBy, "?"),
            g.CreatedAt)).ToList();
    }
}

/// <summary>One admin-job pass at a time per server (the worker and an admin's "send now" could otherwise race). Singleton.</summary>
public sealed class AdminJobGate
{
    public SemaphoreSlim Semaphore { get; } = new(1, 1);
}

/// <summary>
/// Walks due jobs in batches. Every handled user gets a receipt saved together with what they received, so a batch that is cut
/// short (restart, crash) is simply picked up again without paying or notifying anyone twice.
/// </summary>
public sealed class AdminJobs(
    IAppDbContext db,
    IUserDirectory users,
    IAudienceResolver audiences,
    IEconomyService economy,
    IGearService gear,
    INotifier notifier,
    IRealtime realtime,
    ISystemSettingsService settings,
    IClock clock,
    AdminJobGate gate,
    ILogger<AdminJobs> log) : IAdminJobs
{
    /// <summary>Batches per job in one pass, so one huge job cannot starve the rest of the worker loop.</summary>
    private const int BatchesPerPass = 5;

    public async Task<int> RunDueAsync(CancellationToken ct = default)
    {
        // Busy means a pass is already running; it (or the next worker loop) will pick this job up.
        if (!await gate.Semaphore.WaitAsync(0, ct)) return 0;
        try
        {
            return await RunAsync(ct);
        }
        catch (DbUpdateException e)
        {
            // Another server instance handled the same users first; the receipts stopped any double delivery.
            db.DiscardChanges();
            log.LogWarning(e, "Admin job batch collided; it continues on the next pass");
            return 0;
        }
        finally
        {
            gate.Semaphore.Release();
        }
    }

    private async Task<int> RunAsync(CancellationToken ct)
    {
        var s = await settings.GetAdminOpsAsync(ct);
        var now = clock.UtcNow;
        var handled = 0;
        var announcements = await db.Announcements.AsNoTracking()
            .Where(a => a.Status == AdminJobStatus.Running || (a.Status == AdminJobStatus.Scheduled && (a.ScheduledAt == null || a.ScheduledAt <= now)))
            .OrderBy(a => a.CreatedAt).Select(a => a.Id).ToListAsync(ct);
        foreach (var id in announcements)
            for (var i = 0; i < BatchesPerPass; i++)
            {
                var n = await AnnouncementBatchAsync(id, s.BatchSize, ct);
                handled += n;
                if (n == 0) break;
            }

        var grants = await db.BulkGrants.AsNoTracking()
            .Where(g => g.Status == AdminJobStatus.Running || (g.Status == AdminJobStatus.Scheduled && (g.ScheduledAt == null || g.ScheduledAt <= now)))
            .OrderBy(g => g.CreatedAt).Select(g => g.Id).ToListAsync(ct);
        foreach (var id in grants)
            for (var i = 0; i < BatchesPerPass; i++)
            {
                var n = await GrantBatchAsync(id, s.BatchSize, ct);
                handled += n;
                if (n == 0) break;
            }
        return handled;
    }

    private async Task<int> AnnouncementBatchAsync(Guid id, int take, CancellationToken ct)
    {
        var now = clock.UtcNow;
        // Each worker pass has a fresh scope, so a cancel made meanwhile is seen by the next pass.
        var a = await db.Announcements.FirstAsync(x => x.Id == id, ct);
        if (a.Status is AdminJobStatus.Scheduled) { a.Start(now); await db.SaveChangesAsync(ct); }
        if (a.Status is not AdminJobStatus.Running) return 0;
        var batch = await users.NextForJobAsync(a.Id, a.StartedAt!.Value, a.Audience.UserIds, take, ct);
        if (batch.Count == 0)
        {
            a.Complete(now);
            await db.SaveChangesAsync(ct);
            log.LogInformation("Announcement {Id} delivered to {Count} users", a.Id, a.Recipients);
            return 0;
        }
        var match = await audiences.MatchAsync(a.Audience, batch, ct);
        foreach (var u in batch)
        {
            db.AdminJobReceipts.Add(AdminJobReceipt.Create(a.Id, u.Id, match[u.Id], now));
            a.Count(match[u.Id]);
        }
        await db.SaveChangesAsync(ct);

        foreach (var u in batch.Where(u => match[u.Id]))
        {
            var args = new Dictionary<string, string>
            {
                ["title"] = Announcement.Pick(a.Title, u.Language), ["body"] = Announcement.Pick(a.Body, u.Language),
            };
            try
            {
                await notifier.NotifyAsync(u.Id, NotificationTypes.Announcement, "announcement", args, a.Link ?? "/", $"announcement:{a.Id:N}", ct, a.Push);
                await realtime.ToUserAsync(u.Id, RealtimeEvents.Announcement, new { id = a.Id }, ct);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // The banner is already there (receipt); a failed notification is not worth repeating the batch for.
                log.LogWarning(e, "Announcement {Id} notification failed for {UserId}", a.Id, u.Id);
            }
        }
        return batch.Count;
    }

    private async Task<int> GrantBatchAsync(Guid id, int take, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var g = await db.BulkGrants.FirstAsync(x => x.Id == id, ct);
        if (g.Status is AdminJobStatus.Scheduled) { g.Start(now); await db.SaveChangesAsync(ct); }
        if (g.Status is not AdminJobStatus.Running) return 0;
        var batch = await users.NextForJobAsync(g.Id, g.StartedAt!.Value, g.Audience.UserIds, take, ct);
        if (batch.Count == 0)
        {
            g.Complete(now);
            await db.SaveChangesAsync(ct);
            log.LogInformation("Bulk grant {Id} paid to {Count} users", g.Id, g.Recipients);
            return 0;
        }
        var match = await audiences.MatchAsync(g.Audience, batch, ct);
        var itemName = g.ItemKey is { } key && (await gear.CatalogAsync(ct)).TryGetValue(key, out var spec) ? spec.Name : null;
        var skipped = batch.Where(u => !match[u.Id]).ToList();
        foreach (var u in skipped)
        {
            db.AdminJobReceipts.Add(AdminJobReceipt.Create(g.Id, u.Id, false, now));
            g.Count(false);
        }
        if (skipped.Count > 0) await db.SaveChangesAsync(ct);

        foreach (var u in batch.Where(u => match[u.Id]))
        {
            try
            {
                // Wallet, item, receipt and job counter go in one save.
                await economy.GrantFromJobAsync(u.Id, g, () =>
                {
                    db.AdminJobReceipts.Add(AdminJobReceipt.Create(g.Id, u.Id, true, now));
                    g.Count(true);
                }, ct);
            }
            catch (DbUpdateException)
            {
                throw; // a receipt already exists: someone else paid this user; stop and let the next pass continue
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                db.DiscardChanges();
                log.LogError(e, "Bulk grant {Id} failed for {UserId}", g.Id, u.Id);
                // Mark them handled-but-unpaid so the job cannot loop on one broken account.
                var reloaded = await db.BulkGrants.FirstAsync(x => x.Id == g.Id, ct);
                db.AdminJobReceipts.Add(AdminJobReceipt.Create(g.Id, u.Id, false, now));
                reloaded.Count(false);
                await db.SaveChangesAsync(ct);
                g = reloaded;
                continue;
            }
            if (g.Notify)
            {
                var args = new Dictionary<string, string>
                {
                    ["gift"] = Gift(g, itemName, u.Language), ["message"] = g.Message is null ? "" : Announcement.Pick(g.Message, u.Language),
                };
                try
                {
                    await notifier.NotifyAsync(u.Id, NotificationTypes.System, "bulk-gift", args, "/inventory", g.Reference, ct);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogWarning(e, "Bulk grant {Id} notification failed for {UserId}", g.Id, u.Id);
                }
            }
        }
        return batch.Count;
    }

    private static string Gift(BulkGrant g, LocalizedText? itemName, string? lang)
    {
        var parts = new List<string>();
        if (g.Gold > 0) parts.Add($"{g.Gold:N0} {NotificationTexts.Label(lang, "_currency", "gold")}");
        if (g.Diamonds > 0) parts.Add($"{g.Diamonds:N0} {NotificationTexts.Label(lang, "_currency", "diamonds")}");
        if (g.ItemKey is { } k) parts.Add($"{g.ItemQuantity}× {(itemName is null ? k : Announcement.Pick(itemName, lang))}");
        return string.Join(", ", parts);
    }
}
