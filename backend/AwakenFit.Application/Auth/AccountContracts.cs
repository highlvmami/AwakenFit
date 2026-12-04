namespace AwakenFit.Application.Auth;

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record TemporaryPasswordDto(string Password);

/// <summary>Password management (spec §2). E-mail based reset comes later; until then admins issue temporary passwords.</summary>
public interface IAccountService
{
    /// <summary>Changes the caller's password, clears "must change" and signs out every other session.</summary>
    Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct = default);

    /// <summary>Admin: generates a temporary password; the user must change it on next sign-in.</summary>
    Task<TemporaryPasswordDto> IssueTemporaryPasswordAsync(Guid userId, CancellationToken ct = default);

    Task<bool> VerifyUserNameAsync(Guid userId, string userName, CancellationToken ct = default);
}
