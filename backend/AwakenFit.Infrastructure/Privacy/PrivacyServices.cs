using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using AwakenFit.Application.Auditing;
using AwakenFit.Application.Auth;
using AwakenFit.Application.Common;
using AwakenFit.Application.Competition;
using AwakenFit.Application.Photos;
using AwakenFit.Application.Sessions;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Social;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Competition;
using AwakenFit.Domain.Users;
using AwakenFit.Infrastructure.Identity;
using AwakenFit.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace AwakenFit.Infrastructure.Privacy;

/// <summary>
/// Finds a user's rows in every table by walking the EF model, so tables added in later stages are exported and deleted
/// without touching this code. A column counts as "the user's" when it is a Guid named in <see cref="OwnerColumns"/>.
/// </summary>
internal static class UserRows
{
    /// <summary>Columns that make a row belong to (or be about) the user. The row is exported and deleted with the account.</summary>
    public static readonly HashSet<string> OwnerColumns =
    [
        "UserId", "OwnerId", "TaggedUserId", "SenderId", "RequesterId", "AddresseeId", "ReporterId", "ReportedUserId",
        "BlockerId", "BlockedId", "AttackerId", "DefenderId", "ChallengerId", "OpponentId",
    ];

    /// <summary>Kept on purpose: the append-only audit trail (legal record) and the deletion record itself.</summary>
    private static readonly HashSet<string> Skipped = ["AuditLog", nameof(AccountDeletion)];

    public static IEnumerable<(IEntityType Type, IReadOnlyList<IProperty> Columns)> Tables(DbContext db) =>
        db.Model.GetEntityTypes()
            .Where(t => !t.IsOwned() && t.ClrType.Namespace?.StartsWith("AwakenFit.Domain", StringComparison.Ordinal) == true
                        && !Skipped.Contains(t.ClrType.Name) && !t.HasSharedClrType)
            .Select(t => (t, (IReadOnlyList<IProperty>)t.GetProperties()
                .Where(p => (p.ClrType == typeof(Guid) || p.ClrType == typeof(Guid?)) && OwnerColumns.Contains(p.Name)).ToList()))
            .Where(x => x.Item2.Count > 0)
            .OrderBy(x => x.t.ClrType.Name);

    private static readonly MethodInfo LoadMethod = typeof(UserRows).GetMethod(nameof(LoadTyped), BindingFlags.NonPublic | BindingFlags.Static)!;

    public static Task<List<object>> LoadAsync(DbContext db, IEntityType type, IReadOnlyList<IProperty> columns, Guid userId, bool tracked,
        CancellationToken ct) =>
        (Task<List<object>>)LoadMethod.MakeGenericMethod(type.ClrType).Invoke(null, [db, columns, userId, tracked, ct])!;

    private static async Task<List<object>> LoadTyped<T>(DbContext db, IReadOnlyList<IProperty> columns, Guid userId, bool tracked, CancellationToken ct)
        where T : class
    {
        var e = Expression.Parameter(typeof(T), "e");
        Expression? body = null;
        foreach (var c in columns)
        {
            var read = Expression.Call(typeof(EF), nameof(EF.Property), [c.ClrType], e, Expression.Constant(c.Name));
            var test = Expression.Equal(read, Expression.Constant(userId, c.ClrType));
            body = body is null ? test : Expression.OrElse(body, test);
        }
        IQueryable<T> q = db.Set<T>();
        if (!tracked) q = q.AsNoTracking();
        var rows = await q.Where(Expression.Lambda<Func<T, bool>>(body!, e)).Take(100_000).ToListAsync(ct);
        return rows.Cast<object>().ToList();
    }
}

