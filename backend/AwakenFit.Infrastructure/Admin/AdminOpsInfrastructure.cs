using AwakenFit.Application.Admin;
using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Application.Sessions;
using AwakenFit.Application.Settings;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Operations;
using AwakenFit.Domain.Support;
using AwakenFit.Domain.Users;
using AwakenFit.Infrastructure.Auth;
using AwakenFit.Infrastructure.Identity;
using AwakenFit.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace AwakenFit.Infrastructure.Admin;

/// <summary>Spec §10 — suspend (until a date) and ban (until lifted). Sign-in, refresh and every live session stop at once.</summary>
public sealed class SanctionService(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    ISessionService sessions,
    ISystemSettingsService settings,
    IUserDirectory directory,
    IAuditService audit,
    ICurrentUser currentUser,
    IClock clock) : ISanctionService
{
    public async Task<IReadOnlyList<SanctionDto>> ListAsync(Guid userId, CancellationToken ct = default)
    {
        var rows = await db.UserSanctions.AsNoTracking().Where(s => s.UserId == userId).OrderByDescending(s => s.CreatedAt).Take(100).ToListAsync(ct);
        return await ToDtosAsync(rows, ct);
    }

    public async Task<SanctionDto?> ActiveAsync(Guid userId, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var row = await db.UserSanctions.AsNoTracking()
            .Where(s => s.UserId == userId && s.LiftedAt == null && (s.Until == null || s.Until > now))
            .OrderByDescending(s => s.CreatedAt).FirstOrDefaultAsync(ct);
        return row is null ? null : (await ToDtosAsync([row], ct))[0];
    }

    public async Task<SanctionDto> ApplyAsync(Guid userId, SanctionRequest request, CancellationToken ct = default)
    {
        var me = currentUser.RequireUserId();
        if (me == userId) throw new ValidationAppException("CANNOT_SANCTION_SELF", "You cannot suspend or ban yourself");
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException("User not found");
        var roles = await users.GetRolesAsync(user);
        var isAdmin = currentUser.IsInRole(Roles.Admin);
        if (roles.Contains(Roles.Admin) || (roles.Contains(Roles.Moderator) && !isAdmin))
            throw new ForbiddenAppException("CANNOT_SANCTION_STAFF", "Staff accounts cannot be sanctioned this way; change their role first");

        var s = await settings.GetAdminOpsAsync(ct);
        var now = clock.UtcNow;
        var until = request.Kind == SanctionKind.Suspend ? request.Until ?? (request.Days is { } d ? now.AddDays(d) : null) : null;
        if (!isAdmin)
        {
            if (request.Kind == SanctionKind.Ban) throw new ForbiddenAppException("SANCTION_ADMIN_ONLY", "Only an admin can ban");
            if (until > now.AddDays(s.ModeratorMaxSuspendDays))
                throw new ForbiddenAppException("SANCTION_ADMIN_ONLY", $"Moderators can suspend for at most {s.ModeratorMaxSuspendDays} days");
        }
        var sanction = UserSanction.Create(userId, request.Kind, request.Reason ?? "", until, me, now, s.MaxSuspendDays);

        // A new sanction replaces the one in force.
        foreach (var old in await db.UserSanctions.Where(x => x.UserId == userId && x.LiftedAt == null).ToListAsync(ct))
            if (old.IsActive(now)) old.Lift(me, now);
        db.UserSanctions.Add(sanction);
        audit.Record(AuditActions.UserSanctioned, "User", userId.ToString(), null,
            new { kind = sanction.Kind.ToString(), sanction.Reason, sanction.Until });
        await users.SetLockoutEnabledAsync(user, true);
        var result = await users.SetLockoutEndDateAsync(user, sanction.LockoutEnd); // saves the sanction and audit entry too
        if (!result.Succeeded) throw new ValidationAppException("SANCTION_FAILED", string.Join("; ", result.Errors.Select(e => e.Description)));
        await db.SaveChangesAsync(ct);
        await sessions.AdminRevokeAllAsync(userId, ct);
        return (await ToDtosAsync([sanction], ct))[0];
    }

    public async Task<SanctionDto?> LiftAsync(Guid userId, CancellationToken ct = default)
    {
        var me = currentUser.RequireUserId();
        var now = clock.UtcNow;
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException("User not found");
        var active = (await db.UserSanctions.Where(x => x.UserId == userId && x.LiftedAt == null).ToListAsync(ct)).Where(x => x.IsActive(now)).ToList();
        if (active.Count == 0) throw new ValidationAppException("NO_ACTIVE_SANCTION", "The user has no active suspension or ban");
        if (active.Any(a => a.Kind == SanctionKind.Ban) && !currentUser.IsInRole(Roles.Admin))
            throw new ForbiddenAppException("SANCTION_ADMIN_ONLY", "Only an admin can lift a ban");
        foreach (var a in active) a.Lift(me, now);
        audit.Record(AuditActions.UserSanctionLifted, "User", userId.ToString(),
            active.Select(a => new { kind = a.Kind.ToString(), a.Reason, a.Until }).ToList(), null);
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        await db.SaveChangesAsync(ct);
        return (await ToDtosAsync([active[0]], ct))[0];
    }

    private async Task<List<SanctionDto>> ToDtosAsync(IReadOnlyList<UserSanction> rows, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var names = await directory.GetUserNamesAsync(rows.Select(r => r.CreatedBy).Concat(rows.Where(r => r.LiftedBy != null).Select(r => r.LiftedBy!.Value)), ct);
        return rows.Select(r => new SanctionDto(r.Id, r.UserId, r.Kind, r.Reason, r.Until, r.IsActive(now), names.GetValueOrDefault(r.CreatedBy, "?"),
            r.CreatedAt, r.LiftedAt, r.LiftedBy is { } l ? names.GetValueOrDefault(l, "?") : null)).ToList();
    }
}

