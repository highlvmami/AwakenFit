namespace AwakenFit.Domain.Competition;

public enum DuelResult { Win, Loss, Draw }

/// <summary>D4 — a hunter's PvP ladder state (Elo rating).</summary>
public class PvpProfile
{
    public Guid UserId { get; private set; }
    public int Rating { get; private set; }
    public int PeakRating { get; private set; }
    public int Wins { get; private set; }
    public int Losses { get; private set; }
    public int Draws { get; private set; }
    public DateTimeOffset? LastFightAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private PvpProfile() { }

    public static PvpProfile Create(Guid userId, int startRating, DateTimeOffset now) =>
        new() { UserId = userId, Rating = startRating, PeakRating = startRating, UpdatedAt = now };

    public int Played => Wins + Losses + Draws;

    public void Record(DuelResult result, int delta, int minRating, DateTimeOffset now)
    {
        Rating = Math.Max(minRating, Rating + delta);
        PeakRating = Math.Max(PeakRating, Rating);
        switch (result)
        {
            case DuelResult.Win: Wins++; break;
            case DuelResult.Loss: Losses++; break;
            default: Draws++; break;
        }
        LastFightAt = now;
        UpdatedAt = now;
    }

    /// <summary>Admin correction.</summary>
    public void SetRating(int rating, DateTimeOffset now)
    {
        Rating = Math.Max(0, rating);
        PeakRating = Math.Max(PeakRating, Rating);
        UpdatedAt = now;
    }
}

/// <summary>One fought duel. The attacker fights the defender's server-side snapshot; both ratings change.</summary>
public class PvpMatch
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid AttackerId { get; private set; }
    public Guid DefenderId { get; private set; }
    public Guid BattleId { get; private set; }
    /// <summary>From the attacker's side.</summary>
    public DuelResult Result { get; private set; }
    public int AttackerRatingBefore { get; private set; }
    public int DefenderRatingBefore { get; private set; }
    public int AttackerDelta { get; private set; }
    public int DefenderDelta { get; private set; }
    public bool Rewarded { get; private set; }
    public DateOnly Day { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private PvpMatch() { }

    public static PvpMatch Create(Guid attacker, Guid defender, Guid battleId, DuelResult result, int attackerBefore, int defenderBefore, int attackerDelta,
        int defenderDelta, bool rewarded, DateOnly day, DateTimeOffset now) => new()
    {
        AttackerId = attacker, DefenderId = defender, BattleId = battleId, Result = result, AttackerRatingBefore = attackerBefore,
        DefenderRatingBefore = defenderBefore, AttackerDelta = attackerDelta, DefenderDelta = defenderDelta, Rewarded = rewarded, Day = day, CreatedAt = now,
    };
}

public static class Elo
{
    /// <summary>Expected score of A against B (0-1).</summary>
    public static double Expected(int ratingA, int ratingB) => 1 / (1 + Math.Pow(10, (ratingB - ratingA) / 400.0));

    public static double Score(DuelResult r) => r switch { DuelResult.Win => 1, DuelResult.Loss => 0, _ => 0.5 };

    /// <summary>Rating changes of attacker and defender. Zero-sum before the rating floor is applied.</summary>
    public static (int Attacker, int Defender) Deltas(int attacker, int defender, DuelResult result, double k)
    {
        var a = (int)Math.Round(k * (Score(result) - Expected(attacker, defender)), MidpointRounding.AwayFromZero);
        return (a, -a);
    }
}

public static class PvpTiers
{
    public static PvpTier For(int rating, IReadOnlyList<PvpTier> tiers) =>
        tiers.Where(t => rating >= t.MinRating).OrderByDescending(t => t.MinRating).FirstOrDefault()
        ?? tiers.OrderBy(t => t.MinRating).First();

    /// <summary>
    /// The engine ends a fight at its turn limit without a winner: that is a draw when both sides still stand.
    /// </summary>
    public static DuelResult Outcome(bool attackerWon, double attackerHp) =>
        attackerWon ? DuelResult.Win : attackerHp > 0 ? DuelResult.Draw : DuelResult.Loss;
}
