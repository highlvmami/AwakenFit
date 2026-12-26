namespace AwakenFit.Domain.Users;

/// <summary>
/// G8 — a request to delete an account for good (KVKK). Nothing is removed during the grace period, and the user can take it back.
/// When it runs, every row of the user is removed; this record stays with only the id and the dates as proof.
/// </summary>
public class AccountDeletion
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public DateTimeOffset RequestedAt { get; private set; }
    public DateTimeOffset ScheduledFor { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    /// <summary>Optional reason the user gave (kept after deletion, without anything that identifies them).</summary>
    public string? Reason { get; private set; }

    private AccountDeletion() { }

    public static AccountDeletion Request(Guid userId, string? reason, int graceDays, DateTimeOffset now)
    {
        if (graceDays is < 0 or > 60) throw new DomainException("Grace period must be 0-60 days", "DELETION_INVALID");
        reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (reason is { Length: > 500 }) reason = reason[..500];
        return new AccountDeletion { UserId = userId, Reason = reason, RequestedAt = now, ScheduledFor = now.AddDays(graceDays) };
    }

    public bool IsPending => CancelledAt is null && CompletedAt is null;

    public bool IsDue(DateTimeOffset now) => IsPending && ScheduledFor <= now;

    public void Cancel(DateTimeOffset now)
    {
        if (!IsPending) throw new DomainException("There is no pending deletion", "DELETION_NOT_PENDING");
        CancelledAt = now;
    }

    public void Complete(DateTimeOffset now)
    {
        if (IsPending) CompletedAt = now;
    }
}
