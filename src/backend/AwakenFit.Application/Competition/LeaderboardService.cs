using AwakenFit.Application.Common;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Social;
using AwakenFit.Domain;
using AwakenFit.Domain.Competition;
using AwakenFit.Domain.Profiles;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Competition;

public interface ILeaderboardService
{
    Task<LeaderboardDto> GetAsync(LeaderboardQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<GuildBoardRowDto>> GuildsAsync(CancellationToken ct = default);
    Task<LeagueOptionsDto> LeaguesAsync(CancellationToken ct = default);
    Task<AffiliationDto> SetAffiliationAsync(AffiliationRequest request, CancellationToken ct = default);
}

/// <summary>
/// D3 leaderboards (weekly / monthly / all time; friends, guild, everyone; XP, km, push-ups, PvP) and L6 school and city
/// leagues. Values come from counted workouts only, so entries held for anti-cheat review (B7) never reach a board.
/// </summary>
public sealed class LeaderboardService(
    IAppDbContext db,
    ICurrentUser user,
    IClock clock,
    ISystemSettingsService settings,
    IFriendGraph graph,
    ISocialService social,
    IGuildService guilds) : ILeaderboardService
{
    public async Task<LeaderboardDto> GetAsync(LeaderboardQuery q, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var s = await settings.GetCompetitionAsync(ct);
        var now = clock.UtcNow;
        (DateTimeOffset? From, DateTimeOffset? To) window = q.Category == LeaderboardCategory.Pvp ? (null, null) : Leaderboards.Window(q.Period, now);
        var (from, to) = window;

        // Who is on this board.
        IReadOnlyCollection<Guid>? scope = null;
        Guid? leagueId = null;
        string? leagueName = null;
        var friends = await graph.FriendIdsAsync(me, ct);
        switch (q.Scope)
        {
            case LeaderboardScope.Friends:
                scope = friends.Append(me).ToList();
                break;
            case LeaderboardScope.Guild:
                var guildId = await db.GuildMembers.AsNoTracking().Where(m => m.UserId == me).Select(m => (Guid?)m.GuildId).FirstOrDefaultAsync(ct);
                scope = guildId is { } gid
                    ? await db.GuildMembers.AsNoTracking().Where(m => m.GuildId == gid).Select(m => m.UserId).ToListAsync(ct)
                    : [me];
                break;
            case LeaderboardScope.School:
            case LeaderboardScope.City:
                var kind = q.Scope == LeaderboardScope.School ? LeagueKind.School : LeagueKind.City;
                var mine = await db.UserAffiliations.AsNoTracking().FirstOrDefaultAsync(a => a.UserId == me, ct);
                leagueId = q.LeagueId ?? (kind == LeagueKind.School ? mine?.SchoolId : mine?.CityId);
                if (leagueId is { } lid)
                {
                    var league = await db.Leagues.AsNoTracking().FirstOrDefaultAsync(l => l.Id == lid && l.Kind == kind, ct)
                        ?? throw new NotFoundException("League not found");
                    leagueName = league.Name;
                    scope = kind == LeagueKind.School
                        ? await db.UserAffiliations.AsNoTracking().Where(a => a.SchoolId == lid).Select(a => a.UserId).ToListAsync(ct)
                        : await db.UserAffiliations.AsNoTracking().Where(a => a.CityId == lid).Select(a => a.UserId).ToListAsync(ct);
                }
                else scope = [];
                break;
        }

        var values = await ValuesAsync(q.Category, scope, from, to, s, ct);

        // Privacy: outside friends-only boards, private profiles are left out (except the viewer and their friends).
        if (q.Scope is not (LeaderboardScope.Friends or LeaderboardScope.Guild) && values.Count > 0)
        {
            var ids = values.Keys.ToList();
            var hidden = (await db.UserProfiles.AsNoTracking().Where(p => ids.Contains(p.UserId) && p.Visibility == ProfileVisibility.Private)
                .Select(p => p.UserId).ToListAsync(ct)).Where(id => id != me && !friends.Contains(id)).ToHashSet();
            foreach (var h in hidden) values.Remove(h);
        }
        // Blocked either way: not shown to each other.
        var blocked = await db.UserBlocks.AsNoTracking().Where(b => b.BlockerId == me || b.BlockedId == me)
            .Select(b => b.BlockerId == me ? b.BlockedId : b.BlockerId).ToListAsync(ct);
        foreach (var b in blocked) values.Remove(b);

        var ranked = Leaderboards.Rank(values.Select(kv => (kv.Key, kv.Value)));
        var top = ranked.Take(s.Leaderboard.Size).ToList();
        var mineRow = ranked.FirstOrDefault(r => r.UserId == me);
        var cards = await social.CardsAsync(me, top.Select(r => r.UserId).Append(me), ct);
        var ratings = q.Category == LeaderboardCategory.Pvp ? values : null;
        LeaderboardRowDto Row((Guid UserId, double Value, int Rank) r) =>
            new(r.Rank, cards[r.UserId], Math.Round(r.Value, 2), ratings is null ? null : PvpTiers.For((int)r.Value, s.Pvp.Tiers).Key);
        return new LeaderboardDto(q.Category, q.Period, q.Scope, leagueId, leagueName, from, to,
            top.Where(r => cards.ContainsKey(r.UserId)).Select(Row).ToList(),
            mineRow.UserId == me && cards.ContainsKey(me) ? Row(mineRow) : null, ranked.Count);
    }

    /// <summary>The board's value per user, from counted workouts (or ratings) in the window.</summary>
    private async Task<Dictionary<Guid, double>> ValuesAsync(LeaderboardCategory category, IReadOnlyCollection<Guid>? scope, DateTimeOffset? from,
        DateTimeOffset? to, CompetitionSettings s, CancellationToken ct)
    {
        var ids = scope?.Distinct().ToList();
        if (ids is { Count: 0 }) return new();
        switch (category)
        {
            case LeaderboardCategory.Pvp:
            {
                var q = db.PvpProfiles.AsNoTracking().Where(p => p.Wins + p.Losses + p.Draws > 0);
                if (ids is not null) q = q.Where(p => ids.Contains(p.UserId));
                return await q.ToDictionaryAsync(p => p.UserId, p => (double)p.Rating, ct);
            }
            case LeaderboardCategory.Xp:
            {
                var q = db.WorkoutRewards.AsNoTracking().Where(r => r.Counted);
                if (ids is not null) q = q.Where(r => ids.Contains(r.UserId));
                if (from is { } f) q = q.Where(r => r.StartedAt >= f);
                if (to is { } t) q = q.Where(r => r.StartedAt < t);
                return await q.GroupBy(r => r.UserId).Select(g => new { g.Key, Xp = g.Sum(r => r.Xp) })
                    .ToDictionaryAsync(x => x.Key, x => (double)x.Xp, ct);
            }
            case LeaderboardCategory.DistanceKm:
            {
                var q = from r in db.WorkoutRewards.AsNoTracking()
                        join w in db.Workouts.AsNoTracking() on r.WorkoutId equals w.Id
                        where r.Counted && w.DeletedAt == null && w.DistanceMeters != null
                        select new { r.UserId, w.StartedAt, Meters = w.DistanceMeters!.Value };
                if (ids is not null) q = q.Where(x => ids.Contains(x.UserId));
                if (from is { } f) q = q.Where(x => x.StartedAt >= f);
                if (to is { } t) q = q.Where(x => x.StartedAt < t);
                return await q.GroupBy(x => x.UserId).Select(g => new { g.Key, Meters = g.Sum(x => x.Meters) })
                    .ToDictionaryAsync(x => x.Key, x => Math.Round(x.Meters / 1000, 2), ct);
            }
            case LeaderboardCategory.PushUps:
            {
                var exerciseId = await db.Exercises.AsNoTracking().Where(e => e.Key == s.Leaderboard.PushUpExerciseKey).Select(e => (Guid?)e.Id)
                    .FirstOrDefaultAsync(ct);
                if (exerciseId is not { } ex) return new();
                var counted = db.WorkoutRewards.AsNoTracking().Where(r => r.Counted).Select(r => r.WorkoutId);
                var q = from w in db.Workouts.AsNoTracking()
                        where w.DeletedAt == null && counted.Contains(w.Id)
                        from e in w.Exercises
                        where e.ExerciseId == ex
                        from set in e.Sets
                        where !set.IsWarmup
                        select new { w.UserId, w.StartedAt, Reps = set.Reps ?? 0 };
                if (ids is not null) q = q.Where(x => ids.Contains(x.UserId));
                if (from is { } f) q = q.Where(x => x.StartedAt >= f);
                if (to is { } t) q = q.Where(x => x.StartedAt < t);
                return await q.GroupBy(x => x.UserId).Select(g => new { g.Key, Reps = g.Sum(x => x.Reps) })
                    .ToDictionaryAsync(x => x.Key, x => (double)x.Reps, ct);
            }
            default:
                return new();
        }
    }

    public async Task<IReadOnlyList<GuildBoardRowDto>> GuildsAsync(CancellationToken ct = default)
    {
        user.RequireUserId();
        var s = await settings.GetCompetitionAsync(ct);
        var top = await db.Guilds.AsNoTracking().Where(g => g.TotalXp > 0).OrderByDescending(g => g.TotalXp).ThenBy(g => g.CreatedAt)
            .Take(s.Leaderboard.Size).ToListAsync(ct);
        var list = new List<GuildBoardRowDto>();
        for (var i = 0; i < top.Count; i++)
        {
            var rank = i > 0 && top[i].TotalXp == top[i - 1].TotalXp ? list[i - 1].Rank : i + 1;
            list.Add(new GuildBoardRowDto(rank, await guilds.SummaryAsync(top[i], ct)));
        }
        return list;
    }

    public async Task<LeagueOptionsDto> LeaguesAsync(CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var all = await db.Leagues.AsNoTracking().Where(l => l.IsActive).OrderBy(l => l.Name).ToListAsync(ct);
        return new LeagueOptionsDto(all.Where(l => l.Kind == LeagueKind.School).Select(ToDto).ToList(),
            all.Where(l => l.Kind == LeagueKind.City).Select(ToDto).ToList(), await AffiliationAsync(me, ct));
    }

    public async Task<AffiliationDto> SetAffiliationAsync(AffiliationRequest r, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        async Task Check(Guid? id, LeagueKind kind)
        {
            if (id is { } x && !await db.Leagues.AnyAsync(l => l.Id == x && l.Kind == kind && l.IsActive, ct))
                throw new DomainException(kind == LeagueKind.School ? "Unknown school" : "Unknown city", "LEAGUE_INVALID");
        }
        await Check(r.SchoolId, LeagueKind.School);
        await Check(r.CityId, LeagueKind.City);
        var a = await db.UserAffiliations.FirstOrDefaultAsync(x => x.UserId == me, ct);
        if (a is null)
        {
            a = UserAffiliation.Create(me, clock.UtcNow);
            db.UserAffiliations.Add(a);
        }
        a.Set(r.SchoolId, r.CityId, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        return await AffiliationAsync(me, ct);
    }

    private async Task<AffiliationDto> AffiliationAsync(Guid me, CancellationToken ct)
    {
        var a = await db.UserAffiliations.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == me, ct);
        if (a is null) return new AffiliationDto(null, null);
        var ids = new[] { a.SchoolId, a.CityId }.Where(x => x is not null).Select(x => x!.Value).ToList();
        var rows = await db.Leagues.AsNoTracking().Where(l => ids.Contains(l.Id)).ToDictionaryAsync(l => l.Id, ct);
        return new AffiliationDto(a.SchoolId is { } sid && rows.TryGetValue(sid, out var school) ? ToDto(school) : null,
            a.CityId is { } cid && rows.TryGetValue(cid, out var city) ? ToDto(city) : null);
    }

    public static LeagueDto ToDto(League l) => new(l.Id, l.Kind, l.Name, l.CityId, l.IsActive);
}
