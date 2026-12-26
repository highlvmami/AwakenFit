namespace AwakenFit.Application.Auth;

public sealed record RegisterRequest(string Email, string UserName, string Password, bool AcceptPrivacy, string? Language, string? InviteCode = null);

public sealed record LoginRequest(string Login, string Password);

/// <summary>Google sign-in (G7). The client obtains an ID token from Google and the API verifies it.</summary>
/// <remarks>
/// A first sign-in creates an account, which needs <paramref name="AcceptPrivacy"/> (otherwise 400 PRIVACY_NOT_ACCEPTED with the
/// Google e-mail in <c>details</c>, so the app can show the notice and retry).
/// </remarks>
public sealed record GoogleLoginRequest(string IdToken, bool AcceptPrivacy = false, string? Language = null, string? InviteCode = null);

/// <summary>Device information sent by the client so the sessions screen (O2) can label it.</summary>
public sealed record ClientInfo(string? UserAgent, string? DeviceName, string? Platform, string? ApproximateLocation);

/// <param name="HasPassword">G7 — false for Google-only accounts (they can set one).</param>
/// <param name="GoogleLinked">G7 — a Google account is linked.</param>
/// <param name="NeedsUserName">G7 — created by Google with a generated name; the app asks for a real one once.</param>
/// <param name="DeletionScheduledFor">G8 — the account will be deleted at this time unless the user cancels.</param>
/// <param name="IsDemo">R1 — the shared demo account.</param>
public sealed record UserDto(Guid Id, string UserName, string Email, IReadOnlyList<string> Roles,
    bool EmailConfirmed, bool MustChangePassword, string PreferredLanguage, DateTimeOffset CreatedAt,
    bool HasPassword = true, bool GoogleLinked = false, bool NeedsUserName = false, DateTimeOffset? DeletionScheduledFor = null,
    bool IsDemo = false);

/// <summary>
/// Successful sign-in. <see cref="RefreshToken"/> is also set as an HttpOnly cookie by the API;
/// it is returned in the body only for non-browser clients (Swagger, tests).
/// </summary>
public sealed record AuthResult(string AccessToken, DateTimeOffset AccessTokenExpiresAt, string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt, Guid SessionId, UserDto User);

public interface IAuthService
{
    Task<AuthResult> RegisterAsync(RegisterRequest request, ClientInfo client, CancellationToken ct = default);
    Task<AuthResult> LoginAsync(LoginRequest request, ClientInfo client, CancellationToken ct = default);
    Task<AuthResult> LoginWithGoogleAsync(GoogleLoginRequest request, ClientInfo client, CancellationToken ct = default);
    Task<AuthResult> RefreshAsync(string refreshToken, CancellationToken ct = default);
    /// <summary>R1 — a session for the demo account (only accounts marked as demo).</summary>
    Task<AuthResult> LoginDemoAsync(Guid demoUserId, ClientInfo client, CancellationToken ct = default);
    Task LogoutAsync(string? refreshToken, Guid? sessionId, CancellationToken ct = default);
    Task<UserDto> GetCurrentUserAsync(Guid userId, CancellationToken ct = default);
}

/// <summary>Verifies a Google ID token. Returns null when invalid.</summary>
public interface IGoogleTokenValidator
{
    bool IsConfigured { get; }
    Task<GoogleIdentity?> ValidateAsync(string idToken, CancellationToken ct = default);
}

public sealed record GoogleIdentity(string Subject, string Email, bool EmailVerified, string? Name);

/// <summary>
/// E-mail sending abstraction. Stage 1 ships a no-op implementation because there is no mail
/// infrastructure yet; e-mail confirmation and e-mail based password reset plug in here later.
/// </summary>
public interface IEmailSender
{
    bool IsEnabled { get; }
    Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default);
}
