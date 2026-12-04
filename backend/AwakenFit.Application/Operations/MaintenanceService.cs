using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Operations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace AwakenFit.Application.Operations;

public sealed record MaintenanceDto(bool Enabled, string? Message, DateTimeOffset? EstimatedEndAt, DateTimeOffset UpdatedAt);

public sealed record SetMaintenanceRequest(bool Enabled, string? Message, DateTimeOffset? EstimatedEndAt);

public interface IMaintenanceService
{
    /// <summary>Cached for a few seconds: this runs on every request through the maintenance middleware.</summary>
    Task<MaintenanceDto> GetAsync(CancellationToken ct = default);
    Task<MaintenanceDto> SetAsync(SetMaintenanceRequest request, CancellationToken ct = default);
}

public sealed class MaintenanceService(IAppDbContext db, IAuditService audit, IClock clock, IMemoryCache cache) : IMaintenanceService
{
    private const string CacheKey = "maintenance:state";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(5);

    public async Task<MaintenanceDto> GetAsync(CancellationToken ct = default)
    {
        if (cache.TryGetValue(CacheKey, out MaintenanceDto? cached) && cached is not null) return cached;
        var state = await db.MaintenanceStates.AsNoTracking().FirstOrDefaultAsync(ct) ?? new MaintenanceState();
        var dto = ToDto(state);
        cache.Set(CacheKey, dto, CacheTtl);
        return dto;
    }

    public async Task<MaintenanceDto> SetAsync(SetMaintenanceRequest request, CancellationToken ct = default)
    {
        if (request.Message is { Length: > 500 })
            throw new ValidationAppException("MESSAGE_TOO_LONG", "Message must be at most 500 characters");

        var state = await db.MaintenanceStates.FirstOrDefaultAsync(ct);
        if (state is null)
        {
            state = new MaintenanceState();
            db.MaintenanceStates.Add(state);
        }

        var before = ToDto(state);
        state.Set(request.Enabled, request.Message, request.EstimatedEndAt, clock.UtcNow);
        var after = ToDto(state);
        audit.Record(AuditActions.MaintenanceChanged, nameof(MaintenanceState), MaintenanceState.SingletonId.ToString(), before, after);
        await db.SaveChangesAsync(ct);
        cache.Remove(CacheKey);
        return after;
    }

    private static MaintenanceDto ToDto(MaintenanceState s) => new(s.Enabled, s.Message, s.EstimatedEndAt, s.UpdatedAt);
}
