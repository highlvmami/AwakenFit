using System.Text.RegularExpressions;
using AwakenFit.Application.Auth;
using AwakenFit.Application.Common;
using AwakenFit.Application.FeatureFlags;
using AwakenFit.Application.Sessions;
using AwakenFit.Domain.FeatureFlags;
using AwakenFit.Domain.Sessions;
using AwakenFit.Domain.Users;
using AwakenFit.Infrastructure.Identity;
using AwakenFit.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AwakenFit.Infrastructure.Auth;

public sealed partial class AuthService(
    UserManager<ApplicationUser> users,
    AppDbContext db,
    TokenService tokens,
    IGoogleTokenValidator google,
    IFeatureFlagService features,
    ISessionService sessions,
    IClock clock,
    AwakenFit.Application.Social.IProfanityService profanity,
    ILogger<AuthService> logger) : IAuthService
{
    [GeneratedRegex("^[A-Za-z0-9_.]{3,20}$")]
    private static partial Regex UserNameRegex();

    public async Task<AuthResult> RegisterAsync(RegisterRequest request, ClientInfo client, CancellationToken ct = default)
    {
        if (!await features.IsEnabledAsync(FeatureKeys.Registration, FeatureContext.Anonymous, ct))
            throw new FeatureDisabledException(FeatureKeys.Registration);
        if (!request.AcceptPrivacy)
            throw new ValidationAppException("PRIVACY_NOT_ACCEPTED", "The privacy notice must be accepted");

        var email = (request.Email ?? string.Empty).Trim();
        var userName = (request.UserName ?? string.Empty).Trim();
        if (!UserNameRegex().IsMatch(userName))
            throw new ValidationAppException("INVALID_USERNAME", "Username must be 3-20 characters: letters, digits, '_' or '.'");
        // O7 — offensive user names are refused outright.
        if ((await profanity.GetAsync(ct)).IsOffensiveName(userName))
            throw new ValidationAppException("USERNAME_OFFENSIVE", "This username is not allowed");
        // L7 — an invite code is optional, but a wrong one is reported so the user can fix it.
        Guid? inviter = null;
        if (!string.IsNullOrWhiteSpace(request.InviteCode))
        {
            var code = AwakenFit.Domain.Social.InviteCodes.Normalize(request.InviteCode)
                ?? throw new ValidationAppException("INVITE_INVALID", "This invite code does not exist");
            inviter = await db.UserProfiles.AsNoTracking().Where(p => p.InviteCode == code).Select(p => (Guid?)p.UserId).FirstOrDefaultAsync(ct)
                ?? throw new ValidationAppException("INVITE_INVALID", "This invite code does not exist");
        }
        if (await users.FindByEmailAsync(email) is not null)
            throw new ConflictException("EMAIL_TAKEN", "This e-mail is already registered");
        if (await users.FindByNameAsync(userName) is not null)
            throw new ConflictException("USERNAME_TAKEN", "This username is taken");

        var user = new ApplicationUser
        {
            Email = email,
            UserName = userName,
            CreatedAt = clock.UtcNow,
            PrivacyAcceptedAt = clock.UtcNow,
            PreferredLanguage = request.Language is "en" ? "en" : "tr",
            // E-mail confirmation is not enforced yet (spec §2); the flag stays false until a confirm flow exists.
            EmailConfirmed = false,
        };

        var created = await users.CreateAsync(user, request.Password ?? string.Empty);
        if (!created.Succeeded) throw ToValidation(created);
        await users.AddToRoleAsync(user, Roles.User);
        if (inviter is { } by)
        {
            var profile = AwakenFit.Domain.Profiles.UserProfile.Create(user.Id, clock.UtcNow);
            profile.SetInvitedBy(by);
            db.UserProfiles.Add(profile);
            await db.SaveChangesAsync(ct);
        }

        logger.LogInformation("User registered {UserId}", user.Id);
        return await StartSessionAsync(user, client, ct);
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request, ClientInfo client, CancellationToken ct = default)
    {
        var login = (request.Login ?? string.Empty).Trim();
        var user = login.Contains('@') ? await users.FindByEmailAsync(login) : await users.FindByNameAsync(login);
        if (user is null)
            throw new UnauthorizedAppException("INVALID_CREDENTIALS", "Invalid username/e-mail or password");

        if (await users.IsLockedOutAsync(user))
            throw await LockedAsync(user, "Too many failed attempts. Try again later.", ct);

        if (!await users.CheckPasswordAsync(user, request.Password ?? string.Empty))
        {
            await users.AccessFailedAsync(user);
            logger.LogWarning("Failed login for {UserId}", user.Id);
            if (await users.IsLockedOutAsync(user))
                throw new UnauthorizedAppException("ACCOUNT_LOCKED", "Too many failed attempts. Try again later.");
            throw new UnauthorizedAppException("INVALID_CREDENTIALS", "Invalid username/e-mail or password");
        }

        await users.ResetAccessFailedCountAsync(user);
        return await StartSessionAsync(user, client, ct);
    }

    public async Task<AuthResult> LoginWithGoogleAsync(GoogleLoginRequest request, ClientInfo client, CancellationToken ct = default)
    {
        // G7 — existing Google link → sign in; verified e-mail of an existing account → link and sign in; otherwise a new account
        // (privacy notice required) with a generated username the app asks to replace once.
        if (!await features.IsEnabledAsync(FeatureKeys.GoogleLogin, FeatureContext.Anonymous, ct) || !google.IsConfigured)
            throw new FeatureDisabledException(FeatureKeys.GoogleLogin);

        var identity = await google.ValidateAsync(request.IdToken, ct)
                       ?? throw new UnauthorizedAppException("INVALID_GOOGLE_TOKEN", "Google token could not be verified");

        var user = await db.Users.FirstOrDefaultAsync(u => u.GoogleSubject == identity.Subject, ct);
        if (user is null && identity.EmailVerified)
        {
            user = await users.FindByEmailAsync(identity.Email);
            if (user is { IsDemo: true }) throw new ForbiddenAppException("DEMO_LOCKED", "The demo account cannot be linked");
            if (user is not null)
            {
                user.GoogleSubject = identity.Subject;
                await users.UpdateAsync(user);
            }
        }

        if (user is null)
        {
            if (!await features.IsEnabledAsync(FeatureKeys.Registration, FeatureContext.Anonymous, ct))
                throw new FeatureDisabledException(FeatureKeys.Registration);
            if (!request.AcceptPrivacy)
                throw new ValidationAppException("PRIVACY_NOT_ACCEPTED", "The privacy notice must be accepted")
                {
                    Details = new { email = identity.Email, name = identity.Name, newAccount = true },
                };
            if (await users.FindByEmailAsync(identity.Email) is not null)
                // Same e-mail, but Google has not verified it: never merge silently. The owner signs in and links Google.
                throw new ConflictException("EMAIL_TAKEN_LINK_GOOGLE", "Sign in with your password, then link Google in settings");
            Guid? inviter = null;
            if (!string.IsNullOrWhiteSpace(request.InviteCode))
            {
                var code = AwakenFit.Domain.Social.InviteCodes.Normalize(request.InviteCode)
                    ?? throw new ValidationAppException("INVITE_INVALID", "This invite code does not exist");
                inviter = await db.UserProfiles.AsNoTracking().Where(p => p.InviteCode == code).Select(p => (Guid?)p.UserId).FirstOrDefaultAsync(ct)
                    ?? throw new ValidationAppException("INVITE_INVALID", "This invite code does not exist");
            }
            user = new ApplicationUser
            {
                Email = identity.Email,
                UserName = await GenerateUniqueUserNameAsync(identity.Email),
                EmailConfirmed = identity.EmailVerified,
                GoogleSubject = identity.Subject,
                CreatedAt = clock.UtcNow,
                PrivacyAcceptedAt = clock.UtcNow,
                PreferredLanguage = request.Language is "en" ? "en" : "tr",
                NeedsUserName = true,
            };
            var created = await users.CreateAsync(user);
            if (!created.Succeeded) throw ToValidation(created);
            await users.AddToRoleAsync(user, Roles.User);
            if (inviter is { } by)
            {
                var profile = AwakenFit.Domain.Profiles.UserProfile.Create(user.Id, clock.UtcNow);
                profile.SetInvitedBy(by);
                db.UserProfiles.Add(profile);
                await db.SaveChangesAsync(ct);
            }
            logger.LogInformation("User registered with Google {UserId}", user.Id);
        }

        if (await users.IsLockedOutAsync(user))
            throw await LockedAsync(user, "Account is locked", ct);

        return await StartSessionAsync(user, client, ct);
    }

    public async Task<AuthResult> LoginDemoAsync(Guid demoUserId, ClientInfo client, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(demoUserId.ToString());
        if (user is not { IsDemo: true }) throw new UnauthorizedAppException("DEMO_UNAVAILABLE", "The demo account is not ready");
        return await StartSessionAsync(user, client, ct);
    }

    public async Task<AuthResult> RefreshAsync(string refreshToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            throw new UnauthorizedAppException("INVALID_REFRESH_TOKEN", "Missing refresh token");

        var hash = TokenService.Hash(refreshToken);
        var now = clock.UtcNow;
        var session = await db.UserSessions.FirstOrDefaultAsync(s => s.RefreshTokenHash == hash, ct);

        if (session is null)
        {
            // A rotated-out token was presented again: assume it was stolen and kill the session.
            var reused = await db.UserSessions.FirstOrDefaultAsync(s => s.PreviousRefreshTokenHash == hash, ct);
            if (reused is not null)
            {
                reused.Revoke(now, "refresh-token-reuse");
                await db.SaveChangesAsync(ct);
                sessions.Forget(reused.Id);
                logger.LogWarning("Refresh token reuse detected for session {SessionId}", reused.Id);
            }
            throw new UnauthorizedAppException("INVALID_REFRESH_TOKEN", "Refresh token is invalid");
        }

        if (!session.IsActive(now))
            throw new UnauthorizedAppException("INVALID_REFRESH_TOKEN", "Session has ended");

        var user = await users.FindByIdAsync(session.UserId.ToString())
                   ?? throw new UnauthorizedAppException("INVALID_REFRESH_TOKEN", "User no longer exists");
        if (await users.IsLockedOutAsync(user))
        {
            session.Revoke(now, "locked");
            await db.SaveChangesAsync(ct);
            sessions.Forget(session.Id);
            throw await LockedAsync(user, "Account is locked", ct);
        }

        var newRefresh = TokenService.GenerateRefreshToken();
        session.Rotate(TokenService.Hash(newRefresh), now, tokens.RefreshLifetime);
        await db.SaveChangesAsync(ct);

        return await BuildResultAsync(user, session, newRefresh, now);
    }

    public async Task LogoutAsync(string? refreshToken, Guid? sessionId, CancellationToken ct = default)
    {
        UserSession? session = null;
        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            var hash = TokenService.Hash(refreshToken);
            session = await db.UserSessions.FirstOrDefaultAsync(s => s.RefreshTokenHash == hash, ct);
        }
        if (session is null && sessionId is { } sid)
            session = await db.UserSessions.FirstOrDefaultAsync(s => s.Id == sid, ct);

        if (session is null) return;
        session.Revoke(clock.UtcNow, "logout");
        await db.SaveChangesAsync(ct);
        sessions.Forget(session.Id);
    }

    public async Task<UserDto> GetCurrentUserAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException("User not found");
        return await ToDtoAsync(user, await users.GetRolesAsync(user), ct);
    }

    private async Task<AuthResult> StartSessionAsync(ApplicationUser user, ClientInfo client, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var refresh = TokenService.GenerateRefreshToken();
        var session = UserSession.Start(user.Id, TokenService.Hash(refresh), now, tokens.RefreshLifetime,
            DeviceDescriber.Describe(client.UserAgent, client.DeviceName),
            DeviceDescriber.NormalizePlatform(client.Platform),
            client.ApproximateLocation);
        db.UserSessions.Add(session);
        await db.SaveChangesAsync(ct);
        return await BuildResultAsync(user, session, refresh, now);
    }

    private async Task<AuthResult> BuildResultAsync(ApplicationUser user, UserSession session, string refresh, DateTimeOffset now)
    {
        var roles = await users.GetRolesAsync(user);
        var (access, accessExpires) = tokens.CreateAccessToken(user, roles, session.Id, now);
        return new AuthResult(access, accessExpires, refresh, session.ExpiresAt, session.Id, await ToDtoAsync(user, roles, default));
    }

    private async Task<string> GenerateUniqueUserNameAsync(string email)
    {
        var baseName = new string(email.Split('@')[0].Where(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '.').ToArray());
        if (baseName.Length < 3) baseName = "hunter";
        if (baseName.Length > 14) baseName = baseName[..14];
        var candidate = baseName;
        for (var i = 0; await users.FindByNameAsync(candidate) is not null; i++)
            candidate = $"{baseName}{Random.Shared.Next(1000, 99999)}";
        return candidate;
    }

    private async Task<UserDto> ToDtoAsync(ApplicationUser u, IEnumerable<string> roles, CancellationToken ct)
    {
        // G8 — a pending deletion is shown on every screen so the user can still take it back.
        var deletion = await db.AccountDeletions.AsNoTracking()
            .Where(d => d.UserId == u.Id && d.CancelledAt == null && d.CompletedAt == null)
            .Select(d => (DateTimeOffset?)d.ScheduledFor).FirstOrDefaultAsync(ct);
        return new UserDto(u.Id, u.UserName ?? string.Empty, u.Email ?? string.Empty, roles.OrderBy(r => r).ToList(),
            u.EmailConfirmed, u.MustChangePassword, u.PreferredLanguage, u.CreatedAt, u.PasswordHash is not null, u.GoogleSubject is not null,
            u.NeedsUserName, deletion, u.IsDemo);
    }

    private static ValidationAppException ToValidation(IdentityResult result)
    {
        var first = result.Errors.FirstOrDefault();
        return new ValidationAppException(first?.Code ?? "INVALID", string.Join(" ", result.Errors.Select(e => e.Description)));
    }

    /// <summary>Stage 13 — a suspended or banned account says so (with the reason and end) instead of the generic lockout.</summary>
    private async Task<UnauthorizedAppException> LockedAsync(ApplicationUser user, string fallback, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var s = await db.UserSanctions.AsNoTracking()
            .Where(x => x.UserId == user.Id && x.LiftedAt == null && (x.Until == null || x.Until > now))
            .OrderByDescending(x => x.CreatedAt).FirstOrDefaultAsync(ct);
        if (s is null) return new UnauthorizedAppException("ACCOUNT_LOCKED", fallback);
        var details = new { kind = s.Kind.ToString(), reason = s.Reason, until = s.Until };
        return s.Kind == AwakenFit.Domain.Operations.SanctionKind.Ban
            ? new UnauthorizedAppException("ACCOUNT_BANNED", "This account is banned") { Details = details }
            : new UnauthorizedAppException("ACCOUNT_SUSPENDED", "This account is suspended") { Details = details };
    }
}
