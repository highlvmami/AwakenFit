using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.FeatureFlags;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace AwakenFit.Application.FeatureFlags;

public sealed record FeatureFlagDto(Guid Id, string Key, string Description, bool Enabled, int RolloutPercent,
    IReadOnlyList<string> AllowedRoles, IReadOnlyList<Guid> AllowedUserIds, DateTimeOffset UpdatedAt);

public sealed record UpsertFeatureFlagRequest(string Key, string Description, bool Enabled, int RolloutPercent,
    IReadOnlyList<string>? AllowedRoles, IReadOnlyList<Guid>? AllowedUserIds);

public interface IFeatureFlagService
{
    Task<bool> IsEnabledAsync(string key, FeatureContext context, CancellationToken ct = default);
    Task<IReadOnlyDictionary<string, bool>> EvaluateAllAsync(FeatureContext context, CancellationToken ct = default);
    Task<IReadOnlyList<FeatureFlagDto>> ListAsync(CancellationToken ct = default);
    Task<FeatureFlagDto> CreateAsync(UpsertFeatureFlagRequest request, CancellationToken ct = default);
    Task<FeatureFlagDto> UpdateAsync(string key, UpsertFeatureFlagRequest request, CancellationToken ct = default);
    Task DeleteAsync(string key, CancellationToken ct = default);
}

public sealed class FeatureFlagService(IAppDbContext db, IAuditService audit, IClock clock, IMemoryCache cache) : IFeatureFlagService
{
    private const string CacheKey = "feature-flags:all";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(15);

    public async Task<bool> IsEnabledAsync(string key, FeatureContext context, CancellationToken ct = default)
    {
        var flags = await LoadAsync(ct);
        return flags.TryGetValue(key, out var flag) && flag.IsEnabledFor(context);
    }

    public async Task<IReadOnlyDictionary<string, bool>> EvaluateAllAsync(FeatureContext context, CancellationToken ct = default)
    {
        var flags = await LoadAsync(ct);
        return flags.ToDictionary(f => f.Key, f => f.Value.IsEnabledFor(context));
    }

    public async Task<IReadOnlyList<FeatureFlagDto>> ListAsync(CancellationToken ct = default) =>
        (await db.FeatureFlags.AsNoTracking().OrderBy(f => f.Key).ToListAsync(ct)).Select(ToDto).ToList();

    public async Task<FeatureFlagDto> CreateAsync(UpsertFeatureFlagRequest request, CancellationToken ct = default)
    {
        var key = FeatureFlag.NormalizeKey(request.Key);
        if (await db.FeatureFlags.AnyAsync(f => f.Key == key, ct))
            throw new ConflictException("FEATURE_EXISTS", $"Feature '{key}' already exists");

        var flag = FeatureFlag.Create(key, request.Description);
        flag.Update(request.Description, request.Enabled, request.RolloutPercent,
            request.AllowedRoles ?? Array.Empty<string>(), request.AllowedUserIds ?? Array.Empty<Guid>(), clock.UtcNow);
        db.FeatureFlags.Add(flag);
        audit.Record(AuditActions.FeatureFlagCreated, nameof(FeatureFlag), key, null, ToDto(flag));
        await db.SaveChangesAsync(ct);
        cache.Remove(CacheKey);
        return ToDto(flag);
    }

    public async Task<FeatureFlagDto> UpdateAsync(string key, UpsertFeatureFlagRequest request, CancellationToken ct = default)
    {
        var flag = await FindAsync(key, ct);
        var before = ToDto(flag);
        flag.Update(request.Description, request.Enabled, request.RolloutPercent,
            request.AllowedRoles ?? Array.Empty<string>(), request.AllowedUserIds ?? Array.Empty<Guid>(), clock.UtcNow);
        audit.Record(AuditActions.FeatureFlagUpdated, nameof(FeatureFlag), flag.Key, before, ToDto(flag));
        await db.SaveChangesAsync(ct);
        cache.Remove(CacheKey);
        return ToDto(flag);
    }

    public async Task DeleteAsync(string key, CancellationToken ct = default)
    {
        var flag = await FindAsync(key, ct);
        audit.Record(AuditActions.FeatureFlagDeleted, nameof(FeatureFlag), flag.Key, ToDto(flag), null);
        db.FeatureFlags.Remove(flag);
        await db.SaveChangesAsync(ct);
        cache.Remove(CacheKey);
    }

    private async Task<FeatureFlag> FindAsync(string key, CancellationToken ct)
    {
        var normalized = FeatureFlag.NormalizeKey(key);
        return await db.FeatureFlags.FirstOrDefaultAsync(f => f.Key == normalized, ct)
               ?? throw new NotFoundException($"Feature '{normalized}' not found");
    }

    private async Task<Dictionary<string, FeatureFlag>> LoadAsync(CancellationToken ct)
    {
        if (cache.TryGetValue(CacheKey, out Dictionary<string, FeatureFlag>? cached) && cached is not null) return cached;
        var all = await db.FeatureFlags.AsNoTracking().ToDictionaryAsync(f => f.Key, ct);
        cache.Set(CacheKey, all, CacheTtl);
        return all;
    }

    private static FeatureFlagDto ToDto(FeatureFlag f) =>
        new(f.Id, f.Key, f.Description, f.Enabled, f.RolloutPercent, f.AllowedRoles.ToList(), f.AllowedUserIds.ToList(), f.UpdatedAt);
}