/// <summary>P2 — read-only "view as user". The token is short, carries only the User role and is audited with a reason.</summary>
public sealed class ViewAsService(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    TokenService tokens,
    ISystemSettingsService settings,
    IAuditService audit,
    ICurrentUser currentUser,
    IClock clock) : IViewAsService
{
    public async Task<ViewAsDto> StartAsync(Guid userId, ViewAsRequest request, CancellationToken ct = default)
    {
        var me = currentUser.RequireUserId();
        if (currentUser.SessionId is not { } sid) throw new ForbiddenAppException("VIEW_AS_NOT_ALLOWED", "Sign in again first");
        if (me == userId) throw new ValidationAppException("VIEW_AS_SELF", "That is you");
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Length > 300)
            throw new ValidationAppException("VIEW_AS_REASON", "A reason (max 300 characters) is required");
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException("User not found");
        var s = await settings.GetAdminOpsAsync(ct);
        var now = clock.UtcNow;
        var (token, expires) = tokens.CreateViewAsToken(user, me, currentUser.UserName ?? "admin", sid, now, TimeSpan.FromMinutes(s.ViewAsMinutes));
        audit.Record(AuditActions.UserViewedAs, "User", userId.ToString(), null, new { reason = request.Reason.Trim(), expiresAt = expires });
        await db.SaveChangesAsync(ct);
        return new ViewAsDto(token, expires, user.Id, user.UserName ?? "?", true);
    }
}