public sealed class PrivacyService(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    ICurrentUser currentUser,
    ISessionService sessions,
    ISystemSettingsService settings,
    IMessageCipher messages,
    IMemoryCache cache,
    IAuditService audit,
    IClock clock) : IPrivacyService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        ReferenceHandler = ReferenceHandler.IgnoreCycles,
        Converters = { new JsonStringEnumConverter() },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { HideSecrets } },
    };

    /// <summary>Keys, hashes, encrypted bytes and internal storage paths are never part of an export.</summary>
    private static void HideSecrets(JsonTypeInfo info)
    {
        if (info.Kind != JsonTypeInfoKind.Object) return;
        for (var i = info.Properties.Count - 1; i >= 0; i--)
        {
            var p = info.Properties[i];
            var n = p.Name;
            if (p.PropertyType == typeof(byte[]) || n.EndsWith("Hash", StringComparison.OrdinalIgnoreCase)
                || n.EndsWith("path", StringComparison.OrdinalIgnoreCase) || n is "keyVersion" or "screenshotKeyVersion" or "p256dh" or "auth")
                info.Properties.RemoveAt(i);
        }
    }

    public async Task<DataExportFile> ExportAsync(CancellationToken ct = default)
    {
        var me = currentUser.RequireUserId();
        var user = await users.FindByIdAsync(me.ToString()) ?? throw new NotFoundException("User not found");
        if (user.IsDemo) throw new ForbiddenAppException("DEMO_LOCKED", "This is not available on the demo account");
        var s = await settings.GetAdminOpsAsync(ct);
        var key = $"export:{me}";
        if (s.ExportCooldownMinutes > 0 && cache.TryGetValue(key, out _))
            throw new ValidationAppException("EXPORT_TOO_OFTEN", $"One export per {s.ExportCooldownMinutes} minutes");

        var now = clock.UtcNow;
        var data = new Dictionary<string, object?>
        {
            ["exportedAt"] = now,
            ["format"] = "awakenfit-export/1",
            ["account"] = new
            {
                user.Id, user.UserName, user.Email, user.EmailConfirmed, user.PreferredLanguage, user.CreatedAt, user.PrivacyAcceptedAt,
                googleLinked = user.GoogleSubject is not null, hasPassword = user.PasswordHash is not null,
                roles = await users.GetRolesAsync(user),
            },
        };
        foreach (var (type, columns) in UserRows.Tables(db))
        {
            if (type.ClrType == typeof(AwakenFit.Domain.Social.ChatMessage)) continue; // decrypted below
            var rows = await UserRows.LoadAsync(db, type, columns, me, tracked: false, ct);
            if (rows.Count > 0) data[Camel(type.ClrType.Name)] = rows;
        }
        // Workouts with their exercises and sets.
        data["workouts"] = await db.Workouts.AsNoTracking().Where(w => w.UserId == me).Include(w => w.Exercises).ThenInclude(e => e.Sets)
            .OrderBy(w => w.StartedAt).ToListAsync(ct);
        // Messages the user wrote, as text.
        var sent = await db.ChatMessages.AsNoTracking().Where(m => m.SenderId == me).OrderBy(m => m.SentAt).ToListAsync(ct);
        data["chatMessages"] = sent.Select(m => new
        {
            m.Id, m.ConversationId, m.SentAt, removed = m.RemovedAt is not null, text = m.RemovedAt is null ? SafeDecrypt(m) : null,
        }).ToList();

        audit.Record(AuditActions.DataExported, "User", me.ToString(), null, new { tables = data.Count });
        await db.SaveChangesAsync(ct);
        if (s.ExportCooldownMinutes > 0) cache.Set(key, true, TimeSpan.FromMinutes(s.ExportCooldownMinutes));
        var bytes = JsonSerializer.SerializeToUtf8Bytes(data, Json);
        return new DataExportFile($"awakenfit-{user.UserName}-{now:yyyy-MM-dd}.json", bytes);
    }

    private string? SafeDecrypt(AwakenFit.Domain.Social.ChatMessage m)
    {
        try { return messages.Decrypt(m.Encrypted); }
        catch { return null; } // a retired key: the text cannot be read any more
    }

    private static string Camel(string name) => char.ToLowerInvariant(name[0]) + name[1..] + (name.EndsWith('s') ? "" : "s");

    public async Task<DeletionStatusDto> DeletionStatusAsync(CancellationToken ct = default)
    {
        var me = currentUser.RequireUserId();
        return await StatusAsync(me, ct);
    }

    public async Task<DeletionStatusDto> RequestDeletionAsync(DeletionRequest request, CancellationToken ct = default)
    {
        var me = currentUser.RequireUserId();
        var user = await users.FindByIdAsync(me.ToString()) ?? throw new NotFoundException("User not found");
        if (user.IsDemo) throw new ForbiddenAppException("DEMO_LOCKED", "This is not available on the demo account");
        if (await users.IsInRoleAsync(user, Roles.Admin)
            && (await users.GetUsersInRoleAsync(Roles.Admin)).Count(u => u.Id != me) == 0)
            throw new ValidationAppException("LAST_ADMIN", "The last admin cannot delete their account");
        // Confirm it is really the owner: password, or the username for Google-only accounts.
        if (user.PasswordHash is not null)
        {
            if (!await users.CheckPasswordAsync(user, request.Password ?? ""))
                throw new ValidationAppException("PASSWORD_WRONG", "Password is wrong");
        }
        else if (!string.Equals(request.ConfirmUserName?.Trim(), user.UserName, StringComparison.OrdinalIgnoreCase))
            throw new ValidationAppException("CONFIRM_USERNAME", "Type your username to confirm");

        if (await PendingAsync(me, ct) is { } existing) return Dto(existing, (await settings.GetAdminOpsAsync(ct)).DeletionGraceDays);
        var s = await settings.GetAdminOpsAsync(ct);
        var d = AccountDeletion.Request(me, request.Reason, s.DeletionGraceDays, clock.UtcNow);
        db.AccountDeletions.Add(d);
        audit.Record(AuditActions.DeletionRequested, "User", me.ToString(), null, new { d.ScheduledFor });
        await db.SaveChangesAsync(ct);
        // Other devices are signed out; this one stays so the user can still cancel.
        await sessions.RevokeAllAsync(me, currentUser.SessionId, ct);
        return Dto(d, s.DeletionGraceDays);
    }

    public async Task<DeletionStatusDto> CancelDeletionAsync(CancellationToken ct = default)
    {
        var me = currentUser.RequireUserId();
        var d = await PendingAsync(me, ct) ?? throw new ValidationAppException("DELETION_NOT_PENDING", "There is no pending deletion");
        d.Cancel(clock.UtcNow);
        audit.Record(AuditActions.DeletionCancelled, "User", me.ToString(), new { d.ScheduledFor }, null);
        await db.SaveChangesAsync(ct);
        return await StatusAsync(me, ct);
    }

    private Task<AccountDeletion?> PendingAsync(Guid me, CancellationToken ct) =>
        db.AccountDeletions.Where(x => x.UserId == me && x.CancelledAt == null && x.CompletedAt == null).OrderByDescending(x => x.RequestedAt)
            .FirstOrDefaultAsync(ct);

    private async Task<DeletionStatusDto> StatusAsync(Guid me, CancellationToken ct)
    {
        var grace = (await settings.GetAdminOpsAsync(ct)).DeletionGraceDays;
        var d = await PendingAsync(me, ct);
        return d is null ? new DeletionStatusDto(false, null, null, grace) : Dto(d, grace);
    }

    private static DeletionStatusDto Dto(AccountDeletion d, int grace) => new(d.IsPending, d.RequestedAt, d.ScheduledFor, grace);
}

