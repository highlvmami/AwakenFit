using AwakenFit.Api.Infrastructure;
using AwakenFit.Application.Auth;
using AwakenFit.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AwakenFit.Api.Controllers;

/// <summary>Registration, sign-in, token refresh and sign-out (spec §2).</summary>
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public sealed class AuthController(IAuthService auth, ICurrentUser currentUser, Demo.DemoService demo) : ControllerBase
{
    /// <summary>R1 — is the "Try the demo" button on?</summary>
    [HttpGet("demo")]
    [AllowAnonymous]
    public async Task<object> DemoAvailable(CancellationToken ct) => new { enabled = await demo.EnabledAsync(HttpContext.RequestServices, ct) };

    /// <summary>R1 — one tap into the shared demo account (built on first use, a few seconds). 404 FEATURE_DISABLED when off.</summary>
    [HttpPost("demo")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType<AuthResponse>(200)]
    [ProducesResponseType<ApiError>(404)]
    public async Task<ActionResult<AuthResponse>> Demo(CancellationToken ct)
    {
        if (!await demo.EnabledAsync(HttpContext.RequestServices, ct)) throw new FeatureDisabledException(AwakenFit.Domain.FeatureFlags.FeatureKeys.Demo);
        var id = await demo.EnsureAsync(ct);
        return Issue(await auth.LoginDemoAsync(id, ClientInfo(), ct));
    }

    /// <summary>Create an account (e-mail + username + password) and sign in.</summary>
    /// <remarks>
    /// Example body: <c>{ "email": "jinwoo@example.com", "userName": "jinwoo", "password": "Hunter123", "acceptPrivacy": true, "language": "tr" }</c>
    /// </remarks>
    /// <response code="200">Signed in. The refresh token is also set as an HttpOnly cookie.</response>
    /// <response code="409">EMAIL_TAKEN or USERNAME_TAKEN.</response>
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType<AuthResponse>(200)]
    [ProducesResponseType<ApiError>(400)]
    [ProducesResponseType<ApiError>(409)]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest request, CancellationToken ct)
        => Issue(await auth.RegisterAsync(request, ClientInfo(), ct));

    /// <summary>Sign in with username or e-mail. 5 failed attempts lock the account for 15 minutes.</summary>
    /// <remarks>Example body: <c>{ "login": "jinwoo", "password": "Hunter123" }</c></remarks>
    /// <response code="401">INVALID_CREDENTIALS or ACCOUNT_LOCKED.</response>
    /// <response code="429">Too many requests from this IP.</response>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType<AuthResponse>(200)]
    [ProducesResponseType<ApiError>(401)]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct)
        => Issue(await auth.LoginAsync(request, ClientInfo(), ct));

    /// <summary>G7 — sign in with a Google ID token. Returns 404 FEATURE_DISABLED until configured.</summary>
    [HttpPost("google")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType<AuthResponse>(200)]
    [ProducesResponseType<ApiError>(404)]
    public async Task<ActionResult<AuthResponse>> Google(GoogleLoginRequest request, CancellationToken ct)
        => Issue(await auth.LoginWithGoogleAsync(request, ClientInfo(), ct));

    /// <summary>Exchange the refresh token (cookie, or body for non-browser clients) for a new token pair. Rotates the refresh token.</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Refresh)]
    [ProducesResponseType<AuthResponse>(200)]
    [ProducesResponseType<ApiError>(401)]
    public async Task<ActionResult<AuthResponse>> Refresh([FromBody] RefreshRequest? request, CancellationToken ct)
    {
        var token = RefreshCookie.Read(Request) ?? request?.RefreshToken;
        try
        {
            return Issue(await auth.RefreshAsync(token ?? string.Empty, ct));
        }
        catch (UnauthorizedAppException)
        {
            RefreshCookie.Clear(Response, Request.IsHttps);
            throw;
        }
    }

    /// <summary>Sign out: revokes this device's refresh token and clears the cookie.</summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Logout([FromBody] RefreshRequest? request, CancellationToken ct)
    {
        await auth.LogoutAsync(RefreshCookie.Read(Request) ?? request?.RefreshToken, currentUser.SessionId, ct);
        RefreshCookie.Clear(Response, Request.IsHttps);
        return NoContent();
    }

    /// <summary>The signed-in user.</summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<UserDto>(200)]
    public async Task<ActionResult<UserDto>> Me(CancellationToken ct)
        => Ok(await auth.GetCurrentUserAsync(currentUser.UserId!.Value, ct));

    private ActionResult<AuthResponse> Issue(AuthResult result)
    {
        RefreshCookie.Set(Response, result.RefreshToken, result.RefreshTokenExpiresAt, Request.IsHttps);
        return Ok(new AuthResponse(result.AccessToken, result.AccessTokenExpiresAt, result.RefreshToken,
            result.RefreshTokenExpiresAt, result.SessionId, result.User));
    }

    private ClientInfo ClientInfo()
    {
        // City/country only (O2). Populated when a CDN/proxy in front adds these headers; never a precise location.
        var country = Request.Headers["CF-IPCountry"].FirstOrDefault();
        var city = Request.Headers["CF-IPCity"].FirstOrDefault();
        var location = string.Join(", ", new[] { city, country }.Where(s => !string.IsNullOrWhiteSpace(s)));
        return new ClientInfo(
            Request.Headers.UserAgent.ToString(),
            Request.Headers["X-Device-Name"].FirstOrDefault(),
            Request.Headers["X-Client-Platform"].FirstOrDefault(),
            string.IsNullOrEmpty(location) ? null : location);
    }
}

public sealed record RefreshRequest(string? RefreshToken);

/// <summary>Token pair returned on sign-in/refresh.</summary>
public sealed record AuthResponse(string AccessToken, DateTimeOffset AccessTokenExpiresAt, string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt, Guid SessionId, UserDto User);
