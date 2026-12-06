namespace AwakenFit.Domain.Progression;

/// <summary>What the rest of the user's history says about this workout's moment.</summary>
public sealed record RewardContext(
    IReadOnlyDictionary<string, double> FatigueBefore,
    long XpEarnedEarlierToday,
    bool AfterRestDay,
    int RecordsBroken)
{
    /// <summary>Spec §6 — consecutive-day XP multiplier.</summary>
    public double StreakMultiplier { get; init; } = 1;
    /// <summary>J3 — product of active buffs/debuffs that touch XP.</summary>
    public double EffectMultiplier { get; init; } = 1;
    /// <summary>I12 — dawn / night hunter bonus.</summary>
    public int TimeOfDayXp { get; init; }
    public double TimeOfDayWil { get; init; }
    /// <summary>Spec §4.1 — keeping a streak feeds WIL (first workout of a streak day).</summary>
    public double StreakWil { get; init; }
}

/// <summary>Stat progress credited to one source (exercise / sport / routine).</summary>
public sealed record StatContribution(string Kind, Guid? SourceId, string Stat, double Amount);

public sealed record RewardResult(
    double Points,
    double FatigueMultiplier,
    double RecoveryMultiplier,
    int BonusXp,
    long XpBeforeCap,
    long Xp,
    IReadOnlyDictionary<string, double> StatProgress,
    IReadOnlyList<StatContribution> Contributions)
{
    public double StreakMultiplier { get; init; } = 1;
    public double EffectMultiplier { get; init; } = 1;
    /// <summary>E1 — gold earned by training: final XP × GoldPerXp.</summary>
    public long Gold { get; init; }
}

/// <summary>
/// §4.3 / §4.4 — XP and stat progress of one workout:
/// <code>
/// xp     = points × XpPerPoint × fatigue × recovery × streak × effects + warm-up/cool-down XP + records × RecordXp
///          + dawn/night XP, then daily cap
/// stats  = points × ProgressPerPoint × fatigue × weight (+ routine INT/FLX), scaled down with the daily cap
/// </code>
/// </summary>
public static class RewardCalculator
{
    public const string SourceRoutine = "routine";
    public const string SourceTimeOfDay = "time-of-day";
    public const string SourceStreak = "streak";

    public static RewardResult Calculate(TrainingLoadResult load, bool warmupDone, bool cooldownDone, RewardContext ctx, GameBalance b)
    {
        var fatigue = FatigueModel.Multiplier(load.MuscleLoads, ctx.FatigueBefore, b.Fatigue);
        var recovery = ctx.AfterRestDay ? b.Bonuses.RecoveryMultiplier : 1;
        var bonusXp = (warmupDone ? b.Bonuses.WarmupXp : 0) + (cooldownDone ? b.Bonuses.CooldownXp : 0)
                      + Math.Min(ctx.RecordsBroken, b.Bonuses.MaxRecordBonusesPerWorkout) * b.Bonuses.PersonalRecordXp
                      + ctx.TimeOfDayXp;

        var xpBeforeCap = (long)Math.Round(load.Points * b.Leveling.XpPerPoint * fatigue * recovery * ctx.StreakMultiplier * ctx.EffectMultiplier) + bonusXp;
        var room = Math.Max(0, b.Leveling.DailyXpCap - ctx.XpEarnedEarlierToday);
        var xp = Math.Min(xpBeforeCap, room);
        var scale = xpBeforeCap == 0 ? 1 : (double)xp / xpBeforeCap;

        var contributions = new List<StatContribution>();
        foreach (var source in load.Sources)
            foreach (var (stat, weight) in source.Weights)
                contributions.Add(new StatContribution(source.Kind, source.SourceId, stat,
                    source.Points * b.StatGrowth.ProgressPerPoint * fatigue * weight * scale));

        // B8: warm-up feeds INT (planning, spec §4.1), cool-down feeds FLX.
        if (warmupDone) contributions.Add(new StatContribution(SourceRoutine, null, "INT", b.Bonuses.RoutineStatProgress * scale));
        if (cooldownDone) contributions.Add(new StatContribution(SourceRoutine, null, "FLX", b.Bonuses.RoutineStatProgress * scale));
        // I12 / spec §4.1: early-morning (and late-night) training feeds WIL.
        if (ctx.TimeOfDayWil > 0) contributions.Add(new StatContribution(SourceTimeOfDay, null, "WIL", ctx.TimeOfDayWil * scale));
        if (ctx.StreakWil > 0) contributions.Add(new StatContribution(SourceStreak, null, "WIL", ctx.StreakWil));

        contributions = contributions.Where(c => c.Amount > 0)
            .Select(c => c with { Amount = Math.Round(c.Amount, 4) }).ToList();
        var stats = contributions.GroupBy(c => c.Stat).ToDictionary(g => g.Key, g => Math.Round(g.Sum(c => c.Amount), 4));
        return new RewardResult(load.Points, fatigue, recovery, bonusXp, xpBeforeCap, xp, stats, contributions)
        {
            StreakMultiplier = ctx.StreakMultiplier,
            EffectMultiplier = ctx.EffectMultiplier,
            Gold = (long)Math.Round(xp * b.Bonuses.GoldPerXp),
        };
    }
}
