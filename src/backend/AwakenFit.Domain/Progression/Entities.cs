namespace AwakenFit.Domain.Progression;

/// <summary>
/// The user's progression totals (a cache of the ledger: workout rewards + admin adjustments + allocations).
/// Level is derived from TotalXp; stat training values are derived from TrainingProgress with the cost curve.
/// </summary>
public class UserProgress
{
    public Guid UserId { get; private set; }
    public long TotalXp { get; private set; }
    /// <summary>Accumulated stat progress from training (and admin adjustments), per stat code.</summary>
    public Dictionary<string, double> TrainingProgress { get; private set; } = new();
    /// <summary>Free points the user spent, per stat code (kept apart from training, spec §4.4).</summary>
    public Dictionary<string, int> Allocated { get; private set; } = new();
    /// <summary>Extra free points granted by admins (or later by quests).</summary>
    public int BonusPoints { get; private set; }
    /// <summary>E1 — wallet cache: reward grants + workout gold + wallet transactions.</summary>
    public long Gold { get; private set; }
    public long Diamonds { get; private set; }
    /// <summary>Workouts that started before this moment no longer count (progress reset).</summary>
    public DateTimeOffset? ResetAt { get; private set; }
    /// <summary>Highest level whose level-up cinematic (H3) the client has shown.</summary>
    public int AcknowledgedLevel { get; private set; } = 1;
    /// <summary>J5 — prestige level and the history behind it. <see cref="TotalXp"/> counts XP since the last prestige.</summary>
    public int PrestigeLevel { get; private set; }
    public List<Seasons.PrestigeRecord> Prestiges { get; private set; } = new();

    /// <summary>XP set aside by prestiges; the ledger total minus this is the current cycle's XP.</summary>
    public long PrestigeXp => Prestiges.Sum(p => p.Xp);

    /// <summary>All XP ever earned (the ledger total).</summary>
    public long LifetimeXp => TotalXp + PrestigeXp;
    public DateTimeOffset UpdatedAt { get; private set; }

    private UserProgress() { }

    public static UserProgress Create(Guid userId, DateTimeOffset now) => new() { UserId = userId, UpdatedAt = now };

    public void SetTotals(long totalXp, IReadOnlyDictionary<string, double> trainingProgress, int bonusPoints, DateTimeOffset now)
    {
        TotalXp = Math.Max(0, totalXp);
        TrainingProgress = trainingProgress.Where(kv => kv.Value > 0).ToDictionary(kv => kv.Key, kv => Math.Round(kv.Value, 4));
        BonusPoints = Math.Max(0, bonusPoints);
        UpdatedAt = now;
    }

    public void SetWallet(long gold, long diamonds)
    {
        Gold = Math.Max(0, gold);
        Diamonds = Math.Max(0, diamonds);
    }

    public int EarnedPoints(LevelingBalance b) => (Leveling.FromTotalXp(TotalXp, b).Level - 1) * b.PointsPerLevel + BonusPoints;

    /// <summary>Can be negative after a level was lost (deleted workout); new level-ups pay the debt back first.</summary>
    public int FreePoints(LevelingBalance b) => EarnedPoints(b) - Allocated.Values.Sum();

    public Dictionary<string, int> Allocate(IReadOnlyDictionary<string, int> request, LevelingBalance b, DateTimeOffset now)
    {
        var clean = new Dictionary<string, int>();
        foreach (var (raw, points) in request)
        {
            if (points < 0) throw new DomainException("Points must be positive", "ALLOCATION_INVALID");
            if (points == 0) continue;
            var code = StatMap.Code(raw);
            clean[code] = (clean.TryGetValue(code, out var x) ? x : 0) + points;
        }
        var total = clean.Values.Sum();
        if (total == 0) throw new DomainException("Nothing to allocate", "ALLOCATION_INVALID");
        if (total > FreePoints(b)) throw new DomainException("Not enough free points", "ALLOCATION_NOT_ENOUGH");
        foreach (var (k, v) in clean) Allocated[k] = (Allocated.TryGetValue(k, out var a) ? a : 0) + v;
        UpdatedAt = now;
        return clean;
    }

    public void AcknowledgeLevel(int level, LevelingBalance b)
    {
        var current = Leveling.FromTotalXp(TotalXp, b).Level;
        AcknowledgedLevel = Math.Clamp(level, 1, current);
    }

