using System.Text.Json;
using AwakenFit.Application.Common;
using AwakenFit.Domain.Auditing;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Auditing;

public interface IAuditService
{
    /// <summary>Adds an audit entry to the current unit of work; it is saved with the caller's SaveChanges.</summary>
    void Record(string action, string entityType, string? entityId, object? oldValue, object? newValue);

    Task<PagedResult<AuditLogDto>> ListAsync(AuditLogQuery query, CancellationToken ct = default);
}

public sealed record AuditLogQuery(string? Action = null, string? EntityType = null, Guid? ActorUserId = null, int Page = 1, int PageSize = 25);

public sealed record AuditLogDto(long Id, DateTimeOffset CreatedAt, Guid? ActorUserId, string ActorName, string Action,
    string EntityType, string? EntityId, string? OldValue, string? NewValue, string? IpAddress);

public sealed class AuditService(IAppDbContext db, ICurrentUser currentUser, IClock clock) : IAuditService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Record(string action, string entityType, string? entityId, object? oldValue, object? newValue)
    {
        db.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.UserName ?? "system",
            action,
            entityType,
            entityId,
            Serialize(oldValue),
            Serialize(newValue),
            currentUser.IpAddress,
            clock.UtcNow));
    }

    public async Task<PagedResult<AuditLogDto>> ListAsync(AuditLogQuery query, CancellationToken ct = default)
    {
        var page = new PageRequest(query.Page, query.PageSize);
        var q = db.AuditLogs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Action)) q = q.Where(a => a.Action == query.Action);
        if (!string.IsNullOrWhiteSpace(query.EntityType)) q = q.Where(a => a.EntityType == query.EntityType);
        if (query.ActorUserId is { } actor) q = q.Where(a => a.ActorUserId == actor);

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(a => a.Id).Skip(page.Skip).Take(page.SafePageSize)
            .Select(a => new AuditLogDto(a.Id, a.CreatedAt, a.ActorUserId, a.ActorName, a.Action, a.EntityType,
                a.EntityId, a.OldValue, a.NewValue, a.IpAddress))
            .ToListAsync(ct);
        return new PagedResult<AuditLogDto>(items, page.SafePage, page.SafePageSize, total);
    }

    private static string? Serialize(object? value) => value switch
    {
        null => null,
        string s => s,
        _ => JsonSerializer.Serialize(value, Json),
    };
}
