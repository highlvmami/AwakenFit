using AwakenFit.Application.Common;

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

// ---------------------------------------------------------------------------------------------- Stage 14 — G7 account linking

public sealed record LinkGoogleRequest(string IdToken);

/// <summary>For accounts without a password (created with Google).</summary>
public sealed record SetPasswordRequest(string NewPassword);

public sealed record ChooseUserNameRequest(string UserName);

/// <summary>G7 — link or unlink Google, set a first password, pick the real username once.</summary>
public interface IAccountLinkService
{
    Task<UserDto> LinkGoogleAsync(LinkGoogleRequest request, CancellationToken ct = default);
    Task<UserDto> UnlinkGoogleAsync(CancellationToken ct = default);
    Task<UserDto> SetPasswordAsync(SetPasswordRequest request, CancellationToken ct = default);
    Task<UserDto> ChooseUserNameAsync(ChooseUserNameRequest request, CancellationToken ct = default);
}

// ---------------------------------------------------------------------------------------------- Stage 14 — G8 export and deletion

/// <summary>Accounts with a password confirm with it; Google-only accounts type their username.</summary>
public sealed record DeletionRequest(string? Password, string? ConfirmUserName, string? Reason);

public sealed record DeletionStatusDto(bool Pending, DateTimeOffset? RequestedAt, DateTimeOffset? ScheduledFor, int GraceDays);

public sealed record AdminDeletionDto(Guid Id, Guid UserId, string? UserName, DateTimeOffset RequestedAt, DateTimeOffset ScheduledFor,
    DateTimeOffset? CancelledAt, DateTimeOffset? CompletedAt, string? Reason);

public sealed record DataExportFile(string FileName, byte[] Content);

/// <summary>G8 (KVKK) — download everything as JSON; delete the account after a grace period that can be cancelled.</summary>
public interface IPrivacyService
{
    Task<DataExportFile> ExportAsync(CancellationToken ct = default);
    Task<DeletionStatusDto> DeletionStatusAsync(CancellationToken ct = default);
    Task<DeletionStatusDto> RequestDeletionAsync(DeletionRequest request, CancellationToken ct = default);
    Task<DeletionStatusDto> CancelDeletionAsync(CancellationToken ct = default);
}

public interface IAccountDeletionJobs
{
    /// <returns>Accounts deleted in this pass.</returns>
    Task<int> RunDueAsync(CancellationToken ct = default);
    Task<PagedResult<AdminDeletionDto>> ListAsync(bool pendingOnly, int page, int pageSize, CancellationToken ct = default);
}

/// <summary>Removes a user with every row and file of theirs; guilds they lead pass on or are disbanded.</summary>
public interface IAccountPurger
{
    Task PurgeAsync(Guid userId, CancellationToken ct = default);
}
