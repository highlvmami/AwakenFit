using AwakenFit.Application.Common;

namespace AwakenFit.Application.Admin;

public sealed record AdminUserListItem(Guid Id, string UserName, string Email, IReadOnlyList<string> Roles,
    DateTimeOffset CreatedAt, DateTimeOffset? LockoutEnd, int ActiveSessions);

public sealed record AdminUserQuery(string? Search = null, string? Role = null, int Page = 1, int PageSize = 25);

public sealed record SetRolesRequest(IReadOnlyList<string> Roles);

public sealed record AdminDashboardDto(int TotalUsers, int NewUsersLast7Days, int ActiveSessions,
    int ErrorsLast24Hours, bool MaintenanceEnabled, string WebVersion, string LatestNativeVersion);

public interface IAdminUserService
{
    Task<PagedResult<AdminUserListItem>> ListAsync(AdminUserQuery query, CancellationToken ct = default);
    Task<AdminUserListItem> GetAsync(Guid userId, CancellationToken ct = default);
    Task<AdminUserListItem> SetRolesAsync(Guid userId, SetRolesRequest request, CancellationToken ct = default);
    Task<AdminDashboardDto> GetDashboardAsync(CancellationToken ct = default);
}
