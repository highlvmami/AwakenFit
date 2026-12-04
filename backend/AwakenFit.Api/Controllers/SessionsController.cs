using AwakenFit.Application.Common;
using AwakenFit.Application.Sessions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AwakenFit.Api.Controllers;

/// <summary>O2 — "Açık oturumlarım": list and sign out devices.</summary>
[ApiController]
[Route("api/sessions")]
[Authorize]
[Produces("application/json")]
public sealed class SessionsController(ISessionService sessions, ICurrentUser currentUser) : ControllerBase
{
    /// <summary>Active sessions of the signed-in user, most recent first. <c>isCurrent</c> marks this device.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<SessionDto>> List(CancellationToken ct) =>
        await sessions.ListActiveAsync(currentUser.UserId!.Value, currentUser.SessionId, ct);

    /// <summary>Sign out one device.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken ct)
    {
        await sessions.RevokeAsync(currentUser.UserId!.Value, id, ct);
        return NoContent();
    }

    /// <summary>Sign out all devices. With <c>includeCurrent=false</c> (default) this device stays signed in.</summary>
    [HttpDelete]
    public async Task<object> RevokeAll([FromQuery] bool includeCurrent = false, CancellationToken ct = default)
    {
        var count = await sessions.RevokeAllAsync(currentUser.UserId!.Value, includeCurrent ? null : currentUser.SessionId, ct);
        return new { revoked = count };
    }
}
