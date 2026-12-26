namespace AwakenFit.Domain.Competition;

public enum TagStatus { Pending, Accepted, Declined, Expired }

/// <summary>
/// Halı saha — a friend tagged on a photo-proof match. When they accept, the match is added to their own history as a copy
/// (same time, length and intensity, sharing the photo) and both sides get the flat team bonus.
/// </summary>
public class WorkoutTag
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid WorkoutId { get; private set; }
    public Guid OwnerId { get; private set; }
    public Guid TaggedUserId { get; private set; }
    public TagStatus Status { get; private set; }
    public Guid? CopyWorkoutId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }

    private WorkoutTag() { }

    public static WorkoutTag Create(Guid workoutId, Guid owner, Guid tagged, DateTimeOffset now)
    {
        if (owner == tagged) throw new DomainException("You cannot tag yourself", "TAG_SELF");
        return new WorkoutTag { WorkoutId = workoutId, OwnerId = owner, TaggedUserId = tagged, Status = TagStatus.Pending, CreatedAt = now };
    }

    public void Accept(Guid copyWorkoutId, DateTimeOffset now)
    {
        Ensure(now);
        Status = TagStatus.Accepted;
        CopyWorkoutId = copyWorkoutId;
        DecidedAt = now;
    }

    public void Decline(DateTimeOffset now)
    {
        Ensure(now);
        Status = TagStatus.Declined;
        DecidedAt = now;
    }

    public bool ExpireIfStale(DateTimeOffset now, int days)
    {
        if (Status != TagStatus.Pending || now < CreatedAt.AddDays(days)) return false;
        Status = TagStatus.Expired;
        DecidedAt = now;
        return true;
    }

    private void Ensure(DateTimeOffset now)
    {
        if (Status != TagStatus.Pending) throw new DomainException("This tag was already answered", "TAG_CLOSED");
    }
}

/// <summary>H5 — training together: both started and both finished within the tolerance of each other.</summary>
public static class PartnerRules
{
    public static bool Together(DateTimeOffset aStart, int aSeconds, DateTimeOffset bStart, int bSeconds, PartnerSettings s)
    {
        if (aSeconds < s.MinMinutes * 60 || bSeconds < s.MinMinutes * 60) return false;
        var tolerance = TimeSpan.FromMinutes(s.ToleranceMinutes);
        var startGap = (aStart - bStart).Duration();
        var endGap = (aStart.AddSeconds(aSeconds) - bStart.AddSeconds(bSeconds)).Duration();
        return startGap <= tolerance && endGap <= tolerance;
    }
}
