using System.Security.Cryptography;
using System.Text;

namespace AwakenFit.Domain.Motivation;

/// <summary>Deterministic "random" numbers: the same user, day and purpose always give the same roll, so rebuilds agree.</summary>
public static class SeededRandom
{
    public static double Roll(Guid userId, string purpose, DateOnly day)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{userId:N}|{purpose}|{day:yyyy-MM-dd}"));
        return BitConverter.ToUInt64(bytes, 0) / (double)ulong.MaxValue;
    }

    /// <summary>Weighted pick of <paramref name="count"/> distinct items.</summary>
    public static List<T> Pick<T>(IReadOnlyList<(T Item, int Weight)> pool, int count, Guid userId, string purpose, DateOnly day)
    {
        var left = pool.Where(p => p.Weight > 0).ToList();
        var picked = new List<T>();
        for (var i = 0; i < count && left.Count > 0; i++)
        {
            var total = left.Sum(p => p.Weight);
            var target = Roll(userId, $"{purpose}#{i}", day) * total;
            var idx = 0;
            for (double acc = 0; idx < left.Count - 1; idx++)
            {
                acc += left[idx].Weight;
                if (target < acc) break;
            }
            picked.Add(left[idx].Item);
            left.RemoveAt(idx);
        }
        return picked;
    }
}

public sealed record StreakDay(DateOnly Day, int Length, bool Protected);

public sealed record StreakState(int Current, int Longest, IReadOnlyDictionary<DateOnly, int> LengthOn, IReadOnlyList<DateOnly> ProtectedDays)
{
    public static readonly StreakState Empty = new(0, 0, new Dictionary<DateOnly, int>(), []);
}

/// <summary>
/// Streak (spec §6): consecutive local days with a counted workout. A declared rest day neither breaks nor extends it.
/// A single missed day can be saved by WIL's streak protection chance (§4.1), rolled deterministically per day.
/// </summary>
public static class StreakCalculator
{
    public static StreakState Compute(IEnumerable<DateOnly> activeDays, IEnumerable<DateOnly> restDays, DateOnly today,
        Func<DateOnly, double> protectChance, Guid userId)
    {
        var active = activeDays.Where(d => d <= today).ToHashSet();
        var rest = restDays.ToHashSet();
        if (active.Count == 0) return StreakState.Empty;

        var lengths = new Dictionary<DateOnly, int>();
        var protectedDays = new List<DateOnly>();
        var longest = 0;
        var length = 0;
        var gapSaved = false;
        var first = active.Min();
        for (var d = first; d <= today; d = d.AddDays(1))
        {
            if (active.Contains(d))
            {
                length++;
                lengths[d] = length;
                longest = Math.Max(longest, length);
                gapSaved = false;
            }
            else if (rest.Contains(d))
            {
                // keeps the chain, adds nothing
            }
            else if (d == today)
            {
                // today is not over yet
            }
            else if (length > 0 && !gapSaved && SeededRandom.Roll(userId, "streak-protect", d) < protectChance(d))
            {
                protectedDays.Add(d);
                gapSaved = true; // two missed days in a row always break it
            }
            else
            {
                length = 0;
                gapSaved = false;
            }
        }
        return new StreakState(length, longest, lengths, protectedDays);
    }

    public static double XpMultiplier(int streakLength, StreakBalance b) =>
        1 + Math.Min(b.MaxXpBonus, Math.Max(0, streakLength - 1) * b.XpPerDay);
}

/// <summary>Daily login bonus: the calendar day grows on consecutive claims and restarts after a missed day.</summary>
public static class DailyBonusRules
{
    public static int NextCalendarDay(DateOnly? lastClaim, int lastCalendarDay, DateOnly today, int calendarLength)
    {
        if (lastClaim is { } last && last.AddDays(1) == today) return lastCalendarDay % calendarLength + 1;
        return 1;
    }
}

/// <summary>H10 — dynamic difficulty: a new user never gets 100 push-ups.</summary>
public static class DynamicDifficulty
{
    /// <summary>Moves the user's factor after a finished day, from the share of daily quests they completed and their RPE (I7).</summary>
    public static double Next(double current, double completionRate, double? averageRpe, DifficultyBalance b)
    {
        var next = current;
        if (completionRate >= b.RaiseAt && !(averageRpe > b.HighRpe)) next += b.StepUp;
        else if (completionRate < b.LowerBelow || averageRpe > b.HighRpe + 0.75) next -= b.StepDown;
        return Math.Round(Math.Clamp(next, b.Min, b.Max), 3);
    }

