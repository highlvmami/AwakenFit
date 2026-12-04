using AwakenFit.Application.Auth;
using Google.Apis.Auth;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AwakenFit.Infrastructure.Auth;

/// <summary>
/// G7 — verifies Google ID tokens (signature, issuer, audience, expiry) using Google.Apis.Auth.
/// Dependency reason: implementing Google's JWKS rotation by hand is error-prone; this is Google's official library.
/// </summary>
public sealed class GoogleTokenValidator(IOptions<GoogleAuthOptions> options, ILogger<GoogleTokenValidator> logger) : IGoogleTokenValidator
{
    private readonly GoogleAuthOptions _options = options.Value;

    public bool IsConfigured => _options.ClientIds.Any(id => !string.IsNullOrWhiteSpace(id));

    public async Task<GoogleIdentity?> ValidateAsync(string idToken, CancellationToken ct = default)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(idToken)) return null;
        try
        {
            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken,
                new GoogleJsonWebSignature.ValidationSettings { Audience = _options.ClientIds });
            return new GoogleIdentity(payload.Subject, payload.Email, payload.EmailVerified, payload.Name);
        }
        catch (InvalidJwtException ex)
        {
            logger.LogWarning("Google token rejected: {Reason}", ex.Message);
            return null;
        }
    }
}

/// <summary>Stage 1 has no mail infrastructure (spec §2). Swap this for an SMTP/API sender later.</summary>
public sealed class NoOpEmailSender(ILogger<NoOpEmailSender> logger) : IEmailSender
{
    public bool IsEnabled => false;

    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        logger.LogInformation("E-mail sending is disabled; skipped message '{Subject}'", subject);
        return Task.CompletedTask;
    }
}
