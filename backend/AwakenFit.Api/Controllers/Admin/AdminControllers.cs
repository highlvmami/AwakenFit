using AwakenFit.Application.Admin;
using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Application.Diagnostics;
using AwakenFit.Application.FeatureFlags;
using AwakenFit.Application.Operations;
using AwakenFit.Application.Sessions;
using AwakenFit.Application.Versioning;
using AwakenFit.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AwakenFit.Api.Controllers.Admin;

/// <summary>
/// Base for /api/admin endpoints (G3). The base allows Admin and Moderator; admin-only
/// controllers/actions add <c>[Authorize(Roles = Roles.Admin)]</c> (multiple Authorize attributes are AND-ed).
/// </summary>
[ApiController]
[Authorize(Roles = Roles.Staff)]
[Produces("application/json")]
public abstract class AdminControllerBase : ControllerBase;

/// <summary>Admin dashboard numbers.</summary>
[Route("api/admin/dashboard")]
public sealed class AdminDashboardController(IAdminUserService users) : AdminControllerBase
{
    /// <summary>Totals for the admin home screen.</summary>
    [HttpGet]
    public Task<AdminDashboardDto> Get(CancellationToken ct) => users.GetDashboardAsync(ct);
}

/// <summary>User management (stage 1: list, inspect, roles, sign out everywhere).</summary>
[Route("api/admin/users")]
public sealed class AdminUsersController(IAdminUserService users, ISessionService sessions) : AdminControllerBase
{
    /// <summary>Search users by username/e-mail and filter by role.</summary>
    [HttpGet]
    public Task<PagedResult<AdminUserListItem>> List([FromQuery] AdminUserQuery query, CancellationToken ct) =>
        users.ListAsync(query, ct);

    /// <summary>One user.</summary>
    [HttpGet("{id:guid}")]
    public Task<AdminUserListItem> Get(Guid id, CancellationToken ct) => users.GetAsync(id, ct);

    /// <summary>Replace a user's roles. Audited. "User" is always kept.</summary>
    /// <remarks>Example body: <c>{ "roles": ["User", "Moderator"] }</c></remarks>
    [HttpPut("{id:guid}/roles")]
    [Authorize(Roles = Roles.Admin)]
    public Task<AdminUserListItem> SetRoles(Guid id, SetRolesRequest request, CancellationToken ct) =>
        users.SetRolesAsync(id, request, ct);

    /// <summary>Sign the user out on every device. Audited.</summary>
    [HttpDelete("{id:guid}/sessions")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<object> RevokeSessions(Guid id, CancellationToken ct) =>
        new { revoked = await sessions.AdminRevokeAllAsync(id, ct) };
}

/// <summary>Append-only audit trail of admin actions.</summary>
[Route("api/admin/audit-logs")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminAuditController(IAuditService audit) : AdminControllerBase
{
    /// <summary>Newest first. Filter by action, entity type or actor.</summary>
    [HttpGet]
    public Task<PagedResult<AuditLogDto>> List([FromQuery] AuditLogQuery query, CancellationToken ct) => audit.ListAsync(query, ct);
}

/// <summary>O6 — feature flag management.</summary>
[Route("api/admin/feature-flags")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminFeatureFlagsController(IFeatureFlagService flags) : AdminControllerBase
{
    /// <summary>All flags with their rollout rules.</summary>
    [HttpGet]
    public Task<IReadOnlyList<FeatureFlagDto>> List(CancellationToken ct) => flags.ListAsync(ct);

    /// <summary>Create a flag.</summary>
    /// <remarks>Example: <c>{ "key": "gates.beta", "description": "...", "enabled": true, "rolloutPercent": 20, "allowedRoles": [], "allowedUserIds": [] }</c></remarks>
    [HttpPost]
    public Task<FeatureFlagDto> Create(UpsertFeatureFlagRequest request, CancellationToken ct) => flags.CreateAsync(request, ct);

    /// <summary>Update a flag (enable, percentage, roles, users).</summary>
    [HttpPut("{key}")]
    public Task<FeatureFlagDto> Update(string key, UpsertFeatureFlagRequest request, CancellationToken ct) =>
        flags.UpdateAsync(key, request, ct);

    /// <summary>Delete a flag.</summary>
    [HttpDelete("{key}")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Delete(string key, CancellationToken ct)
    {
        await flags.DeleteAsync(key, ct);
        return NoContent();
    }
}

/// <summary>Spec §3 — version and changelog management.</summary>
[Route("api/admin/version")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminVersionController(IVersionService versions) : AdminControllerBase
{
    /// <summary>Current values.</summary>
    [HttpGet]
    public Task<VersionInfoDto> Get(CancellationToken ct) => versions.GetAsync(ct);

    /// <summary>Change versions. Raising webVersion makes clients reload; raising latestNativeVersion offers the APK; raising minNativeVersion forces it.</summary>
    [HttpPut]
    public Task<VersionInfoDto> Update(UpdateVersionRequest request, CancellationToken ct) => versions.UpdateAsync(request, ct);
}

/// <summary>O5 — maintenance switch.</summary>
[Route("api/admin/maintenance")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminMaintenanceController(IMaintenanceService maintenance) : AdminControllerBase
{
    /// <summary>Current state.</summary>
    [HttpGet]
    public Task<MaintenanceDto> Get(CancellationToken ct) => maintenance.GetAsync(ct);

    /// <summary>Turn maintenance on/off with an optional message and estimated end time.</summary>
    [HttpPut]
    public Task<MaintenanceDto> Set(SetMaintenanceRequest request, CancellationToken ct) => maintenance.SetAsync(request, ct);
}

/// <summary>O4 — captured backend and frontend errors.</summary>
[Route("api/admin/errors")]
public sealed class AdminErrorsController(IErrorLogService errors) : AdminControllerBase
{
    /// <summary>Newest first. <c>source</c> = Backend | Frontend.</summary>
    [HttpGet]
    public Task<PagedResult<ErrorLogDto>> List([FromQuery] ErrorLogQuery query, CancellationToken ct) => errors.ListAsync(query, ct);
}
