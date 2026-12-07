using System.Text.RegularExpressions;
using AwakenFit.Application.Auditing;
using AwakenFit.Application.Auth;
using AwakenFit.Application.Common;
using AwakenFit.Application.FeatureFlags;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.FeatureFlags;
using AwakenFit.Infrastructure.Identity;
using AwakenFit.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Infrastructure.Auth;

/// <summary>G7 — completing Google sign-in: link/unlink, first password for Google-only accounts, the one-time username choice.</summary>
public sealed partial class AccountLinkService(
    UserManager<ApplicationUser> users,
    AppDbContext db,
    IGoogleTokenValidator google,
    IFeatureFlagService features,
    AwakenFit.Application.Social.IProfanityService profanity,
    IAuthService auth,
    IAuditService audit,
    ICurrentUser currentUser) : IAccountLinkService
{
    [GeneratedRegex("^[A-Za-z0-9_.]{3,20}$")]
    private static partial Regex UserNameRegex();

    public async Task<UserDto> LinkGoogleAsync(LinkGoogleRequest request, CancellationToken ct = default)
    {
        var user = await MeAsync();
        if (!await features.IsEnabledAsync(FeatureKeys.GoogleLogin, FeatureContext.Anonymous, ct) || !google.IsConfigured)
            throw new FeatureDisabledException(FeatureKeys.GoogleLogin);
        var identity = await google.ValidateAsync(request.IdToken ?? "", ct)
                       ?? throw new UnauthorizedAppException("INVALID_GOOGLE_TOKEN", "Google token could not be verified");
        if (await db.Users.AnyAsync(u => u.GoogleSubject == identity.Subject && u.Id != user.Id, ct))
            throw new ConflictException("GOOGLE_ALREADY_LINKED", "This Google account is linked to another user");
        user.GoogleSubject = identity.Subject;
        audit.Record(AuditActions.GoogleLinked, "User", user.Id.ToString(), null, new { googleEmail = identity.Email });
        await users.UpdateAsync(user); // saves the audit entry too
        return await auth.GetCurrentUserAsync(user.Id, ct);
    }

    public async Task<UserDto> UnlinkGoogleAsync(CancellationToken ct = default)
    {
        var user = await MeAsync();
        if (user.GoogleSubject is null) throw new ValidationAppException("GOOGLE_NOT_LINKED", "No Google account is linked");
        // Without a password the account would have no way to sign in.
        if (user.PasswordHash is null) throw new ValidationAppException("GOOGLE_UNLINK_NEEDS_PASSWORD", "Set a password first");
        user.GoogleSubject = null;
        audit.Record(AuditActions.GoogleUnlinked, "User", user.Id.ToString(), null, null);
        await users.UpdateAsync(user);
        return await auth.GetCurrentUserAsync(user.Id, ct);
    }

    public async Task<UserDto> SetPasswordAsync(SetPasswordRequest request, CancellationToken ct = default)
    {
        var user = await MeAsync();
        if (user.PasswordHash is not null) throw new ValidationAppException("PASSWORD_ALREADY_SET", "Use change password instead");
        var result = await users.AddPasswordAsync(user, request.NewPassword ?? "");
        if (!result.Succeeded)
            throw new ValidationAppException(result.Errors.FirstOrDefault()?.Code ?? "PASSWORD_INVALID", string.Join(" ", result.Errors.Select(e => e.Description)));
        audit.Record(AuditActions.PasswordSet, "User", user.Id.ToString(), null, null);
        await db.SaveChangesAsync(ct);
        return await auth.GetCurrentUserAsync(user.Id, ct);
    }

    public async Task<UserDto> ChooseUserNameAsync(ChooseUserNameRequest request, CancellationToken ct = default)
    {
        var user = await MeAsync();
        if (!user.NeedsUserName) throw new ValidationAppException("USERNAME_ALREADY_CHOSEN", "The username can only be picked once");
        var name = (request.UserName ?? "").Trim();
        if (!UserNameRegex().IsMatch(name))
            throw new ValidationAppException("INVALID_USERNAME", "Username must be 3-20 characters: letters, digits, '_' or '.'");
        if ((await profanity.GetAsync(ct)).IsOffensiveName(name))
            throw new ValidationAppException("USERNAME_OFFENSIVE", "This username is not allowed");
        var taken = await users.FindByNameAsync(name);
        if (taken is not null && taken.Id != user.Id) throw new ConflictException("USERNAME_TAKEN", "This username is taken");
        var before = user.UserName;
        var result = await users.SetUserNameAsync(user, name);
        if (!result.Succeeded)
            throw new ValidationAppException(result.Errors.FirstOrDefault()?.Code ?? "INVALID_USERNAME", string.Join(" ", result.Errors.Select(e => e.Description)));
        user.NeedsUserName = false;
        audit.Record(AuditActions.UserNameChosen, "User", user.Id.ToString(), new { userName = before }, new { userName = name });
        await users.UpdateAsync(user);
        return await auth.GetCurrentUserAsync(user.Id, ct);
    }

    private async Task<ApplicationUser> MeAsync()
    {
        var user = await users.FindByIdAsync(currentUser.RequireUserId().ToString()) ?? throw new NotFoundException("User not found");
        if (user.IsDemo) throw new ForbiddenAppException("DEMO_LOCKED", "This is not available on the demo account");
        return user;
    }
}
