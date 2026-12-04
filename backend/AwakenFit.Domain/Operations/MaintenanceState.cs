namespace AwakenFit.Domain.Operations;

/// <summary>O5 — single-row maintenance switch. While enabled, non-admin API calls get 503.</summary>
public class MaintenanceState
{
    public const int SingletonId = 1;

    public int Id { get; private set; } = SingletonId;
    public bool Enabled { get; private set; }
    public string? Message { get; private set; }
    public DateTimeOffset? EstimatedEndAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; } = DateTimeOffset.UtcNow;

    public void Set(bool enabled, string? message, DateTimeOffset? estimatedEndAt, DateTimeOffset now)
    {
        Enabled = enabled;
        Message = string.IsNullOrWhiteSpace(message) ? null : message.Trim();
        EstimatedEndAt = enabled ? estimatedEndAt : null;
        UpdatedAt = now;
    }
}
