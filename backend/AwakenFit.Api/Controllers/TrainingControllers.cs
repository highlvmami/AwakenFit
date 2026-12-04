using AwakenFit.Api.Infrastructure;
using AwakenFit.Application.Catalog;
using AwakenFit.Application.Common;
using AwakenFit.Application.Photos;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Templates;
using AwakenFit.Application.Workouts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AwakenFit.Api.Controllers;

[ApiController]
[Authorize]
[Produces("application/json")]
public abstract class UserControllerBase : ControllerBase;

/// <summary>Sports catalog (spec §5).</summary>
[Route("api/sports")]
public sealed class SportsController(ICatalogService catalog) : UserControllerBase
{
    /// <summary>Active sports ordered for the picker.</summary>
    [HttpGet]
    public Task<IReadOnlyList<SportDto>> List(CancellationToken ct) => catalog.ListSportsAsync(false, ct);
}

/// <summary>I5 — exercise library.</summary>
[Route("api/exercises")]
public sealed class ExercisesController(ICatalogService catalog, IWorkoutService workouts) : UserControllerBase
{
    /// <summary>Filter by sport, muscle group or name.</summary>
    [HttpGet]
    public Task<IReadOnlyList<ExerciseDto>> List([FromQuery] Guid? sportId, [FromQuery] string? muscle, [FromQuery] string? search, CancellationToken ct) =>
        catalog.ListExercisesAsync(new ExerciseQuery(sportId, muscle, search), ct);

    /// <summary>One exercise with form tips and common mistakes.</summary>
    [HttpGet("{id:guid}")]
    public Task<ExerciseDto> Get(Guid id, CancellationToken ct) => catalog.GetExerciseAsync(id, ct);

    /// <summary>The caller's history for this exercise: last sets (I2), last note (I9), e1RM series (I4).</summary>
    [HttpGet("{id:guid}/history")]
    public Task<ExerciseHistoryDto> History(Guid id, [FromQuery] int limit = 30, CancellationToken ct = default) =>
        workouts.GetExerciseHistoryAsync(id, limit, ct);
}

/// <summary>Workout logging.</summary>
[Route("api/workouts")]
public sealed class WorkoutsController(IWorkoutService workouts) : UserControllerBase
{
    /// <summary>The caller's workouts, newest first.</summary>
    [HttpGet]
    public Task<PagedResult<WorkoutDto>> List([FromQuery] WorkoutQuery query, CancellationToken ct) => workouts.ListAsync(query, ct);

    /// <summary>Log a workout. Idempotent on <c>clientId</c>: 201 when created, 200 when it already existed (offline retry).</summary>
    [HttpPost]
    [ProducesResponseType(typeof(WorkoutDto), 201)]
    [ProducesResponseType(typeof(WorkoutDto), 200)]
    public async Task<IActionResult> Create(SaveWorkoutRequest request, CancellationToken ct)
    {
        var result = await workouts.CreateAsync(request, ct);
        return result.Created ? CreatedAtAction(nameof(Get), new { id = result.Workout.Id }, result.Workout) : Ok(result.Workout);
    }

    [HttpGet("{id:guid}")]
    public Task<WorkoutDto> Get(Guid id, CancellationToken ct) => workouts.GetAsync(id, ct);

    [HttpPut("{id:guid}")]
    public Task<WorkoutDto> Update(Guid id, SaveWorkoutRequest request, CancellationToken ct) => workouts.UpdateAsync(id, request, ct);

    /// <summary>Soft delete (M6). Restore with POST /restore within the undo window.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await workouts.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/restore")]
    public Task<WorkoutDto> Restore(Guid id, CancellationToken ct) => workouts.RestoreAsync(id, ct);

    /// <summary>I2 — the last workout of a sport, to repeat it. 204 when there is none.</summary>
    [HttpGet("last")]
    [ProducesResponseType(typeof(WorkoutDto), 200)]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Last([FromQuery] Guid sportId, CancellationToken ct) =>
        await workouts.GetLastAsync(sportId, ct) is { } w ? Ok(w) : NoContent();

    /// <summary>M5 — recent sports and last workout for quick add.</summary>
    [HttpGet("quick-start")]
    public Task<QuickStartDto> QuickStart(CancellationToken ct) => workouts.GetQuickStartAsync(ct);
}

/// <summary>B4 — templates and built-in programs.</summary>
[Route("api/templates")]
public sealed class TemplatesController(ITemplateService templates) : UserControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<TemplateDto>> List(CancellationToken ct) => templates.ListForUserAsync(ct);

    [HttpGet("{id:guid}")]
    public Task<TemplateDto> Get(Guid id, CancellationToken ct) => templates.GetAsync(id, ct);

    /// <summary>Save one of my own templates (e.g. from a finished workout).</summary>
    [HttpPost]
    public Task<TemplateDto> Create(UpsertTemplateRequest request, CancellationToken ct) => templates.CreateMineAsync(request, ct);

    [HttpPut("{id:guid}")]
    public Task<TemplateDto> Update(Guid id, UpsertTemplateRequest request, CancellationToken ct) => templates.UpdateMineAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await templates.DeleteMineAsync(id, ct);
        return NoContent();
    }
}

/// <summary>Personal settings: units (I10), plates (I3), rest timer (I1).</summary>
[Route("api/me/settings")]
public sealed class UserSettingsController(IUserSettingsService settings, ISystemSettingsService system) : UserControllerBase
{
    [HttpGet]
    public Task<UserSettingsDto> Get(CancellationToken ct) => settings.GetAsync(ct);

    [HttpPut]
    public Task<UserSettingsDto> Update(UserSettingsDto request, CancellationToken ct) => settings.UpdateAsync(request, ct);

    /// <summary>Current logging limits, so the client validates with the same numbers as the server.</summary>
    [HttpGet("/api/workout-rules")]
    public Task<Domain.Workouts.WorkoutRules> Rules(CancellationToken ct) => system.GetWorkoutRulesAsync(ct);
}

/// <summary>Proof photos. Upload returns an id to put on the workout; files are only served to the owner and staff.</summary>
[Route("api/photos")]
public sealed class PhotosController(IPhotoService photos) : UserControllerBase
{
    /// <summary>multipart/form-data with a single <c>file</c> field (JPEG/PNG/WebP).</summary>
    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.Uploads)]
    [RequestSizeLimit(52_428_800)]
    [Consumes("multipart/form-data")]
    public async Task<PhotoDto> Upload(IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return await photos.UploadAsync(stream, file.Length, ct);
    }

    [HttpGet("{id:guid}")]
    [Produces("image/jpeg")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var stream = await photos.OpenAsync(id, ct);
        Response.Headers.CacheControl = "private, max-age=86400";
        return File(stream, "image/jpeg");
    }
}