/// <summary>G8 — removes everything of a user once the grace period is over.</summary>
public sealed class AccountDeletionJobs(
    AppDbContext db,
    IAccountPurger purger,
    IUserDirectory directory,
    IAuditService audit,
    IClock clock,
    ILogger<AccountDeletionJobs> log) : IAccountDeletionJobs
{
    public async Task<int> RunDueAsync(CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var due = await db.AccountDeletions.Where(d => d.CancelledAt == null && d.CompletedAt == null && d.ScheduledFor <= now)
            .OrderBy(d => d.ScheduledFor).Take(20).ToListAsync(ct);
        var done = 0;
        foreach (var d in due)
        {
            try
            {
                await purger.PurgeAsync(d.UserId, ct);
                d.Complete(clock.UtcNow);
                audit.Record(AuditActions.AccountDeleted, "User", d.UserId.ToString(), null, new { d.RequestedAt });
                await db.SaveChangesAsync(ct);
                done++;
                log.LogInformation("Account {UserId} deleted (requested {RequestedAt})", d.UserId, d.RequestedAt);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                db.ChangeTracker.Clear();
                log.LogError(e, "Deleting account {UserId} failed; it is retried on the next pass", d.UserId);
                return done;
            }
        }
        return done;
    }

    public async Task<PagedResult<AdminDeletionDto>> ListAsync(bool pendingOnly, int page, int pageSize, CancellationToken ct = default)
    {
        var p = new PageRequest(page, pageSize);
        var q = db.AccountDeletions.AsNoTracking();
        if (pendingOnly) q = q.Where(d => d.CancelledAt == null && d.CompletedAt == null);
        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(d => d.RequestedAt).Skip(p.Skip).Take(p.SafePageSize).ToListAsync(ct);
        var names = await directory.GetUserNamesAsync(rows.Select(r => r.UserId), ct);
        return new PagedResult<AdminDeletionDto>(rows.Select(d => new AdminDeletionDto(d.Id, d.UserId, names.GetValueOrDefault(d.UserId), d.RequestedAt,
            d.ScheduledFor, d.CancelledAt, d.CompletedAt, d.Reason)).ToList(), p.SafePage, p.SafePageSize, total);
    }
}

