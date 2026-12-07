using AwakenFit.Application.Common;
using AwakenFit.Domain.Competition;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Competition;

/// <summary>One counted workout as the competition features see it.</summary>
public sealed record LedgerRow(Guid UserId, Guid WorkoutId, Guid SportId, DateTimeOffset StartedAt, DateTimeOffset CreatedAt, int DurationSeconds,
    double? DistanceMeters, long Xp, Guid? TaggedFrom);

/// <summary>
/// Stage 10 reads everything from the progression ledger: only counted rewards (not pending review, not rejected, not before
/// a progress reset) and only workouts that still exist. Windows check both when a workout happened and when it was logged,
/// so an old session logged late cannot be dropped into a running raid, challenge or boss fight.
/// </summary>
public static class CompetitionLedger
{
    public static async Task<List<LedgerRow>> RowsAsync(IAppDbContext db, IReadOnlyCollection<Guid>? users, DateTimeOffset? from, DateTimeOffset? to,
        DateTimeOffset? loggedFrom, CancellationToken ct)
    {
        var q = from r in db.WorkoutRewards.AsNoTracking()
                join w in db.Workouts.AsNoTracking() on r.WorkoutId equals w.Id
                where r.Counted && w.DeletedAt == null
                select new { r, w };
        if (users is not null)
        {
            var ids = users.Distinct().ToList();
            if (ids.Count == 0) return [];
            q = q.Where(x => ids.Contains(x.r.UserId));
        }
        if (from is { } f) q = q.Where(x => x.w.StartedAt >= f);
        if (to is { } t) q = q.Where(x => x.w.StartedAt < t);
        if (loggedFrom is { } l) q = q.Where(x => x.w.CreatedAt >= l);
        var rows = await q.Select(x => new
        {
            x.r.UserId, WorkoutId = x.w.Id, x.w.SportId, x.w.StartedAt, x.w.CreatedAt, x.w.DurationSeconds, x.w.DistanceMeters, x.r.Xp,
            x.w.TaggedFromWorkoutId,
        }).ToListAsync(ct);
        return rows.Select(x => new LedgerRow(x.UserId, x.WorkoutId, x.SportId, x.StartedAt, x.CreatedAt, x.DurationSeconds, x.DistanceMeters, x.Xp,
            x.TaggedFromWorkoutId)).ToList();
    }

    /// <summary>Working-set reps of one exercise in each of the given workouts.</summary>
    public static async Task<Dictionary<Guid, int>> RepsAsync(IAppDbContext db, IReadOnlyCollection<Guid> workoutIds, Guid exerciseId, CancellationToken ct)
    {
        if (workoutIds.Count == 0) return new();
        var ids = workoutIds.Distinct().ToList();
        var rows = await (from w in db.Workouts.AsNoTracking()
                          where ids.Contains(w.Id)
                          from e in w.Exercises
                          where e.ExerciseId == exerciseId
                          from s in e.Sets
                          where !s.IsWarmup
                          select new { w.Id, Reps = s.Reps ?? 0 }).ToListAsync(ct);
        return rows.GroupBy(r => r.Id).ToDictionary(g => g.Key, g => g.Sum(r => r.Reps));
    }

    public static double Value(ChallengeMetric metric, LedgerRow r, IReadOnlyDictionary<Guid, int>? reps) => metric switch
    {
        ChallengeMetric.Xp => r.Xp,
        ChallengeMetric.Workouts => 1,
        ChallengeMetric.Minutes => r.DurationSeconds / 60.0,
        ChallengeMetric.DistanceKm => (r.DistanceMeters ?? 0) / 1000.0,
        ChallengeMetric.ExerciseReps => reps is not null && reps.TryGetValue(r.WorkoutId, out var n) ? n : 0,
        _ => 0,
    };

    public static double Value(GuildQuestMetric metric, LedgerRow r) => metric switch
    {
        GuildQuestMetric.Workouts => 1,
        GuildQuestMetric.Minutes => r.DurationSeconds / 60.0,
        GuildQuestMetric.Xp => r.Xp,
        GuildQuestMetric.DistanceKm => (r.DistanceMeters ?? 0) / 1000.0,
        _ => 0,
    };

    /// <summary>The current UTC week: its key (yyyy-Www) and Monday 00:00.</summary>
    public static (string Key, DateTimeOffset Start) Week(DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var start = AwakenFit.Domain.Combat.Calendar.WeekStart(today);
        return (AwakenFit.Domain.Combat.Calendar.IsoWeek(today), new DateTimeOffset(start.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));
    }

    public static DateOnly Day(DateTimeOffset now) => DateOnly.FromDateTime(now.UtcDateTime);

    /// <summary>This week's counted workouts of the guild's members, each counted only from the moment they joined.</summary>
    public static async Task<List<LedgerRow>> GuildWeekAsync(IAppDbContext db, IReadOnlyList<GuildMember> members, DateTimeOffset weekStart,
        CancellationToken ct)
    {
        var rows = await RowsAsync(db, members.Select(m => m.UserId).ToList(), weekStart, null, weekStart, ct);
        var joined = members.ToDictionary(m => m.UserId, m => m.JoinedAt);
        return rows.Where(r => joined.TryGetValue(r.UserId, out var j) && r.StartedAt >= j && r.CreatedAt >= j).ToList();
    }
}
