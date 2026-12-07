using AwakenFit.Application.Admin;
using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Users;
using AwakenFit.Infrastructure.Identity;
using AwakenFit.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Infrastructure.Admin;

public sealed class AdminUserService(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    IAuditService audit,
    ICurrentUser currentUser,
    IClock clock) : IAdminUserService
{
    public async Task<PagedResult<AdminUserListItem>> ListAsync(AdminUserQuery query, CancellationToken ct = default)
    {
        var page = new PageRequest(query.Page, query.PageSize);
        var q = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim().ToUpperInvariant();
            q = q.Where(u => u.NormalizedUserName!.Contains(s) || u.NormalizedEmail!.Contains(s));
        }
        if (!string.IsNullOrWhiteSpace(query.Role))
        {
            var roleId = await db.Roles.Where(r => r.Name == query.Role).Select(r => r.Id).FirstOrDefaultAsync(ct);
            q = q.Where(u => db.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == roleId));
        }

        var total = await q.CountAsync(ct);
        var pageUsers = await q.OrderByDescending(u => u.CreatedAt).Skip(page.Skip).Take(page.SafePageSize).ToListAsync(ct);
        var items = await ProjectAsync(pageUsers, ct);
        return new PagedResult<AdminUserListItem>(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<AdminUserListItem> GetAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct)
                   ?? throw new NotFoundException("User not found");
        return (await ProjectAsync(new[] { user }, ct))[0];
    }

    public async Task<AdminUserListItem> SetRolesAsync(Guid userId, SetRolesRequest request, CancellationToken ct = default)
    {
        var wanted = request.Roles.Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(r => Roles.All.FirstOrDefault(x => string.Equals(x, r, StringComparison.OrdinalIgnoreCase))
                         ?? throw new ValidationAppException("UNKNOWN_ROLE", $"Unknown role '{r}'"))
            .ToHashSet();
        wanted.Add(Roles.User); // every account keeps the base role

        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException("User not found");
        if (user.Id == currentUser.UserId && !wanted.Contains(Roles.Admin))
            throw new ValidationAppException("CANNOT_DEMOTE_SELF", "You cannot remove your own Admin role");

        var current = (await users.GetRolesAsync(user)).ToHashSet();
        var toAdd = wanted.Except(current).ToList();
        var toRemove = current.Except(wanted).ToList();
        if (toAdd.Count > 0) await users.AddToRolesAsync(user, toAdd);
        if (toRemove.Count > 0) await users.RemoveFromRolesAsync(user, toRemove);

        audit.Record(AuditActions.UserRolesChanged, "User", user.Id.ToString(),
            new { roles = current.OrderBy(r => r) }, new { roles = wanted.OrderBy(r => r) });
        await db.SaveChangesAsync(ct);
        return await GetAsync(userId, ct);
    }

    public async Task<AdminDashboardDto> GetDashboardAsync(CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var weekAgo = now.AddDays(-7);
        var dayAgo = now.AddDays(-1);
        var version = await db.AppVersionInfos.AsNoTracking().FirstOrDefaultAsync(ct);
        var maintenance = await db.MaintenanceStates.AsNoTracking().FirstOrDefaultAsync(ct);
        return new AdminDashboardDto(
            await db.Users.CountAsync(ct),
            await db.Users.CountAsync(u => u.CreatedAt >= weekAgo, ct),
            await db.UserSessions.CountAsync(s => s.RevokedAt == null && s.ExpiresAt > now, ct),
            await db.ErrorLogs.CountAsync(e => e.CreatedAt >= dayAgo, ct),
            maintenance?.Enabled ?? false,
            version?.WebVersion ?? "0.0.0",
            version?.LatestNativeVersion ?? "0.0.0");
    }

    private async Task<List<AdminUserListItem>> ProjectAsync(IReadOnlyCollection<ApplicationUser> list, CancellationToken ct)
    {
        var ids = list.Select(u => u.Id).ToList();
        var now = clock.UtcNow;
        var roles = await (from ur in db.UserRoles
                           join r in db.Roles on ur.RoleId equals r.Id
                           where ids.Contains(ur.UserId)
                           select new { ur.UserId, r.Name }).ToListAsync(ct);
        var sessions = await db.UserSessions.Where(s => ids.Contains(s.UserId) && s.RevokedAt == null && s.ExpiresAt > now)
            .GroupBy(s => s.UserId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);

        var sanctions = (await db.UserSanctions.AsNoTracking()
                .Where(s => ids.Contains(s.UserId) && s.LiftedAt == null && (s.Until == null || s.Until > now)).ToListAsync(ct))
            .GroupBy(s => s.UserId).ToDictionary(g => g.Key, g => g.OrderByDescending(s => s.CreatedAt).First());

        return list.Select(u =>
        {
            var sanction = sanctions.GetValueOrDefault(u.Id);
            return new AdminUserListItem(u.Id, u.UserName ?? "", u.Email ?? "",
                roles.Where(r => r.UserId == u.Id).Select(r => r.Name!).OrderBy(r => r).ToList(),
                u.CreatedAt, u.LockoutEnd, sessions.FirstOrDefault(s => s.Key == u.Id)?.Count ?? 0, sanction?.Kind.ToString(), sanction?.Until);
        }).ToList();
    }
}
