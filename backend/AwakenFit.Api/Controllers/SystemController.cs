using AwakenFit.Api.Infrastructure;
using AwakenFit.Application.Common;
using AwakenFit.Application.Diagnostics;
using AwakenFit.Application.FeatureFlags;
using AwakenFit.Application.Operations;
using AwakenFit.Application.Versioning;
using AwakenFit.Domain.FeatureFlags;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AwakenFit.Api.Controllers;

/// <summary>Public endpoints the client calls on every launch: version, maintenance status, feature flags, error reports.</summary>
[ApiController]
[AllowAnonymous]
[Produces("application/json")]
public sealed class SystemController(
    IVersionService versions,
    IMaintenanceService maintenance,
    IFeatureFlagService features,
    IErrorLogService errors,
    ICurrentUser currentUser) : ControllerBase
{
    /// <summary>Spec §3 — current web bundle version, native APK versions, APK URL + SHA-256 and changelog.</summary>
    /// <remarks>
    /// Example response:
    /// <c>{ "webVersion": "0.1.0", "minNativeVersion": "0.1.0", "latestNativeVersion": "0.1.0", "apkUrl": null, "apkSha256": null, "changelog": "" }</c>
    /// </remarks>
    [HttpGet("api/version")]
    [ResponseCache(NoStore = true)]
    public Task<VersionInfoDto> Version(CancellationToken ct) => versions.GetAsync(ct);

    /// <summary>O5 — maintenance state. Always reachable, even during maintenance.</summary>
    [HttpGet("api/system/status")]
    [ResponseCache(NoStore = true)]
    public async Task<object> Status(CancellationToken ct)
    {
        var m = await maintenance.GetAsync(ct);
        return new { maintenance = m, serverTime = DateTimeOffset.UtcNow };
    }

    /// <summary>G7 — the public Google OAuth web client id the sign-in button needs (null when Google sign-in is not configured).</summary>
    [HttpGet("api/auth/google/config")]
    public object GoogleConfig([FromServices] Microsoft.Extensions.Options.IOptions<AwakenFit.Infrastructure.Auth.GoogleAuthOptions> google) =>
        new { clientId = google.Value.ClientIds.FirstOrDefault(id => !string.IsNullOrWhiteSpace(id)) };

    /// <summary>O6 — feature flags evaluated for the caller (anonymous callers get the public answer).</summary>
    [HttpGet("api/features")]
    [ResponseCache(NoStore = true)]
    public Task<IReadOnlyDictionary<string, bool>> Features(CancellationToken ct) =>
        features.EvaluateAllAsync(new FeatureContext(currentUser.UserId, currentUser.Roles), ct);

    /// <summary>O4 — the frontend reports uncaught errors here. Content is scrubbed of tokens/passwords/e-mails before storage.</summary>
    [HttpPost("api/client-errors")]
    [EnableRateLimiting(RateLimitPolicies.ClientErrors)]
    [ProducesResponseType(202)]
    public async Task<IActionResult> ReportClientError(ClientErrorReport report, CancellationToken ct)
    {
        await errors.RecordClientAsync(report, currentUser.UserId, Request.Headers.UserAgent.ToString(), ct);
        return Accepted();
    }
}
