using AwakenFit.Application.Common;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Operations;

namespace AwakenFit.Application.Admin;

// ---------------------------------------------------------------------------------------------- audience

public sealed record AudiencePreviewDto(int Matching, int Checked, bool Exact, IReadOnlyList<string> Sample);

// ---------------------------------------------------------------------------------------------- P1 announcements

public sealed record AnnouncementRequest(LocalizedText Title, LocalizedText Body, string? Link, bool Push, Audience? Audience,
    DateTimeOffset? ScheduledAt, DateTimeOffset? VisibleUntil);

public sealed record AnnouncementDto(Guid Id, LocalizedText Title, LocalizedText Body, string? Link, bool Push, Audience Audience,
    AdminJobStatus Status, DateTimeOffset? ScheduledAt, DateTimeOffset VisibleUntil, DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt,
    int Processed, int Recipients, int Dismissed, string CreatedBy, DateTimeOffset CreatedAt);

/// <summary>What a user sees in the banner, in their language.</summary>
public sealed record UserAnnouncementDto(Guid Id, string Title, string Body, string? Link, DateTimeOffset SentAt, DateTimeOffset VisibleUntil);

public interface IAnnouncementService
{
    Task<IReadOnlyList<UserAnnouncementDto>> ActiveAsync(CancellationToken ct = default);
    Task DismissAsync(Guid id, CancellationToken ct = default);
}

public interface IAdminAnnouncementService
{
    Task<PagedResult<AnnouncementDto>> ListAsync(int page, int pageSize, CancellationToken ct = default);
    Task<AnnouncementDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<AnnouncementDto> CreateAsync(AnnouncementRequest request, CancellationToken ct = default);
    Task<AnnouncementDto> UpdateAsync(Guid id, AnnouncementRequest request, CancellationToken ct = default);
    Task<AnnouncementDto> CancelAsync(Guid id, CancellationToken ct = default);
    Task<AudiencePreviewDto> PreviewAsync(Audience audience, CancellationToken ct = default);
}

// ---------------------------------------------------------------------------------------------- bulk grants

public sealed record BulkGrantRequest(long Gold, long Diamonds, string? ItemKey, int Quantity, string Reason, bool Notify, LocalizedText? Message,
    Audience? Audience, DateTimeOffset? ScheduledAt);

public sealed record BulkGrantDto(Guid Id, long Gold, long Diamonds, string? ItemKey, int ItemQuantity, string Reason, bool Notify,
    LocalizedText? Message, Audience Audience, AdminJobStatus Status, DateTimeOffset? ScheduledAt, DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt, int Processed, int Recipients, string CreatedBy, DateTimeOffset CreatedAt);

public interface IAdminBulkGrantService
{
    Task<PagedResult<BulkGrantDto>> ListAsync(int page, int pageSize, CancellationToken ct = default);
    Task<BulkGrantDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<BulkGrantDto> CreateAsync(BulkGrantRequest request, CancellationToken ct = default);
    Task<BulkGrantDto> CancelAsync(Guid id, CancellationToken ct = default);
}

/// <summary>Walks due announcements and bulk grants in batches (worker and right after creation).</summary>
public interface IAdminJobs
{
    /// <returns>Users handled in this pass.</returns>
    Task<int> RunDueAsync(CancellationToken ct = default);
}

// ---------------------------------------------------------------------------------------------- sanctions

public sealed record SanctionRequest(SanctionKind Kind, string Reason, DateTimeOffset? Until, int? Days);

public sealed record SanctionDto(Guid Id, Guid UserId, SanctionKind Kind, string Reason, DateTimeOffset? Until, bool Active,
    string CreatedBy, DateTimeOffset CreatedAt, DateTimeOffset? LiftedAt, string? LiftedBy);

public interface ISanctionService
{
    Task<IReadOnlyList<SanctionDto>> ListAsync(Guid userId, CancellationToken ct = default);
    Task<SanctionDto> ApplyAsync(Guid userId, SanctionRequest request, CancellationToken ct = default);
    Task<SanctionDto?> LiftAsync(Guid userId, CancellationToken ct = default);
    /// <summary>The active sanction of a user (sign-in uses it to explain why the account is locked).</summary>
    Task<SanctionDto?> ActiveAsync(Guid userId, CancellationToken ct = default);
}

// ---------------------------------------------------------------------------------------------- P2 view as user

public sealed record ViewAsRequest(string Reason);

public sealed record ViewAsDto(string AccessToken, DateTimeOffset ExpiresAt, Guid UserId, string UserName, bool ReadOnly);

public sealed record ViewAsStatusDto(bool Active, Guid? ViewerId, string? ViewerName, Guid? UserId, string? UserName, DateTimeOffset? ExpiresAt);

public interface IViewAsService
{
    Task<ViewAsDto> StartAsync(Guid userId, ViewAsRequest request, CancellationToken ct = default);
}

// ---------------------------------------------------------------------------------------------- statistics

/// <summary>One UTC day. Trainers = distinct people who logged a workout that day.</summary>
public sealed record StatsDayDto(DateOnly Day, int NewUsers, int Trainers, int Workouts, int Minutes);

public sealed record PopularSportDto(Guid SportId, string Key, LocalizedText Name, string Icon, int Workouts, int Users, int Minutes);

public sealed record AdminStatsDto(int TotalUsers, int DailyActiveUsers, int WeeklyActiveUsers, int MonthlyActiveUsers, int Suspended,
    int Banned, int OpenTickets, IReadOnlyList<StatsDayDto> Days, IReadOnlyList<PopularSportDto> PopularSports,
    IReadOnlyDictionary<string, int> Languages);

public interface IAdminStatsService
{
    Task<AdminStatsDto> GetAsync(int days, CancellationToken ct = default);
}

// ---------------------------------------------------------------------------------------------- O3 backups

public sealed record BackupFileDto(string Name, long SizeBytes, DateTimeOffset CreatedAt);

/// <summary>
/// O3 — what the server can see of the nightly backups. <c>Mode</c> is "directory" when the backup folder is mounted read-only into
/// the API container (docker-compose), otherwise "external" (GitHub Actions workflow, see the README).
/// </summary>
public sealed record BackupStatusDto(string Mode, int RetentionDays, string Schedule, DateTimeOffset? LastBackupAt, bool? Healthy,
    IReadOnlyList<BackupFileDto> Files);

public interface IBackupStatusService
{
    Task<BackupStatusDto> GetAsync(CancellationToken ct = default);
}
