namespace AwakenFit.Domain.Competition;

/// <summary>What a challenge counts. <see cref="ExerciseReps"/> needs an exercise (e.g. push-ups).</summary>
public enum ChallengeMetric { Xp, Workouts, Minutes, DistanceKm, ExerciseReps }

public enum ChallengeStatus { Pending, Active, Declined, Cancelled, Expired, Completed }

/// <summary>
/// D7 — "you cannot do more push-ups than me this week". A friend accepts, then both sides' counted workouts in the window
/// are compared; the winner is rewarded when the time runs out.
/// </summary>
public class Challenge
{
    public const int MessageMax = 140;

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid ChallengerId { get; private set; }
    public Guid OpponentId { get; private set; }
    public ChallengeMetric Metric { get; private set; }
    public Guid? ExerciseId { get; private set; }
    public int DurationDays { get; private set; }
    public string? Message { get; private set; }
    public ChallengeStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? StartsAt { get; private set; }
    public DateTimeOffset? EndsAt { get; private set; }
    public double ChallengerScore { get; private set; }
    public double OpponentScore { get; private set; }
    /// <summary>Null on a tie.</summary>
    public Guid? WinnerId { get; private set; }
    public DateTimeOffset? FinishedAt { get; private set; }

    private Challenge() { }

    public static Challenge Create(Guid challenger, Guid opponent, ChallengeMetric metric, Guid? exerciseId, int days, string? message, DateTimeOffset now)
    {
        if (challenger == opponent) throw new DomainException("You cannot challenge yourself", "CHALLENGE_SELF");
        if (metric == ChallengeMetric.ExerciseReps && exerciseId is null) throw new DomainException("Choose an exercise", "CHALLENGE_INVALID");
        var m = string.IsNullOrWhiteSpace(message) ? null : message.Trim();
        if (m is { Length: > MessageMax }) throw new DomainException($"Message must be at most {MessageMax} characters", "CHALLENGE_INVALID");
        return new Challenge
        {
            ChallengerId = challenger, OpponentId = opponent, Metric = metric, ExerciseId = metric == ChallengeMetric.ExerciseReps ? exerciseId : null,
            DurationDays = days, Message = m, Status = ChallengeStatus.Pending, CreatedAt = now,
        };
    }

    public bool Involves(Guid user) => ChallengerId == user || OpponentId == user;

    public Guid Other(Guid me) => me == ChallengerId ? OpponentId : ChallengerId;

    public void Accept(Guid by, DateTimeOffset now)
    {
        if (Status != ChallengeStatus.Pending) throw new DomainException("This challenge is not waiting for an answer", "CHALLENGE_CLOSED");
        if (by != OpponentId) throw new DomainException("Only the challenged hunter can accept", "CHALLENGE_NOT_OPPONENT");
        Status = ChallengeStatus.Active;
        StartsAt = now;
        EndsAt = now.AddDays(DurationDays);
    }

    public void Decline(Guid by, DateTimeOffset now)
    {
        if (Status != ChallengeStatus.Pending) throw new DomainException("This challenge is not waiting for an answer", "CHALLENGE_CLOSED");
        if (by == OpponentId) Status = ChallengeStatus.Declined;
        else if (by == ChallengerId) Status = ChallengeStatus.Cancelled;
        else throw new DomainException("Not your challenge", "CHALLENGE_NOT_OPPONENT");
        FinishedAt = now;
    }

    /// <summary>An unanswered challenge runs out.</summary>
    public bool ExpireIfStale(DateTimeOffset now, int expireHours)
    {
        if (Status != ChallengeStatus.Pending || now < CreatedAt.AddHours(expireHours)) return false;
        Status = ChallengeStatus.Expired;
        FinishedAt = now;
        return true;
    }

    public void SetScores(double challenger, double opponent)
    {
        if (Status != ChallengeStatus.Active) return;
        ChallengerScore = Math.Round(Math.Max(0, challenger), 2);
        OpponentScore = Math.Round(Math.Max(0, opponent), 2);
    }

    /// <summary>Closes an active challenge whose time is up; returns true when this call finished it.</summary>
    public bool FinishIfDue(DateTimeOffset now)
    {
        if (Status != ChallengeStatus.Active || EndsAt is not { } end || now < end) return false;
        Status = ChallengeStatus.Completed;
        FinishedAt = now;
        WinnerId = ChallengerScore > OpponentScore ? ChallengerId : OpponentScore > ChallengerScore ? OpponentId : null;
        return true;
    }

    public double ScoreOf(Guid user) => user == ChallengerId ? ChallengerScore : OpponentScore;
}
