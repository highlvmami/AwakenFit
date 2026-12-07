using System.IdentityModel.Tokens.Jwt;
using AwakenFit.Api.Controllers.Admin;
using AwakenFit.Api.Infrastructure;
using AwakenFit.Application.Admin;
using AwakenFit.Application.Common;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Support;
using AwakenFit.Domain.Operations;
using AwakenFit.Domain.Support;
using AwakenFit.Domain.Users;
using AwakenFit.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AwakenFit.Api.Controllers;

// ================================================================================================ user side

/// <summary>P1 — announcement banners for the signed-in user.</summary>
[Route("api/announcements")]
public sealed class AnnouncementsController(IAnnouncementService announcements) : UserControllerBase
{
    /// <summary>Active banners, newest first, in the user's language.</summary>
    [HttpGet]
    public Task<IReadOnlyList<UserAnnouncementDto>> Active(CancellationToken ct) => announcements.ActiveAsync(ct);

    /// <summary>Hide a banner (the notification stays in the list).</summary>
    [HttpPost("{id:guid}/dismiss")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Dismiss(Guid id, CancellationToken ct)
    {
        await announcements.DismissAsync(id, ct);
        return NoContent();
    }
}

/// <summary>P4 — bug reports and suggestions.</summary>
[Route("api/support/tickets")]
public sealed class SupportController(ISupportService support) : UserControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<TicketSummaryDto>> Mine(CancellationToken ct) => support.MineAsync(ct);

    /// <summary>
    /// multipart/form-data: <c>kind</c> (Bug/Suggestion/Other), <c>subject</c>, <c>body</c>, optional <c>page</c>, <c>appVersion</c>,
    /// <c>platform</c> and <c>file</c> (screenshot).
    /// </summary>
    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.Uploads)]
    [RequestSizeLimit(30_000_000)]
    [Consumes("multipart/form-data")]
    public async Task<TicketDto> Create([FromForm] TicketKind kind, [FromForm] string subject, [FromForm] string body, [FromForm] string? page,
        [FromForm] string? appVersion, [FromForm] string? platform, IFormFile? file, CancellationToken ct)
    {
        var request = new CreateTicketRequest(kind, subject, body, page, appVersion, platform);
        if (file is null || file.Length == 0) return await support.CreateAsync(request, null, 0, ct);
        await using var stream = file.OpenReadStream();
        return await support.CreateAsync(request, stream, file.Length, ct);
    }

    /// <summary>The thread; marks staff replies as seen.</summary>
    [HttpGet("{id:guid}")]
    public Task<TicketDto> Get(Guid id, CancellationToken ct) => support.GetAsync(id, ct);

    /// <summary>Add a message (writing to a solved ticket re-opens it).</summary>
    [HttpPost("{id:guid}/reply")]
    public Task<TicketDto> Reply(Guid id, TicketReplyRequest request, CancellationToken ct) => support.ReplyAsync(id, request, ct);

    [HttpGet("{id:guid}/screenshot")]
    [Produces("image/jpeg")]
    public async Task<IActionResult> Screenshot(Guid id, CancellationToken ct)
    {
        var bytes = await support.ScreenshotAsync(id, ct);
        Response.Headers.CacheControl = "private, no-store";
        return File(bytes, "image/jpeg");
    }
}

/// <summary>P2 — lets the web app show the "viewing as …" banner.</summary>
[Route("api/view-as")]
public sealed class ViewAsStatusController : UserControllerBase
{
    [HttpGet]
    public ViewAsStatusDto Get()
    {
        var viewer = User.FindFirst(AwakenClaims.ViewAs)?.Value;
        if (viewer is null) return new ViewAsStatusDto(false, null, null, null, null, null);
        var exp = long.TryParse(User.FindFirst(JwtRegisteredClaimNames.Exp)?.Value, out var e) ? DateTimeOffset.FromUnixTimeSeconds(e) : (DateTimeOffset?)null;
        return new ViewAsStatusDto(true, Guid.TryParse(viewer, out var v) ? v : null, User.FindFirst(AwakenClaims.ViewAsName)?.Value,
            Guid.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value,
                out var u) ? u : null,
            User.FindFirst(JwtRegisteredClaimNames.UniqueName)?.Value ?? User.Identity?.Name, exp);
    }
}

