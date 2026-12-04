using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Sessions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace AwakenFit.Application.Sessions;

public sealed record SessionDto(Guid Id, string DeviceName, string Platform, string? ApproximateLocation,
    DateTimeOffset CreatedAt, DateTimeOffset LastSeenAt, bool IsCurrent);

public interface ISessionService
{
    Task<IReadOnlyList<SessionDto>> ListActiveAsync(Guid userId, Guid? currentSessionId, CancellationToken ct = default);
    Task RevokeAsync(Guid userId, Guid sessionId, CancellationToken ct = default);
    /// <returns>Number of sessions revoked.</returns>
    Task<int> RevokeAllAsync(Guid userId, Guid? exceptSessionId, CancellationToken ct = default);
    /// <summary>Admin: revoke all sessions of another user.</summary>
    Task<int> AdminRevokeAllAsync(Guid userId, CancellationToken ct = default);
    /// <summary>Used by JWT validation so that a revoked session's access token stops working quickly.</summary>
    Task<bool> IsActiveAsync(Guid sessionId, CancellationToken ct = default);
    /// <summary>Drops the cached "active" answer after a session was revoked elsewhere (logout, token theft).</summary>
    void Forget(Guid sessionId);
}

public sealed class SessionService(IAppDbContext db, IClock clock, IMemoryCache cache, IAuditService audit) : ISessionService
{
    private static readonly TimeSpan ActiveCacheTtl = TimeSpan.FromSeconds(30);
    private static string CacheKey(Guid id) => $"session-active:{id}";

    public async Task<IReadOnlyList<SessionDto>> ListActiveAsync(Guid userId, Guid? currentSessionId, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var sessions = await db.UserSessions.AsNoTracking()
            .Where(s => s.UserId == userId && s.RevokedAt == null && s.ExpiresAt > now)
            .OrderByDescending(s => s.LastSeenAt)
            .ToListAsync(ct);
        return sessions.Select(s => new SessionDto(s.Id, s.DeviceName, s.Platform, s.ApproximateLocation,
            s.CreatedAt, s.LastSeenAt, s.Id == currentSessionId)).ToList();
    }

    public async Task RevokeAsync(Guid userId, Guid sessionId, CancellationToken ct = default)
    {
        var session = await db.UserSessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, ct)
                      ?? throw new NotFoundException("Session not found");
        session.Revoke(clock.UtcNow, "user");
        await db.SaveChangesAsync(ct);
        cache.Remove(CacheKey(sessionId));
    }

    public async Task<int> RevokeAllAsync(Guid userId, Guid? exceptSessionId, CancellationToken ct = default)
    {
        var count = await RevokeWhereAsync(userId, exceptSessionId, "user-all", ct);
        await db.SaveChangesAsync(ct);
        return count;
    }

    public async Task<int> AdminRevokeAllAsync(Guid userId, CancellationToken ct = default)
    {
        var count = await RevokeWhereAsync(userId, null, "admin", ct);
        audit.Record(AuditActions.SessionRevokedByAdmin, "User", userId.ToString(), null, new { revoked = count });
        await db.SaveChangesAsync(ct);
        return count;
    }

    public async Task<bool> IsActiveAsync(Guid sessionId, CancellationToken ct = default)
    {
        if (cache.TryGetValue(CacheKey(sessionId), out bool active)) return active;
        var now = clock.UtcNow;
        active = await db.UserSessions.AsNoTracking()
            .AnyAsync(s => s.Id == sessionId && s.RevokedAt == null && s.ExpiresAt > now, ct);
        cache.Set(CacheKey(sessionId), active, ActiveCacheTtl);
        return active;
    }

    public void Forget(Guid sessionId) => cache.Remove(CacheKey(sessionId));

    private async Task<int> RevokeWhereAsync(Guid userId, Guid? exceptSessionId, string reason, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var sessions = await db.UserSessions
            .Where(s => s.UserId == userId && s.RevokedAt == null && s.Id != exceptSessionId)
            .ToListAsync(ct);
        foreach (var s in sessions)
        {
            s.Revoke(now, reason);
            cache.Remove(CacheKey(s.Id));
        }
        return sessions.Count;
    }
}
