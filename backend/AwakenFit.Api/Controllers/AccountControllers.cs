using AwakenFit.Api.Controllers.Admin;
using AwakenFit.Api.Demo;
using AwakenFit.Application.Auth;
using AwakenFit.Application.Common;
using AwakenFit.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using AwakenFit.Api.Infrastructure;

namespace AwakenFit.Api.Controllers;

/// <summary>Stage 14 — G7 account linking and G8 data export / account deletion.</summary>
[Route("api/me")]
public sealed class AccountController(IAccountLinkService links, IPrivacyService privacy) : UserControllerBase
{
    /// <summary>G7 — link a Google account (body: the Google ID token).</summary>
    [HttpPost("google")]
    public Task<UserDto> LinkGoogle(LinkGoogleRequest request, CancellationToken ct) => links.LinkGoogleAsync(request, ct);

    /// <summary>G7 — unlink Google (needs a password so the account can still sign in).</summary>
    [HttpDelete("google")]
    public Task<UserDto> UnlinkGoogle(CancellationToken ct) => links.UnlinkGoogleAsync(ct);

    /// <summary>G7 — first password for an account created with Google.</summary>
    [HttpPost("password/set")]
    public Task<UserDto> SetPassword(SetPasswordRequest request, CancellationToken ct) => links.SetPasswordAsync(request, ct);

    /// <summary>G7 — pick the real username once (accounts created with Google get a generated one).</summary>
    [HttpPut("username")]
    public Task<UserDto> ChooseUserName(ChooseUserNameRequest request, CancellationToken ct) => links.ChooseUserNameAsync(request, ct);

    /// <summary>G8 — everything stored about the user as one JSON file (photos are listed, not embedded).</summary>
    [HttpGet("export")]
    [EnableRateLimiting(RateLimitPolicies.Uploads)]
    [Produces("application/json")]
    public async Task<IActionResult> Export(CancellationToken ct)
    {
        var file = await privacy.ExportAsync(ct);
        Response.Headers.CacheControl = "private, no-store";
        return File(file.Content, "application/json", file.FileName);
    }

    /// <summary>G8 — is a deletion pending, and when does it run?</summary>
    [HttpGet("deletion")]
    public Task<DeletionStatusDto> DeletionStatus(CancellationToken ct) => privacy.DeletionStatusAsync(ct);

    /// <summary>
    /// G8 — delete the account after the grace period (7 days by default). Body: <c>{ "password": "…" }</c>, or
    /// <c>{ "confirmUserName": "…" }</c> for Google-only accounts. Other devices are signed out.
    /// </summary>
    [HttpPost("deletion")]
    public Task<DeletionStatusDto> RequestDeletion(DeletionRequest request, CancellationToken ct) => privacy.RequestDeletionAsync(request, ct);

    /// <summary>G8 — take the deletion back.</summary>
    [HttpDelete("deletion")]
    public Task<DeletionStatusDto> CancelDeletion(CancellationToken ct) => privacy.CancelDeletionAsync(ct);
}

/// <summary>G8 — deletion requests (pending and done) for the admin panel.</summary>
[Route("api/admin/deletions")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminDeletionsController(IAccountDeletionJobs deletions) : AdminControllerBase
{
    [HttpGet]
    public Task<PagedResult<AdminDeletionDto>> List([FromQuery] bool pendingOnly = true, [FromQuery] int page = 1, [FromQuery] int pageSize = 25,
        CancellationToken ct = default) => deletions.ListAsync(pendingOnly, page, pageSize, ct);
}

/// <summary>R1 — demo account status and one-click reset.</summary>
[Route("api/admin/demo")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminDemoController(DemoService demo) : AdminControllerBase
{
    [HttpGet]
    public Task<DemoStatusDto> Status(CancellationToken ct) => demo.StatusAsync(ct);

    /// <summary>Deletes the demo account and its friends and builds them again (takes a few seconds). Enable the button with the "auth.demo" flag.</summary>
    [HttpPost("reset")]
    public async Task<DemoStatusDto> Reset(CancellationToken ct)
    {
        await demo.ResetAsync(ct);
        return await demo.StatusAsync(ct);
    }
}
