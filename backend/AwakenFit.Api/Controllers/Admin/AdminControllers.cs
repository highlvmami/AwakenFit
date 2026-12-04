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

/// <summary>Stage 2 — sports catalog management.</summary>
[Route("api/admin/sports")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminSportsController(Application.Catalog.ICatalogService catalog) : AdminControllerBase
{
    /// <summary>All sports, including inactive ones.</summary>
    [HttpGet]
    public Task<IReadOnlyList<Application.Catalog.SportDto>> List(CancellationToken ct) => catalog.ListSportsAsync(true, ct);

    /// <summary>Add a sport. Stat weights must add up to 1. Audited.</summary>
    [HttpPost]
    public Task<Application.Catalog.SportDto> Create(Application.Catalog.UpsertSportRequest request, CancellationToken ct) => catalog.CreateSportAsync(request, ct);

    /// <summary>Edit a sport (key is fixed). Deactivate instead of deleting. Audited.</summary>
    [HttpPut("{id:guid}")]
    public Task<Application.Catalog.SportDto> Update(Guid id, Application.Catalog.UpsertSportRequest request, CancellationToken ct) => catalog.UpdateSportAsync(id, request, ct);
}

/// <summary>Stage 2 — exercise library management (I5).</summary>
[Route("api/admin/exercises")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminExercisesController(Application.Catalog.ICatalogService catalog) : AdminControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<Application.Catalog.ExerciseDto>> List([FromQuery] Guid? sportId, [FromQuery] string? search, CancellationToken ct) =>
        catalog.ListExercisesAsync(new Application.Catalog.ExerciseQuery(sportId, null, search, IncludeInactive: true), ct);

    [HttpPost]
    public Task<Application.Catalog.ExerciseDto> Create(Application.Catalog.UpsertExerciseRequest request, CancellationToken ct) => catalog.CreateExerciseAsync(request, ct);

    [HttpPut("{id:guid}")]
    public Task<Application.Catalog.ExerciseDto> Update(Guid id, Application.Catalog.UpsertExerciseRequest request, CancellationToken ct) => catalog.UpdateExerciseAsync(id, request, ct);
}

/// <summary>Stage 2 — built-in templates and programs (B4).</summary>
[Route("api/admin/templates")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminTemplatesController(Application.Templates.ITemplateService templates) : AdminControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<Application.Templates.TemplateDto>> List(CancellationToken ct) => templates.ListBuiltInAsync(ct);

    [HttpPost]
    public Task<Application.Templates.TemplateDto> Create(Application.Templates.UpsertTemplateRequest request, CancellationToken ct) => templates.CreateBuiltInAsync(request, ct);

    [HttpPut("{id:guid}")]
    public Task<Application.Templates.TemplateDto> Update(Guid id, Application.Templates.UpsertTemplateRequest request, CancellationToken ct) => templates.UpdateBuiltInAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await templates.DeleteBuiltInAsync(id, ct);
        return NoContent();
    }
}

/// <summary>Stage 2 — workout logging limits and photo rules.</summary>
[Route("api/admin/settings/workout-rules")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminWorkoutRulesController(Application.Settings.ISystemSettingsService settings) : AdminControllerBase
{
    [HttpGet]
    public Task<Domain.Workouts.WorkoutRules> Get(CancellationToken ct) => settings.GetWorkoutRulesAsync(ct);

    /// <summary>Replace all rules (validated ranges). Audited with before/after.</summary>
    [HttpPut]
    public Task<Domain.Workouts.WorkoutRules> Update(Domain.Workouts.WorkoutRules rules, CancellationToken ct) => settings.UpdateWorkoutRulesAsync(rules, ct);
}

/// <summary>Stage 2 — review queue for suspicious photo workouts. Moderators can decide too.</summary>
[Route("api/admin/reviews")]
public sealed class AdminReviewsController(Application.Workouts.IReviewService reviews) : AdminControllerBase
{
    [HttpGet]
    public Task<PagedResult<Application.Workouts.ReviewItemDto>> List([FromQuery] Application.Workouts.ReviewQuery query, CancellationToken ct) => reviews.ListAsync(query, ct);

    [HttpGet("count")]
    public async Task<object> Count(CancellationToken ct) => new { pending = await reviews.PendingCountAsync(ct) };

    [HttpPost("{workoutId:guid}/approve")]
    public Task<Application.Workouts.ReviewItemDto> Approve(Guid workoutId, CancellationToken ct) => reviews.ApproveAsync(workoutId, ct);

    [HttpPost("{workoutId:guid}/reject")]
    public Task<Application.Workouts.ReviewItemDto> Reject(Guid workoutId, Application.Workouts.ReviewDecisionRequest request, CancellationToken ct) =>
        reviews.RejectAsync(workoutId, request, ct);
}

/// <summary>Stage 3 — a user's progression: level, XP, stats, free points, temporary password and reset.</summary>
[Route("api/admin/users/{id:guid}")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminUserProgressController(Application.Progression.IProgressionService progression,
    Application.Auth.IAccountService accounts) : AdminControllerBase
{
    [HttpGet("progress")]
    public Task<Application.Progression.ProgressDto> Get(Guid id, CancellationToken ct) => progression.GetForUserAsync(id, ct);

    /// <summary>Set total XP, training stat values and bonus points. Stored as an audited ledger adjustment.</summary>
    [HttpPut("progress")]
    public Task<Application.Progression.ProgressDto> Update(Guid id, Application.Progression.AdminProgressUpdate request, CancellationToken ct) =>
        progression.AdminUpdateAsync(id, request, ct);

    /// <summary>Reset the user's game progress (workout history stays). Audited.</summary>
    [HttpPost("reset-progress")]
    public async Task<Application.Progression.ProgressDto> Reset(Guid id, CancellationToken ct)
    {
        await progression.ResetAsync(id, Application.Progression.ResetMode.GameOnly, byAdmin: true, ct);
        return await progression.GetForUserAsync(id, ct);
    }

    /// <summary>Spec §2 — temporary password; the user must change it at next sign-in. Shown once, never logged.</summary>
    [HttpPost("temporary-password")]
    public Task<Application.Auth.TemporaryPasswordDto> TemporaryPassword(Guid id, CancellationToken ct) =>
        accounts.IssueTemporaryPasswordAsync(id, ct);
}

/// <summary>Stage 3 — every progression number (spec §4): XP curve, stat costs, points, fatigue, bonuses, anti-cheat, derived values.</summary>
[Route("api/admin/settings/game-balance")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminGameBalanceController(Application.Settings.ISystemSettingsService settings) : AdminControllerBase
{
    [HttpGet]
    public Task<Domain.Progression.GameBalance> Get(CancellationToken ct) => settings.GetGameBalanceAsync(ct);

    /// <summary>Replace the balance (validated ranges). Audited. New values apply to workouts saved from now on.</summary>
    [HttpPut]
    public Task<Domain.Progression.GameBalance> Update(Domain.Progression.GameBalance balance, CancellationToken ct) =>
        settings.UpdateGameBalanceAsync(balance, ct);

    /// <summary>Defaults, for the "reset to defaults" button.</summary>
    [HttpGet("defaults")]
    public Domain.Progression.GameBalance Defaults() => new();
}
