namespace AwakenFit.Domain.Auditing;

/// <summary>
/// Append-only record of a privileged action (spec §10 "Denetim kaydı").
/// Has no mutators; the database additionally rejects UPDATE/DELETE with a trigger.
/// </summary>
public class AuditLog
{
    public long Id { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Guid? ActorUserId { get; private set; }
    public string ActorName { get; private set; } = string.Empty;
    public string Action { get; private set; } = string.Empty;
    public string EntityType { get; private set; } = string.Empty;
    public string? EntityId { get; private set; }
    /// <summary>JSON snapshot before the change (null for creates/reads).</summary>
    public string? OldValue { get; private set; }
    /// <summary>JSON snapshot after the change (null for deletes/reads).</summary>
    public string? NewValue { get; private set; }
    public string? IpAddress { get; private set; }

    private AuditLog() { }

    public static AuditLog Create(Guid? actorUserId, string actorName, string action, string entityType,
        string? entityId, string? oldValue, string? newValue, string? ipAddress, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(action)) throw new DomainException("Audit action is required");
        if (string.IsNullOrWhiteSpace(entityType)) throw new DomainException("Audit entity type is required");

        return new AuditLog
        {
            CreatedAt = now,
            ActorUserId = actorUserId,
            ActorName = string.IsNullOrWhiteSpace(actorName) ? "system" : actorName,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            OldValue = oldValue,
            NewValue = newValue,
            IpAddress = ipAddress,
        };
    }
}
