using AwakenFit.Api.Controllers.Admin;
using AwakenFit.Api.Infrastructure;
using AwakenFit.Application.Body;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Workouts;
using AwakenFit.Domain.Body;
using AwakenFit.Domain.Users;
using AwakenFit.Domain.Workouts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AwakenFit.Api.Controllers;

/// <summary>What the app needs to know for Stage 11 screens (camera exercises, weather bonuses, GPS thresholds).</summary>
public sealed record AdvancedTrainingInfoDto(IReadOnlyList<string> CameraExercises, double CameraVerifiedBonus, IReadOnlyList<WeatherBonusSpec> WeatherBonuses,
    bool WeatherEnabled, double MovingSpeedKmh, int MaxRoutePoints, int MaxProgressPhotosPerDay);

[Route("api/training")]
public sealed class AdvancedTrainingController(ISystemSettingsService settings, IWorkoutService workouts, IVoiceService voice) : UserControllerBase
{
    [HttpGet("advanced")]
    public async Task<AdvancedTrainingInfoDto> Info(CancellationToken ct)
    {
        var s = await settings.GetAdvancedTrainingAsync(ct);
        return new AdvancedTrainingInfoDto(s.Camera.Exercises, s.Camera.VerifiedBonus, s.Weather.Bonuses, s.Weather.Enabled, s.Gps.MovingSpeedKmh,
            s.Gps.MaxPoints, s.Body.MaxPhotosPerDay);
    }

    /// <summary>B1 — the recorded route of your workout (points, distance, moving time, pace, climb).</summary>
    [HttpGet("~/api/workouts/{id:guid}/route")]
    public Task<RouteDto> Route(Guid id, CancellationToken ct) => workouts.GetRouteAsync(id, ct);

    /// <summary>M8 — understands a spoken command ("Sistem, şınav kaydet, 20 tekrar"). Nothing is saved.</summary>
    [HttpPost("voice")]
    public Task<VoiceDraft> Voice(VoiceParseRequest request, CancellationToken ct) => voice.ParseAsync(request, ct);
}

/// <summary>F2 — body measurements and progress photos. Private to the user; there is no admin view.</summary>
[Route("api/body")]
public sealed class BodyController(IBodyService body) : UserControllerBase
{
    [HttpGet("measurements")]
    public Task<MeasurementsDto> Measurements([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) => body.MeasurementsAsync(from, to, ct);

    /// <summary>Saves the measurements of a day (yyyy-MM-dd); saving the same day again replaces them. Metric units.</summary>
    [HttpPut("measurements/{day}")]
    public Task<MeasurementDto> Save(DateOnly day, SaveMeasurementRequest request, CancellationToken ct) => body.SaveMeasurementAsync(day, request, ct);

    [HttpDelete("measurements/{day}")]
    public Task Delete(DateOnly day, CancellationToken ct) => body.DeleteMeasurementAsync(day, ct);

    [HttpGet("photos")]
    public Task<IReadOnlyList<ProgressPhotoDto>> Photos(CancellationToken ct) => body.PhotosAsync(ct);

    /// <summary>multipart/form-data: <c>file</c>, optional <c>takenOn</c> (yyyy-MM-dd), <c>pose</c> (Front/Side/Back/Other), <c>note</c>.</summary>
    [HttpPost("photos")]
    [EnableRateLimiting(RateLimitPolicies.Uploads)]
    [RequestSizeLimit(52_428_800)]
    [Consumes("multipart/form-data")]
    public async Task<ProgressPhotoDto> Upload(IFormFile file, [FromForm] DateOnly? takenOn, [FromForm] PhotoPose pose, [FromForm] string? note,
        CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return await body.UploadPhotoAsync(stream, file.Length, new UploadProgressPhoto(takenOn, pose, note), ct);
    }

    [HttpGet("photos/{id:guid}")]
    [Produces("image/jpeg")]
    public async Task<IActionResult> Photo(Guid id, CancellationToken ct)
    {
        var bytes = await body.OpenPhotoAsync(id, ct);
        // Never cached by shared caches; the browser may keep it briefly.
        Response.Headers.CacheControl = "private, no-store";
        return File(bytes, "image/jpeg");
    }

    [HttpDelete("photos/{id:guid}")]
    public Task DeletePhoto(Guid id, CancellationToken ct) => body.DeletePhotoAsync(id, ct);
}

/// <summary>Stage 11 numbers: GPS anti-cheat, weather bonuses, camera bonus, progress photo limits.</summary>
[Route("api/admin/settings/advanced-training")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminAdvancedTrainingController(ISystemSettingsService settings) : AdminControllerBase
{
    [HttpGet]
    public Task<AdvancedTrainingSettings> Get(CancellationToken ct) => settings.GetAdvancedTrainingAsync(ct);

    [HttpGet("defaults")]
    public AdvancedTrainingSettings Defaults() => new();

    /// <summary>Replace all values (validated). Audited with before/after.</summary>
    [HttpPut]
    public Task<AdvancedTrainingSettings> Update(AdvancedTrainingSettings value, CancellationToken ct) => settings.UpdateAdvancedTrainingAsync(value, ct);
}

/// <summary>B1/B7 — the route of a workout in the review queue (moderators too). Audited.</summary>
[Route("api/admin/reviews")]
public sealed class AdminReviewRoutesController(IReviewService reviews) : AdminControllerBase
{
    [HttpGet("{workoutId:guid}/route")]
    public Task<RouteDto> Route(Guid workoutId, CancellationToken ct) => reviews.RouteAsync(workoutId, ct);
}
