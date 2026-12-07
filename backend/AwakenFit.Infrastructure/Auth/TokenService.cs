using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using AwakenFit.Infrastructure.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace AwakenFit.Infrastructure.Auth;

public static class AwakenClaims
{
    public const string SessionId = "sid";
    public const string MustChangePassword = "mcp";
    /// <summary>P2 — set on read-only "view as user" tokens: the id and name of the staff member looking.</summary>
    public const string ViewAs = "vas";
    public const string ViewAsName = "vasn";
}

public sealed class TokenService(IOptions<JwtOptions> options)
{
    private readonly JwtOptions _options = options.Value;

    public (string Token, DateTimeOffset ExpiresAt) CreateAccessToken(ApplicationUser user, IEnumerable<string> roles,
        Guid sessionId, DateTimeOffset now)
    {
        var expires = now.AddMinutes(_options.AccessTokenMinutes);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.UniqueName, user.UserName ?? string.Empty),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new(AwakenClaims.SessionId, sessionId.ToString()),
        };
        if (user.MustChangePassword) claims.Add(new Claim(AwakenClaims.MustChangePassword, "1"));
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SigningKey));
        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expires.UtcDateTime,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }

    /// <summary>
    /// P2 — a short read-only token that acts as <paramref name="user"/> with only the User role. It is tied to the staff member's own
    /// session, so signing them out ends it too. There is no refresh token.
    /// </summary>
    public (string Token, DateTimeOffset ExpiresAt) CreateViewAsToken(ApplicationUser user, Guid viewerId, string viewerName, Guid viewerSessionId,
        DateTimeOffset now, TimeSpan lifetime)
    {
        var expires = now.Add(lifetime);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.UniqueName, user.UserName ?? string.Empty),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new(AwakenClaims.SessionId, viewerSessionId.ToString()),
            new(AwakenClaims.ViewAs, viewerId.ToString()),
            new(AwakenClaims.ViewAsName, viewerName),
            new(ClaimTypes.Role, AwakenFit.Domain.Users.Roles.User),
        };
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SigningKey));
        var token = new JwtSecurityToken(_options.Issuer, _options.Audience, claims, now.UtcDateTime, expires.UtcDateTime,
            new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }

    /// <summary>256-bit random opaque token. Only its SHA-256 hash is stored.</summary>
    public static string GenerateRefreshToken() =>
        Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));

    public static string Hash(string refreshToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken))).ToLowerInvariant();

    public TimeSpan RefreshLifetime => TimeSpan.FromDays(_options.RefreshTokenDays);
}
