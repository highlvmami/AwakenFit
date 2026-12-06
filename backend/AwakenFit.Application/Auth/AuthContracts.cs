namespace AwakenFit.Application.Auth;

public sealed record RegisterRequest(string Email, string UserName, string Password, bool AcceptPrivacy, string? Language, string? InviteCode = null);

public sealed record LoginRequest(string Login, string Password);

/// <summary>Google sign-in (G7). The client obtains an ID token from Google and the API verifies it.</summary>
public sealed record GoogleLoginRequest(string IdToken);

/// <summary>Device information sent by the client so the sessions screen (O2) can label it.</summary>
public sealed record ClientInfo(string? UserAgent, string? DeviceName, string? Platform, string? ApproximateLocation);

public sealed record UserDto(Guid Id, string UserName, string Email, IReadOnlyList<string> Roles,
    bool EmailConfirmed, bool MustChangePassword, string PreferredLanguage, DateTimeOffset CreatedAt);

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