    public static double Target(QuestSpec q, int level, double difficulty, double periodFactor = 1)
    {
        var raw = q.BaseTarget * (1 + q.TargetPerLevel * Math.Max(0, level - 1)) * difficulty * periodFactor;
        var clamped = Math.Clamp(raw, q.MinTarget, q.MaxTarget);
        return clamped >= 10 ? Math.Round(clamped / 5) * 5 : Math.Max(1, Math.Round(clamped));
    }
}

/// <summary>A2 — did the finished day earn a Penalty Dungeon?</summary>
public static class PenaltyRules
{
    public static bool Triggers(PenaltyRule rule, int dailyQuests, int completed, bool hadWorkout, bool restDay)
    {
        if (restDay) return false;
        return rule switch
        {
            PenaltyRule.NoWorkout => !hadWorkout,
            PenaltyRule.NotAllCompleted => dailyQuests > 0 && completed < dailyQuests,
            _ => dailyQuests > 0 && completed == 0,
        };
    }

    public static double TargetMinutes(int level, PenaltyBalance b) =>
        Math.Round(b.BaseMinutes * (1 + b.MinutesPerLevel * Math.Max(0, level - 1)) / 5) * 5;
}

public enum EffectKind { Buff, Debuff }

/// <summary>J3 — a temporary status effect with its modifiers.</summary>
public sealed record StatusEffect(string Key, EffectKind Kind, double XpMultiplier, double StatMultiplier, double DamageMultiplier,
    DateTimeOffset? ExpiresAt);

public static class StatusEffects
{
    public const string Rested = "rested";
    public const string Tired = "tired";
    public const string Exhausted = "exhausted";
    public const string Penalty = "penalty";
    public const string StreakFire = "streak-fire";

    /// <summary>Effects from the sleep entry of a local day (J3: "Rested: +5% XP").</summary>
    public static StatusEffect? FromSleep(double? hours, DateTimeOffset dayEnd, EffectBalance b) => hours switch
    {
        null => null,
        var h when h >= b.RestedSleepHours => new StatusEffect(Rested, EffectKind.Buff, 1 + b.RestedXpBonus, 1, 1, dayEnd),
        var h when h < b.TiredSleepHours => new StatusEffect(Tired, EffectKind.Debuff, 1 - b.TiredXpPenalty, 1, 1, dayEnd),
        _ => null,
    };

    public static StatusEffect? FromFatigue(IReadOnlyDictionary<string, double> fatigue, EffectBalance b)
    {
        var loaded = fatigue.Values.Where(v => v >= 5).ToList();
        if (loaded.Count == 0 || loaded.Average() < b.ExhaustedFatigue) return null;
        return new StatusEffect(Exhausted, EffectKind.Debuff, 1, 1, 1 - b.ExhaustedDamagePenalty, null);
    }

    public static StatusEffect Penalized(DateTimeOffset expiresAt, PenaltyBalance b) =>
        new(Penalty, EffectKind.Debuff, 1, b.StatMultiplier, 1, expiresAt);

    public static StatusEffect? FromStreak(int streak, EffectBalance e, StreakBalance s) =>
        streak >= e.StreakFireDays ? new StatusEffect(StreakFire, EffectKind.Buff, StreakCalculator.XpMultiplier(streak, s), 1, 1, null) : null;

    public static double XpMultiplier(IEnumerable<StatusEffect> effects) =>
        effects.Where(e => e.Key != StreakFire).Aggregate(1.0, (m, e) => m * e.XpMultiplier);

    public static double StatMultiplier(IEnumerable<StatusEffect> effects) => effects.Aggregate(1.0, (m, e) => m * e.StatMultiplier);
}

/// <summary>F5 — personal goals and the daily helper quest the System makes for them.</summary>
public static class GoalRules
{
    public static double HelperTarget(QuestMetric metric, double target, double progress, DateOnly today, DateOnly deadline)
    {
        var daysLeft = Math.Max(1, deadline.DayNumber - today.DayNumber + 1);
        if (QuestMetrics.IsBestMetric(metric))
        {
            // Practice towards a best: repeat the movement (sets of the exercise / some distance).
            return metric == QuestMetric.BestDistanceKm ? Math.Max(1, Math.Round(target * 0.5, 1)) : 3;
        }
        var remaining = Math.Max(0, target - progress);
        return Math.Max(1, Math.Ceiling(remaining / daysLeft));
    }

    public static QuestMetric HelperMetric(QuestMetric metric) => metric switch
    {
        QuestMetric.BestSetReps or QuestMetric.BestWeightKg => QuestMetric.Sets,
        QuestMetric.BestDistanceKm => QuestMetric.DistanceKm,
        _ => metric,
    };
}