    /// <summary>
    /// J5 — prestige: the level starts again from 1 (free points are refunded because they come from levels); training
    /// stats, history, achievements and cosmetics stay. Returns the new prestige level.
    /// </summary>
    public int Prestige(int requiredLevel, int maxPrestige, LevelingBalance b, DateTimeOffset now)
    {
        var level = Leveling.FromTotalXp(TotalXp, b).Level;
        if (level < requiredLevel) throw new DomainException($"Prestige opens at level {requiredLevel}", "PRESTIGE_LEVEL_LOW");
        if (PrestigeLevel >= maxPrestige) throw new DomainException("Highest prestige reached", "PRESTIGE_MAX");
        PrestigeLevel++;
        Prestiges = [.. Prestiges, new Seasons.PrestigeRecord(PrestigeLevel, level, TotalXp, now)];
        TotalXp = 0;
        Allocated = new();
        AcknowledgedLevel = 1;
        UpdatedAt = now;
        return PrestigeLevel;
    }

    /// <summary>Game progress reset: totals and allocations go, earlier workouts stop counting.</summary>
    public void Reset(DateTimeOffset now)
    {
        PrestigeLevel = 0;
        Prestiges = new();
        TotalXp = 0;
        TrainingProgress = new();
        Allocated = new();
        BonusPoints = 0;
        Gold = 0;
        Diamonds = 0;
        AcknowledgedLevel = 1;
        ResetAt = now;
        UpdatedAt = now;
    }
}

/// <summary>The frozen reward of one workout. Recomputed only when that day (or an earlier one) changes.</summary>
public class WorkoutReward
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid WorkoutId { get; private set; }
    public Guid UserId { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }
    /// <summary>False while pending review, after rejection or before a progress reset: earns nothing.</summary>
    public bool Counted { get; private set; }
    public string? HeldReason { get; private set; }
    public double Points { get; private set; }
    public double FatigueMultiplier { get; private set; }
    public double RecoveryMultiplier { get; private set; }
    public double StreakMultiplier { get; private set; } = 1;
    public double EffectMultiplier { get; private set; } = 1;
    public int BonusXp { get; private set; }
    public long XpBeforeCap { get; private set; }
    public long Xp { get; private set; }
    /// <summary>E1 — gold from this workout.</summary>
    public long Gold { get; private set; }
    public Dictionary<string, double> StatProgress { get; private set; } = new();
    public List<StatContribution> Contributions { get; private set; } = new();
    public List<RecordHit> Records { get; private set; } = new();
    public Dictionary<string, double> MuscleLoads { get; private set; } = new();
    public DateTimeOffset ComputedAt { get; private set; }

    private WorkoutReward() { }

    public static WorkoutReward Create(Guid workoutId, Guid userId) => new() { WorkoutId = workoutId, UserId = userId };

    public void Set(DateTimeOffset startedAt, bool counted, string? heldReason, RewardResult r, IReadOnlyList<RecordHit> records,
        IReadOnlyDictionary<string, double> muscleLoads, DateTimeOffset now)
    {
        StartedAt = startedAt;
        Counted = counted;
        HeldReason = heldReason;
        Points = r.Points;
        FatigueMultiplier = r.FatigueMultiplier;
        RecoveryMultiplier = r.RecoveryMultiplier;
        StreakMultiplier = r.StreakMultiplier;
        EffectMultiplier = r.EffectMultiplier;
        BonusXp = r.BonusXp;
        XpBeforeCap = r.XpBeforeCap;
        Xp = r.Xp;
        Gold = r.Gold;
        StatProgress = new Dictionary<string, double>(r.StatProgress);
        Contributions = r.Contributions.ToList();
        Records = records.ToList();
        MuscleLoads = new Dictionary<string, double>(muscleLoads);
        ComputedAt = now;
    }
}

/// <summary>An admin's manual change to a user's progression (spec §10), kept in the ledger.</summary>
public class ProgressAdjustment
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public long Xp { get; private set; }
    public Dictionary<string, double> StatProgress { get; private set; } = new();
    public int BonusPoints { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public string? Actor { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private ProgressAdjustment() { }

    public static ProgressAdjustment Create(Guid userId, long xp, IReadOnlyDictionary<string, double> stats, int bonusPoints,
        string reason, string? actor, DateTimeOffset now) => new()
    {
        UserId = userId, Xp = xp, StatProgress = new Dictionary<string, double>(stats), BonusPoints = bonusPoints,
        Reason = reason.Length > 200 ? reason[..200] : reason, Actor = actor, CreatedAt = now,
    };
}

/// <summary>One confirmed point distribution (history for the stat chart).</summary>
public class StatAllocation
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public Dictionary<string, int> Points { get; private set; } = new();
    public DateTimeOffset CreatedAt { get; private set; }

    private StatAllocation() { }

    public static StatAllocation Create(Guid userId, IReadOnlyDictionary<string, int> points, DateTimeOffset now) =>
        new() { UserId = userId, Points = new Dictionary<string, int>(points), CreatedAt = now };
}