/// <summary>Spec §10 — admin statistics: active users, daily workouts, popular sports.</summary>
public sealed class AdminStatsService(AppDbContext db, IClock clock) : IAdminStatsService
{
    public async Task<AdminStatsDto> GetAsync(int days, CancellationToken ct = default)
    {
        days = Math.Clamp(days, 7, 90);
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var from = today.AddDays(-(days - 1));
        var fromInstant = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

        var total = await db.Users.CountAsync(ct);
        async Task<int> Active(int d)
        {
            var since = now.AddDays(-d);
            return await db.UserSessions.Where(s => s.LastSeenAt >= since).Select(s => s.UserId).Distinct().CountAsync(ct);
        }
        var dau = await Active(1);
        var wau = await Active(7);
        var mau = await Active(30);

        var sanctions = await db.UserSanctions.AsNoTracking().Where(s => s.LiftedAt == null && (s.Until == null || s.Until > now))
            .Select(s => new { s.UserId, s.Kind }).ToListAsync(ct);
        var openTickets = await db.SupportTickets.CountAsync(t => t.Status != TicketStatus.Solved, ct);

        var joined = (await db.Users.AsNoTracking().Where(u => u.CreatedAt >= fromInstant).Select(u => u.CreatedAt).ToListAsync(ct))
            .GroupBy(c => DateOnly.FromDateTime(c.UtcDateTime)).ToDictionary(g => g.Key, g => g.Count());
        var workouts = await db.Workouts.AsNoTracking().Where(w => w.DeletedAt == null && w.StartedAt >= fromInstant)
            .Select(w => new { w.UserId, w.SportId, w.StartedAt, w.DurationSeconds }).ToListAsync(ct);
        var byDay = workouts.GroupBy(w => DateOnly.FromDateTime(w.StartedAt.UtcDateTime)).ToDictionary(g => g.Key, g => g.ToList());

        var list = new List<StatsDayDto>();
        for (var d = from; d <= today; d = d.AddDays(1))
        {
            var w = byDay.GetValueOrDefault(d) ?? [];
            list.Add(new StatsDayDto(d, joined.GetValueOrDefault(d), w.Select(x => x.UserId).Distinct().Count(), w.Count,
                w.Sum(x => x.DurationSeconds) / 60));
        }

        var top = workouts.GroupBy(w => w.SportId)
            .Select(g => new { SportId = g.Key, Count = g.Count(), Users = g.Select(x => x.UserId).Distinct().Count(), Minutes = g.Sum(x => x.DurationSeconds) / 60 })
            .OrderByDescending(x => x.Count).ThenByDescending(x => x.Users).Take(10).ToList();
        var sportIds = top.Select(t => t.SportId).ToList();
        var sports = await db.Sports.AsNoTracking().Where(s => sportIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
        var popular = top.Where(t => sports.ContainsKey(t.SportId)).Select(t =>
        {
            var s = sports[t.SportId];
            return new PopularSportDto(s.Id, s.Key, s.Name, s.Icon, t.Count, t.Users, t.Minutes);
        }).ToList();

        var languages = await db.Users.AsNoTracking().GroupBy(u => u.PreferredLanguage).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        return new AdminStatsDto(total, dau, wau, mau, sanctions.Where(s => s.Kind == SanctionKind.Suspend).Select(s => s.UserId).Distinct().Count(),
            sanctions.Where(s => s.Kind == SanctionKind.Ban).Select(s => s.UserId).Distinct().Count(), openTickets, list, popular, languages);
    }
}

/// <summary>
/// O3 — reports the nightly database backups. With docker-compose the backup folder is mounted read-only at
/// <c>Backups:Directory</c> and listed here; on hosts where a GitHub Actions workflow takes the backups the mode is "external".
/// </summary>
public sealed class BackupStatusService(IConfiguration config, IClock clock) : IBackupStatusService
{
    private static readonly string[] Extensions = [".gz", ".dump", ".sql", ".backup"];

    public Task<BackupStatusDto> GetAsync(CancellationToken ct = default)
    {
        var retention = config.GetValue("Backups:RetentionDays", 14);
        var schedule = config.GetValue<string>("Backups:Schedule") ?? "daily 03:00 UTC";
        var dir = config.GetValue<string>("Backups:Directory");
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
            return Task.FromResult(new BackupStatusDto(config.GetValue<string>("Backups:Mode") ?? "external", retention, schedule, null, null, []));

        var files = new DirectoryInfo(dir).EnumerateFiles("*", SearchOption.AllDirectories)
            .Where(f => Extensions.Contains(f.Extension, StringComparer.OrdinalIgnoreCase))
            .OrderByDescending(f => f.LastWriteTimeUtc).Take(60)
            .Select(f => new BackupFileDto(Path.GetRelativePath(dir, f.FullName), f.Length, new DateTimeOffset(f.LastWriteTimeUtc, TimeSpan.Zero)))
            .ToList();
        var last = files.FirstOrDefault()?.CreatedAt;
        // A daily job that has not written anything for more than a day and a bit is worth a red badge.
        var healthy = last is { } l && clock.UtcNow - l < TimeSpan.FromHours(26) && files[0].SizeBytes > 0;
        return Task.FromResult(new BackupStatusDto("directory", retention, schedule, last, healthy, files));
    }
}
