using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Domain;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Operations;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Versioning;

/// <summary>Response of <c>GET /api/version</c> (spec §3).</summary>
public sealed record VersionInfoDto(
    string WebVersion,
    string MinNativeVersion,
    string LatestNativeVersion,
    string? ApkUrl,
    string? ApkSha256,
    string Changelog,
    DateTimeOffset UpdatedAt);

public sealed record UpdateVersionRequest(
    string WebVersion,
    string MinNativeVersion,
    string LatestNativeVersion,
    string? ApkUrl,
    string? ApkSha256,
    string? Changelog);

public interface IVersionService
{
    Task<VersionInfoDto> GetAsync(CancellationToken ct = default);
    Task<VersionInfoDto> UpdateAsync(UpdateVersionRequest request, CancellationToken ct = default);
}

public sealed class VersionService(IAppDbContext db, IAuditService audit, IClock clock) : IVersionService
{
    public async Task<VersionInfoDto> GetAsync(CancellationToken ct = default) =>
        ToDto(await db.AppVersionInfos.AsNoTracking().FirstOrDefaultAsync(ct) ?? new AppVersionInfo());

    public async Task<VersionInfoDto> UpdateAsync(UpdateVersionRequest request, CancellationToken ct = default)
    {
        var entity = await db.AppVersionInfos.FirstOrDefaultAsync(ct);
        if (entity is null)
        {
            entity = new AppVersionInfo();
            db.AppVersionInfos.Add(entity);
        }

        var before = ToDto(entity);
        try
        {
            entity.Update(request.WebVersion, request.MinNativeVersion, request.LatestNativeVersion,
                request.ApkUrl, request.ApkSha256, request.Changelog ?? string.Empty, clock.UtcNow);
        }
        catch (DomainException ex)
        {
            throw new ValidationAppException("INVALID_VERSION", ex.Message);
        }

        var after = ToDto(entity);
        audit.Record(AuditActions.VersionUpdated, nameof(AppVersionInfo), AppVersionInfo.SingletonId.ToString(), before, after);
        await db.SaveChangesAsync(ct);
        return after;
    }

    private static VersionInfoDto ToDto(AppVersionInfo v) =>
        new(v.WebVersion, v.MinNativeVersion, v.LatestNativeVersion, v.ApkUrl, v.ApkSha256, v.Changelog, v.UpdatedAt);
}