// ================================================================================================ admin side

/// <summary>Spec §10 — statistics: active users, daily workouts, popular sports.</summary>
[Route("api/admin/stats")]
public sealed class AdminStatsController(IAdminStatsService stats) : AdminControllerBase
{
    /// <summary><c>days</c> = 7–90 (default 30).</summary>
    [HttpGet]
    public Task<AdminStatsDto> Get([FromQuery] int days = 30, CancellationToken ct = default) => stats.GetAsync(days, ct);
}

/// <summary>Stage 13 numbers: batch size, bulk limits, suspension limits, view-as time, support limits.</summary>
[Route("api/admin/settings/admin-ops")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminOpsSettingsController(ISystemSettingsService settings) : AdminControllerBase
{
    [HttpGet]
    public Task<AdminOpsSettings> Get(CancellationToken ct) => settings.GetAdminOpsAsync(ct);

    [HttpGet("defaults")]
    public AdminOpsSettings Defaults() => new();

    /// <summary>Replace all values (validated). Audited with before/after.</summary>
    [HttpPut]
    public Task<AdminOpsSettings> Update(AdminOpsSettings value, CancellationToken ct) => settings.UpdateAdminOpsAsync(value, ct);
}

/// <summary>P1 — announcements: in-app banner + notification (+ push), targeted and optionally scheduled.</summary>
[Route("api/admin/announcements")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminAnnouncementsController(IAdminAnnouncementService announcements) : AdminControllerBase
{
    [HttpGet]
    public Task<PagedResult<AnnouncementDto>> List([FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default) =>
        announcements.ListAsync(page, pageSize, ct);

    [HttpGet("{id:guid}")]
    public Task<AnnouncementDto> Get(Guid id, CancellationToken ct) => announcements.GetAsync(id, ct);

    /// <summary>
    /// Create. Without <c>scheduledAt</c> it goes out now. Example:
    /// <c>{ "title": { "tr": "Bakım", "en": "Maintenance" }, "body": { "tr": "…" }, "push": true, "audience": { "minLevel": 5, "cityId": null } }</c>
    /// </summary>
    [HttpPost]
    public Task<AnnouncementDto> Create(AnnouncementRequest request, CancellationToken ct) => announcements.CreateAsync(request, ct);

    /// <summary>Edit while it is still scheduled.</summary>
    [HttpPut("{id:guid}")]
    public Task<AnnouncementDto> Update(Guid id, AnnouncementRequest request, CancellationToken ct) => announcements.UpdateAsync(id, request, ct);

    /// <summary>Cancel a scheduled one, stop one being sent, or withdraw a sent one (banners disappear).</summary>
    [HttpPost("{id:guid}/cancel")]
    public Task<AnnouncementDto> Cancel(Guid id, CancellationToken ct) => announcements.CancelAsync(id, ct);
}

/// <summary>How many people an audience reaches (for announcements and bulk grants).</summary>
[Route("api/admin/audience")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminAudienceController(IAdminAnnouncementService announcements) : AdminControllerBase
{
    [HttpPost("preview")]
    public Task<AudiencePreviewDto> Preview(Audience audience, CancellationToken ct) => announcements.PreviewAsync(audience, ct);
}

/// <summary>Spec §10 — send gold, diamonds and/or an item to everyone or a filtered audience.</summary>
[Route("api/admin/bulk-grants")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminBulkGrantsController(IAdminBulkGrantService grants) : AdminControllerBase
{
    [HttpGet]
    public Task<PagedResult<BulkGrantDto>> List([FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default) =>
        grants.ListAsync(page, pageSize, ct);

    [HttpGet("{id:guid}")]
    public Task<BulkGrantDto> Get(Guid id, CancellationToken ct) => grants.GetAsync(id, ct);

    /// <summary>Example: <c>{ "gold": 500, "diamonds": 0, "itemKey": "potion-hp-small", "quantity": 3, "reason": "Server outage", "notify": true }</c></summary>
    [HttpPost]
    public Task<BulkGrantDto> Create(BulkGrantRequest request, CancellationToken ct) => grants.CreateAsync(request, ct);

    /// <summary>Stops it; people already paid keep what they got.</summary>
    [HttpPost("{id:guid}/cancel")]
    public Task<BulkGrantDto> Cancel(Guid id, CancellationToken ct) => grants.CancelAsync(id, ct);
}

/// <summary>Spec §10 — suspend / ban. Moderators may suspend briefly; bans and long suspensions need an Admin.</summary>
[Route("api/admin/users/{id:guid}")]
public sealed class AdminSanctionsController(ISanctionService sanctions, IViewAsService viewAs) : AdminControllerBase
{
    [HttpGet("sanctions")]
    public Task<IReadOnlyList<SanctionDto>> List(Guid id, CancellationToken ct) => sanctions.ListAsync(id, ct);

    /// <summary>Example: <c>{ "kind": "Suspend", "reason": "Spam", "days": 3 }</c> or <c>{ "kind": "Ban", "reason": "Cheating" }</c>. Signs the user out everywhere.</summary>
    [HttpPost("sanctions")]
    public Task<SanctionDto> Apply(Guid id, SanctionRequest request, CancellationToken ct) => sanctions.ApplyAsync(id, request, ct);

    /// <summary>Lift the active suspension or ban.</summary>
    [HttpDelete("sanctions")]
    public Task<SanctionDto?> Lift(Guid id, CancellationToken ct) => sanctions.LiftAsync(id, ct);

    /// <summary>
    /// P2 — a short read-only token to see the app as this user. Audited with the reason. Progress photos, private chat and every
    /// write are blocked while it is used.
    /// </summary>
    [HttpPost("view-as")]
    [Authorize(Roles = Roles.Admin)]
    public Task<ViewAsDto> ViewAs(Guid id, ViewAsRequest request, CancellationToken ct) => viewAs.StartAsync(id, request, ct);
}

/// <summary>P4 — the support inbox.</summary>
[Route("api/admin/support")]
public sealed class AdminSupportController(IAdminSupportService support) : AdminControllerBase
{
    /// <summary>Unanswered first. Filter by status, kind, or search subject / exact username.</summary>
    [HttpGet]
    public Task<PagedResult<TicketSummaryDto>> List([FromQuery] AdminTicketQuery query, CancellationToken ct) => support.ListAsync(query, ct);

    [HttpGet("{id:guid}")]
    public Task<TicketDto> Get(Guid id, CancellationToken ct) => support.GetAsync(id, ct);

    /// <summary>Reply (the user gets a notification). A new ticket moves to InReview.</summary>
    [HttpPost("{id:guid}/reply")]
    public Task<TicketDto> Reply(Guid id, TicketReplyRequest request, CancellationToken ct) => support.ReplyAsync(id, request, ct);

    /// <summary>Open / InReview / Solved (the user gets a notification).</summary>
    [HttpPut("{id:guid}/status")]
    public Task<TicketDto> Status(Guid id, TicketStatusRequest request, CancellationToken ct) => support.SetStatusAsync(id, request, ct);

    [HttpGet("{id:guid}/screenshot")]
    [Produces("image/jpeg")]
    public async Task<IActionResult> Screenshot(Guid id, CancellationToken ct)
    {
        var bytes = await support.ScreenshotAsync(id, ct);
        Response.Headers.CacheControl = "private, no-store";
        return File(bytes, "image/jpeg");
    }
}

/// <summary>O3 — nightly database backups as the server sees them.</summary>
[Route("api/admin/backups")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminBackupsController(IBackupStatusService backups) : AdminControllerBase
{
    [HttpGet]
    public Task<BackupStatusDto> Get(CancellationToken ct) => backups.GetAsync(ct);
}
