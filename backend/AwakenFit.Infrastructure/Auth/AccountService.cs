using System.Security.Cryptography;
using AwakenFit.Application.Auditing;
using AwakenFit.Application.Auth;
using AwakenFit.Application.Common;
using AwakenFit.Application.Sessions;
using AwakenFit.Domain.Auditing;
using AwakenFit.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;

namespace AwakenFit.Infrastructure.Auth;

public sealed class AccountService(UserManager<ApplicationUser> users, ICurrentUser currentUser, ISessionService sessions,
    IAuditService audit) : IAccountService
{
    public async Task ChangePasswordAsync(ChangePasswordRequest r, CancellationToken ct = default)
    {
        var uid = currentUser.RequireUserId();
        var user = await users.FindByIdAsync(uid.ToString()) ?? throw new NotFoundException("User not found");
        if (user.IsDemo) throw new ForbiddenAppException("DEMO_LOCKED", "This is not available on the demo account");
        if (string.IsNullOrEmpty(r.NewPassword) || r.NewPassword == r.CurrentPassword)
            throw new ValidationAppException("PASSWORD_SAME", "The new password must be different");
        if (!await users.CheckPasswordAsync(user, r.CurrentPassword ?? string.Empty))
            throw new ValidationAppException("PASSWORD_WRONG", "Current password is wrong");
        var result = await users.ChangePasswordAsync(user, r.CurrentPassword!, r.NewPassword);
        if (!result.Succeeded)
            throw new ValidationAppException(result.Errors.FirstOrDefault()?.Code ?? "PASSWORD_INVALID",
                string.Join(" ", result.Errors.Select(e => e.Description)));
        user.MustChangePassword = false;
        await users.UpdateAsync(user);
        await sessions.RevokeAllAsync(uid, currentUser.SessionId, ct);
    }

    public async Task<TemporaryPasswordDto> IssueTemporaryPasswordAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException("User not found");
        var password = Generate();
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var result = await users.ResetPasswordAsync(user, token, password);
        if (!result.Succeeded) throw new InvalidOperationException("Temporary password rejected by the password policy");
        user.MustChangePassword = true;
        await users.UpdateAsync(user);
        await users.ResetAccessFailedCountAsync(user);
        await users.SetLockoutEndDateAsync(user, null);
        // The password itself is never written to the audit log. Saved together with the session revocation.
        audit.Record(AuditActions.TemporaryPasswordIssued, "User", userId.ToString(), null, new { mustChangePassword = true });
        await sessions.AdminRevokeAllAsync(userId, ct);
        return new TemporaryPasswordDto(password);
    }

    public async Task<bool> VerifyUserNameAsync(Guid userId, string userName, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        return user?.UserName is { } name && string.Equals(name, userName?.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>12 characters from an unambiguous alphabet with at least one lower, upper and digit.</summary>
    private static string Generate()
    {
        const string lower = "abcdefghjkmnpqrstuvwxyz", upper = "ABCDEFGHJKMNPQRSTUVWXYZ", digits = "23456789";
        const string all = lower + upper + digits;
        var chars = new char[12];
        chars[0] = lower[RandomNumberGenerator.GetInt32(lower.Length)];
        chars[1] = upper[RandomNumberGenerator.GetInt32(upper.Length)];
        chars[2] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        for (var i = 3; i < chars.Length; i++) chars[i] = all[RandomNumberGenerator.GetInt32(all.Length)];
        RandomNumberGenerator.Shuffle(chars.AsSpan());
        return new string(chars);
    }
}
