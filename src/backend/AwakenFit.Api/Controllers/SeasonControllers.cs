using AwakenFit.Api.Controllers.Admin;
using AwakenFit.Application.Seasons;
using AwakenFit.Application.Settings;
using AwakenFit.Domain.Seasons;
using AwakenFit.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AwakenFit.Api.Controllers;

/// <summary>Stage 12 — seasons and the free season pass (E4), events (F1) and prestige (J5).</summary>
[Route("api/seasons")]
public sealed class SeasonsController(ISeasonService seasons) : UserControllerBase
{
    /// <summary>The running season with your pass progress, older seasons with rewards left to claim, events and prestige.</summary>
    [HttpGet]
    public Task<SeasonsOverviewDto> Overview(CancellationToken ct) => seasons.OverviewAsync(ct);

    /// <summary>Claims every reached tier of a season's pass. Free: nothing in AwakenFit is sold for real money.</summary>
    [HttpPost("{id:guid}/claim")]
    public Task<ClaimResultDto> Claim(Guid id, CancellationToken ct) => seasons.ClaimAsync(id, ct);

    [HttpGet("events/{key}")]
    public Task<SeasonEventDto> Event(string key, CancellationToken ct) => seasons.EventAsync(key, ct);

    /// <summary>Workout XP earned inside the event.</summary>
    [HttpGet("events/{key}/leaderboard")]
    public Task<EventLeaderboardDto> EventBoard(string key, CancellationToken ct) => seasons.EventLeaderboardAsync(key, ct);

    [HttpGet("prestige")]
    public Task<PrestigeDto> Prestige(CancellationToken ct) => seasons.PrestigeInfoAsync(ct);

    /// <summary>J5 — starts again from level 1 for a permanent XP bonus, a frame and a title. History and cosmetics stay.</summary>
    [HttpPost("prestige")]
    public Task<PrestigeDto> DoPrestige(CancellationToken ct) => seasons.PrestigeAsync(ct);
}

[Route("api/admin/seasons")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminSeasonsController(IAdminSeasonService admin, ISystemSettingsService settings) : AdminControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<SeasonDto>> Seasons(CancellationToken ct) => admin.SeasonsAsync(ct);

    [HttpPost]
    public Task<SeasonDto> Create(SaveSeasonRequest request, CancellationToken ct) => admin.SaveSeasonAsync(null, request, ct);

    [HttpPut("{id:guid}")]
    public Task<SeasonDto> Update(Guid id, SaveSeasonRequest request, CancellationToken ct) => admin.SaveSeasonAsync(id, request, ct);

    /// <summary>Only a season that has not started yet.</summary>
    [HttpDelete("{id:guid}")]
    public Task Delete(Guid id, CancellationToken ct) => admin.DeleteSeasonAsync(id, ct);

    [HttpGet("events")]
    public Task<IReadOnlyList<SeasonEvent>> Events(CancellationToken ct) => admin.EventsAsync(ct);

    [HttpPost("events")]
    public Task<SeasonEvent> CreateEvent(SaveEventRequest request, CancellationToken ct) => admin.SaveEventAsync(null, request, ct);

    [HttpPut("events/{id:guid}")]
    public Task<SeasonEvent> UpdateEvent(Guid id, SaveEventRequest request, CancellationToken ct) => admin.SaveEventAsync(id, request, ct);

    [HttpDelete("events/{id:guid}")]
    public Task DeleteEvent(Guid id, CancellationToken ct) => admin.DeleteEventAsync(id, ct);

    /// <summary>Prestige rules and pass limits.</summary>
    [HttpGet("settings")]
    public Task<SeasonSettings> Settings(CancellationToken ct) => settings.GetSeasonsAsync(ct);

    [HttpGet("settings/defaults")]
    public SeasonSettings Defaults() => new();

    [HttpPut("settings")]
    public Task<SeasonSettings> SaveSettings(SeasonSettings value, CancellationToken ct) => settings.UpdateSeasonsAsync(value, ct);
}
