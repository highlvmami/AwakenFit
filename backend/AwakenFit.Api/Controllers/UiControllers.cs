using AwakenFit.Application.Settings;
using AwakenFit.Domain.Users;
using AwakenFit.Domain.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AwakenFit.Api.Controllers;

/// <summary>G4 themes, G5 sound, M10 accessibility and G6 onboarding state of the signed-in user.</summary>
[Route("api/me/ui")]
public sealed class UiController(IUiService ui) : UserControllerBase
{
    [HttpGet]
    public Task<UiStateDto> Get(CancellationToken ct) => ui.GetAsync(ct);

    [HttpPut("preferences")]
    public Task<UiStateDto> Save(UiPreferences preferences, CancellationToken ct) => ui.SavePreferencesAsync(preferences, ct);

    /// <summary>G6 — the Awakening onboarding was finished or skipped.</summary>
    [HttpPost("onboarding")]
    public Task<UiStateDto> CompleteOnboarding(CancellationToken ct) => ui.CompleteOnboardingAsync(ct);

    /// <summary>The health notice (spec §11) was read and accepted.</summary>
    [HttpPost("health-notice")]
    public Task<UiStateDto> AcceptHealthNotice(CancellationToken ct) => ui.AcceptHealthNoticeAsync(ct);
}

/// <summary>Default theme and health notice for screens shown before sign-in.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/ui/defaults")]
public sealed class PublicUiController(IUiService ui) : ControllerBase
{
    [HttpGet]
    public Task<PublicUiDto> Get(CancellationToken ct) => ui.GetPublicAsync(ct);
}

/// <summary>Stage 5 — interface defaults: theme, text size, sound, onboarding switch and health notice.</summary>
[Authorize(Roles = Roles.Admin)]
[Route("api/admin/settings/ui-defaults")]
public sealed class AdminUiDefaultsController(IUiService ui) : Admin.AdminControllerBase
{
    [HttpGet]
    public Task<UiDefaults> Get(CancellationToken ct) => ui.GetDefaultsAsync(ct);

    [HttpPut]
    public Task<UiDefaults> Save(UiDefaults defaults, CancellationToken ct) => ui.SaveDefaultsAsync(defaults, ct);

    [HttpGet("defaults")]
    public UiDefaults Factory() => new();

    /// <summary>Show the onboarding and health notice to this user again.</summary>
    [HttpPost("/api/admin/users/{id:guid}/reset-onboarding")]
    public async Task<IActionResult> ResetOnboarding(Guid id, CancellationToken ct)
    {
        await ui.ResetOnboardingAsync(id, ct);
        return NoContent();
    }
}
