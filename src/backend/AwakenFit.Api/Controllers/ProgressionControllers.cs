using AwakenFit.Api.Infrastructure;
using AwakenFit.Application.Auth;
using AwakenFit.Application.Common;
using AwakenFit.Application.Profiles;
using AwakenFit.Application.Progression;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AwakenFit.Api.Controllers;

/// <summary>Level, XP, stats and derived values (spec §4).</summary>
[Route("api/me/progress")]
public sealed class ProgressController(IProgressionService progression, IAccountService accounts, ICurrentUser user) : UserControllerBase
{
    /// <summary>Level, XP bar, the nine stats by source, free points and derived values with breakdown.</summary>
    [HttpGet]
    public Task<ProgressDto> Get(CancellationToken ct) => progression.GetMineAsync(ct);

    /// <summary>Spend free stat points, e.g. <c>{ "points": { "STR": 3, "AGI": 2 } }</c>.</summary>
    [HttpPost("allocate")]
    public Task<ProgressDto> Allocate(AllocateRequest request, CancellationToken ct) => progression.AllocateAsync(request, ct);

    /// <summary>H3 — the client showed the level-up cinematic up to this level.</summary>
    [HttpPost("acknowledge-level")]
    public Task<ProgressDto> Acknowledge(AcknowledgeLevelRequest request, CancellationToken ct) => progression.AcknowledgeLevelAsync(request.Level, ct);

    /// <summary>§4.5 "İncele": sources, next-point cost, effect per point, top exercises and history of one stat.</summary>
    [HttpGet("stats/{stat}")]
    public Task<StatDetailDto> Stat(string stat, CancellationToken ct) => progression.GetStatDetailAsync(stat, ct);

    /// <summary>B5 — personal records per exercise and sport.</summary>
    [HttpGet("/api/me/records")]
    public Task<IReadOnlyList<PersonalRecordDto>> Records(CancellationToken ct) => progression.GetRecordsAsync(ct);

    /// <summary>B6 / I8 — fatigue now and this week's load per muscle group.</summary>
    [HttpGet("/api/me/body")]
    public Task<BodyStatusDto> Body(CancellationToken ct) => progression.GetBodyAsync(ct);

    /// <summary>Reset game progress ("GameOnly") or also delete workout history ("Everything"). Type your user name to confirm.</summary>
    [HttpPost("reset")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Reset(ResetProgressRequest request, CancellationToken ct)
    {
        var uid = user.RequireUserId();
        if (!await accounts.VerifyUserNameAsync(uid, request.ConfirmUserName, ct))
            throw new ValidationAppException("RESET_CONFIRM_MISMATCH", "Type your user name to confirm");
        await progression.ResetAsync(uid, request.Mode, byAdmin: false, ct);
        return NoContent();
    }
}

/// <summary>Profile tab (spec §9).</summary>
[Route("api/me/profile")]
public sealed class ProfileController(IProfileService profiles) : UserControllerBase
{
    [HttpGet]
    public Task<ProfileDto> Get(CancellationToken ct) => profiles.GetMineAsync(ct);

    /// <summary>Bio (max 200), up to 5 favorite sports, visibility.</summary>
    [HttpPut]
    public Task<ProfileDto> Update(UpdateProfileRequest request, CancellationToken ct) => profiles.UpdateAsync(request, ct);

    /// <summary>multipart/form-data with a <c>file</c> field. Re-encoded to 256 px JPEG without metadata.</summary>
    [HttpPost("avatar")]
    [EnableRateLimiting(RateLimitPolicies.Uploads)]
    [RequestSizeLimit(10_485_760)]
    [Consumes("multipart/form-data")]
    public async Task<ProfileDto> Avatar(IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return await profiles.SetAvatarAsync(stream, file.Length, ct);
    }

    [HttpDelete("avatar")]
    public Task<ProfileDto> RemoveAvatar(CancellationToken ct) => profiles.RemoveAvatarAsync(ct);

    /// <summary>A user's avatar (signed-in users only).</summary>
    [HttpGet("/api/users/{userId:guid}/avatar")]
    [Produces("image/jpeg")]
    public async Task<IActionResult> GetAvatar(Guid userId, CancellationToken ct)
    {
        var file = await profiles.OpenAvatarAsync(userId, ct);
        if (file is null) return NotFound();
        Response.Headers.CacheControl = "private, max-age=300";
        return File(file.Content, file.ContentType);
    }
}

/// <summary>Account security.</summary>
[Route("api/me/password")]
public sealed class PasswordController(IAccountService accounts) : UserControllerBase
{
    /// <summary>Change the password with the current one. Other sessions are signed out.</summary>
    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Change(ChangePasswordRequest request, CancellationToken ct)
    {
        await accounts.ChangePasswordAsync(request, ct);
        return NoContent();
    }
}