/// <summary>G8 / R1 — removes a user and everything that belongs to them (account deletion, demo reset).</summary>
public sealed class AccountPurger(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    ISessionService sessions,
    IFileStorage storage,
    IClock clock,
    ILogger<AccountPurger> log) : IAccountPurger
{
    public async Task PurgeAsync(Guid uid, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        // Guilds they lead go to the next in line, or are disbanded when nobody is left.
        foreach (var guild in await db.Guilds.Where(g => g.LeaderId == uid).ToListAsync(ct))
        {
            var others = await db.GuildMembers.Where(m => m.GuildId == guild.Id && m.UserId != uid).ToListAsync(ct);
            if (GuildRules.Successor(others) is { } next)
            {
                next.SetRole(GuildRole.Leader);
                guild.SetLeader(next.UserId, now);
            }
            else await GuildOps.DisbandAsync(db, guild, ct);
        }
        // Who they invited stays, but no longer points at them.
        foreach (var p in await db.UserProfiles.Where(p => p.InvitedById == uid).ToListAsync(ct)) p.ForgetInviter();

        // Files first (photos, avatar, support screenshots); the rows that point at them go below.
        var files = new List<string>();
        files.AddRange(await db.ProgressPhotos.Where(p => p.UserId == uid).Select(p => p.Path).ToListAsync(ct));
        files.AddRange(await db.WorkoutPhotos.Where(p => p.UserId == uid).Select(p => p.StoragePath).ToListAsync(ct));
        files.AddRange(await db.SupportTickets.Where(t => t.UserId == uid && t.ScreenshotPath != null).Select(t => t.ScreenshotPath!).ToListAsync(ct));
        files.AddRange(await db.UserProfiles.Where(p => p.UserId == uid && p.AvatarPath != null).Select(p => p.AvatarPath!).ToListAsync(ct));

        var sessionIds = await db.UserSessions.Where(s => s.UserId == uid).Select(s => s.Id).ToListAsync(ct);
        foreach (var (type, columns) in UserRows.Tables(db))
            foreach (var row in await UserRows.LoadAsync(db, type, columns, uid, tracked: true, ct))
                db.Remove(row);
        await db.SaveChangesAsync(ct);
        // Tokens still in use stop working at once, not when the "session active" cache expires.
        foreach (var id in sessionIds) sessions.Forget(id);

        var user = await users.FindByIdAsync(uid.ToString());
        if (user is not null)
        {
            var result = await users.DeleteAsync(user);
            if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
        }
        foreach (var f in files.Distinct())
        {
            try { await storage.DeleteAsync(f, ct); }
            catch (Exception e) when (e is not OperationCanceledException) { log.LogWarning(e, "Could not delete file {Path}", f); }
        }
    }
}
