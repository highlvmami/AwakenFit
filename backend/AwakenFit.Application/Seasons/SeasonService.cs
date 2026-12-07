using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Application.Competition;
using AwakenFit.Application.Progression;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Social;
using AwakenFit.Domain;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Competition;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Progression;
using AwakenFit.Domain.Seasons;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Seasons;

public interface ISeasonService
{
    /// <summary>The running season and its pass, past seasons with unclaimed rewards, events and prestige.</summary>
    Task<SeasonsOverviewDto> OverviewAsync(CancellationToken ct = default);
    /// <summary>E4 — takes every reward reached on the season's pass (free; nothing is sold).</summary>
    Task<ClaimResultDto> ClaimAsync(Guid seasonId, CancellationToken ct = default);
    Task<SeasonEventDto> EventAsync(string key, CancellationToken ct = default);
    /// <summary>F1 — workout XP inside the event's window.</summary>
    Task<EventLeaderboardDto> EventLeaderboardAsync(string key, CancellationToken ct = default);
    Task<PrestigeDto> PrestigeInfoAsync(CancellationToken ct = default);
    /// <summary>J5 — resets the level for a permanent bonus, a frame and a title.</summary>
    Task<PrestigeDto> PrestigeAsync(CancellationToken ct = default);
    /// <summary>F1 — event keys the user took part in (completed at least one quest); unlocks event cosmetics.</summary>
    Task<IReadOnlySet<string>> ParticipatedAsync(Guid userId, CancellationToken ct = default);
}

public sealed class SeasonService(
    IAppDbContext db,
    ICurrentUser user,
    IClock clock,
    ISystemSettingsService settings,
    IProgressionService progression,
    ISocialService social) : ISeasonService
{
    public const int RecentEventDays = 7;
    public const int UpcomingEventDays = 30;
    public const int BoardSize = 100;

    public async Task<SeasonsOverviewDto> OverviewAsync(CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var now = clock.UtcNow;
        var s = await settings.GetSeasonsAsync(ct);
        var current = await db.Seasons.AsNoTracking().Where(x => x.StartsAt <= now && x.EndsAt > now).OrderBy(x => x.EndsAt).FirstOrDefaultAsync(ct);
        var graceStart = now.AddDays(-s.Pass.ClaimGraceDays);
        var ended = await db.Seasons.AsNoTracking().Where(x => x.EndsAt <= now && x.EndsAt > graceStart).OrderByDescending(x => x.EndsAt).ToListAsync(ct);
        var unclaimed = new List<SeasonProgressDto>();
        foreach (var e in ended)
        {
            var p = await ProgressAsync(me, e, s, ct);
            if (p.Claimable.Count > 0) unclaimed.Add(p);
        }

        var from = now.AddDays(-RecentEventDays);
        var until = now.AddDays(UpcomingEventDays);
        var events = await db.SeasonEvents.AsNoTracking().Where(e => e.EndsAt > from && e.StartsAt < until).OrderBy(e => e.StartsAt).ToListAsync(ct);
        var participated = await ParticipatedAsync(me, ct);
        var eventDtos = new List<SeasonEventDto>();
        foreach (var e in events) eventDtos.Add(await SeasonEventDtoAsync(me, e, participated, now, ct));

        return new SeasonsOverviewDto(current is null ? null : await ProgressAsync(me, current, s, ct), unclaimed, eventDtos, await PrestigeInfoAsync(ct));
    }

    private async Task<SeasonProgressDto> ProgressAsync(Guid me, Season season, SeasonSettings s, CancellationToken ct)
    {
        var xp = await SeasonMath.SeasonXpAsync(db, me, season, ct);
        var claimed = (await db.RewardGrants.AsNoTracking().Where(g => g.UserId == me && g.Kind == GrantKinds.SeasonPass && g.SourceId == season.Id)
            .Select(g => g.Key).ToListAsync(ct)).ToHashSet();
        var (tier, repeats, into) = SeasonRules.Progress(xp, season.XpPerTier, season.Tiers.Count);
        var claimUntil = season.EndsAt.AddDays(s.Pass.ClaimGraceDays);
        var claimable = clock.UtcNow < claimUntil ? SeasonRules.Claimable(xp, season, s.Pass.MaxRepeats, claimed) : [];
        return new SeasonProgressDto(SeasonDto.From(season), xp, tier, repeats, into, claimed.OrderBy(k => k).ToList(), claimable, claimUntil, s.Pass.MaxRepeats);
    }

    public async Task<ClaimResultDto> ClaimAsync(Guid seasonId, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var s = await settings.GetSeasonsAsync(ct);
        var season = await db.Seasons.AsNoTracking().FirstOrDefaultAsync(x => x.Id == seasonId, ct) ?? throw new NotFoundException("Season not found");
        var now = clock.UtcNow;
        if (now < season.StartsAt) throw new DomainException("This season has not started", "SEASON_NOT_STARTED");
        var progress = await ProgressAsync(me, season, s, ct);
        if (progress.Claimable.Count == 0) throw new DomainException("Nothing to claim", "SEASON_NOTHING_TO_CLAIM");

        var day = DateOnly.FromDateTime(now.UtcDateTime);
        var total = new Reward();
        foreach (var key in progress.Claimable)
        {
            var reward = key.StartsWith("tier-", StringComparison.Ordinal)
                ? season.Tiers.First(t => SeasonRules.TierKey(t.Tier) == key).Reward
                : season.RepeatReward!;
            db.RewardGrants.Add(RewardGrant.Create(me, GrantKinds.SeasonPass, season.Id, key, reward, day, now));
            total = Sum(total, reward);
        }
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.DiscardChanges();
            throw new ConflictException("SEASON_CLAIM_RACE", "These rewards were just claimed");
        }
        await progression.RebuildAsync(me, now, ct);
        return new ClaimResultDto(progress.Claimable, total, await ProgressAsync(me, season, s, ct));
    }

    private static Reward Sum(Reward a, Reward b) => a with
    {
        Xp = a.Xp + b.Xp, Gold = a.Gold + b.Gold, Diamonds = a.Diamonds + b.Diamonds, BonusPoints = a.BonusPoints + b.BonusPoints,
        Stats = StatMap.Add(a.Stats, b.Stats),
        Items = a.Items.Concat(b.Items).GroupBy(kv => kv.Key).ToDictionary(g => g.Key, g => g.Sum(kv => kv.Value)),
    };

    public async Task<SeasonEventDto> EventAsync(string key, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var e = await db.SeasonEvents.AsNoTracking().FirstOrDefaultAsync(x => x.Key == key, ct) ?? throw new NotFoundException("Event not found");
        return await SeasonEventDtoAsync(me, e, await ParticipatedAsync(me, ct), clock.UtcNow, ct);
    }

    private async Task<SeasonEventDto> SeasonEventDtoAsync(Guid me, SeasonEvent e, IReadOnlySet<string> participated, DateTimeOffset now, CancellationToken ct)
    {
        var status = SeasonMath.Status(e, now);
        var quests = status == SeasonEventStatus.Upcoming
            ? e.Quests.Select(q => new EventQuestProgressDto(q.Key, q.Name, q.Icon, q.Metric, q.Target, 0, false, q.Reward)).ToList()
            : await SeasonMath.QuestsAsync(db, me, e, ct);
        return new SeasonEventDto(e.Id, e.Key, e.SeasonId, e.Name, e.Description, e.Icon, e.Color, e.StartsAt, e.EndsAt, e.XpMultiplier, status, quests,
            participated.Contains(e.Key));
    }

    public async Task<EventLeaderboardDto> EventLeaderboardAsync(string key, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var e = await db.SeasonEvents.AsNoTracking().FirstOrDefaultAsync(x => x.Key == key, ct) ?? throw new NotFoundException("Event not found");
        var values = await db.WorkoutRewards.AsNoTracking().Where(r => r.Counted && r.StartedAt >= e.StartsAt && r.StartedAt < e.EndsAt)
            .GroupBy(r => r.UserId).Select(g => new { g.Key, Xp = g.Sum(r => r.Xp) }).ToListAsync(ct);
        var blocked = await db.UserBlocks.AsNoTracking().Where(b => b.BlockerId == me || b.BlockedId == me)
            .Select(b => b.BlockerId == me ? b.BlockedId : b.BlockerId).ToListAsync(ct);
        var ranked = Leaderboards.Rank(values.Where(v => !blocked.Contains(v.Key)).Select(v => (v.Key, (double)v.Xp)));
        var top = ranked.Take(BoardSize).ToList();
        var mine = ranked.FirstOrDefault(r => r.UserId == me);
        var cards = await social.CardsAsync(me, top.Select(r => r.UserId).Append(me), ct);
        return new EventLeaderboardDto(e.Key, top.Where(r => cards.ContainsKey(r.UserId)).Select(r => new LeaderboardRowDto(r.Rank, cards[r.UserId], r.Value, null)).ToList(),
            mine.UserId == me && cards.ContainsKey(me) ? new LeaderboardRowDto(mine.Rank, cards[me], mine.Value, null) : null, ranked.Count);
    }

    public Task<IReadOnlySet<string>> ParticipatedAsync(Guid userId, CancellationToken ct = default) => SeasonMath.ParticipatedAsync(db, userId, ct);

    // ================================================================================================ J5 prestige

    public async Task<PrestigeDto> PrestigeInfoAsync(CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var s = (await settings.GetSeasonsAsync(ct)).Prestige;
        var balance = await settings.GetGameBalanceAsync(ct);
        var dto = await progression.GetForUserAsync(me, ct);
        var p = await db.UserProgress.AsNoTracking().FirstAsync(x => x.UserId == me, ct);
        var required = Required(s, balance);
        return new PrestigeDto(p.PrestigeLevel, dto.Level, required, s.MaxPrestige, dto.Level >= required && p.PrestigeLevel < s.MaxPrestige,
            Math.Round(p.PrestigeLevel * s.XpBonusPerPrestige, 4), Math.Round((p.PrestigeLevel + 1) * s.XpBonusPerPrestige, 4), s.Reward, p.LifetimeXp,
            p.Prestiges);
    }

    public async Task<PrestigeDto> PrestigeAsync(CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var s = (await settings.GetSeasonsAsync(ct)).Prestige;
        var balance = await settings.GetGameBalanceAsync(ct);
        await progression.GetForUserAsync(me, ct); // totals up to date
        var p = await db.UserProgress.FirstAsync(x => x.UserId == me, ct);
        var now = clock.UtcNow;
        var level = p.Prestige(Required(s, balance), s.MaxPrestige, balance.Leveling, now);
        db.RewardGrants.Add(RewardGrant.Create(me, GrantKinds.Prestige, null, $"prestige-{level}", s.Reward, DateOnly.FromDateTime(now.UtcDateTime), now));
        await db.SaveChangesAsync(ct);
        await progression.RebuildAsync(me, now, ct);
        return await PrestigeInfoAsync(ct);
    }

    private static int Required(PrestigeSettings s, GameBalance b) => s.RequiredLevel > 0 ? s.RequiredLevel : b.Leveling.MaxLevel;
}

public interface IAdminSeasonService
{
    Task<IReadOnlyList<SeasonDto>> SeasonsAsync(CancellationToken ct = default);
    Task<SeasonDto> SaveSeasonAsync(Guid? id, SaveSeasonRequest request, CancellationToken ct = default);
    Task DeleteSeasonAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<SeasonEvent>> EventsAsync(CancellationToken ct = default);
    Task<SeasonEvent> SaveEventAsync(Guid? id, SaveEventRequest request, CancellationToken ct = default);
    Task DeleteEventAsync(Guid id, CancellationToken ct = default);
}

/// <summary>Admin → Sezonlar: seasons with their pass, events with their quests. A started season or event cannot be deleted.</summary>
public sealed class AdminSeasonService(IAppDbContext db, IClock clock, IAuditService audit) : IAdminSeasonService
{
    public async Task<IReadOnlyList<SeasonDto>> SeasonsAsync(CancellationToken ct = default) =>
        (await db.Seasons.AsNoTracking().OrderByDescending(s => s.StartsAt).ToListAsync(ct)).Select(SeasonDto.From).ToList();

    public async Task<SeasonDto> SaveSeasonAsync(Guid? id, SaveSeasonRequest r, CancellationToken ct = default)
    {
        Season season;
        object? before = null;
        if (id is { } existing)
        {
            season = await db.Seasons.FirstOrDefaultAsync(s => s.Id == existing, ct) ?? throw new NotFoundException("Season not found");
            if (season.Key != r.Key) throw new DomainException("The key of a season cannot change", "SEASON_INVALID");
            before = SeasonDto.From(season);
        }
        else
        {
            if (await db.Seasons.AnyAsync(s => s.Key == r.Key, ct)) throw new DomainException("This key is taken", "SEASON_KEY_TAKEN");
            season = Season.Create(r.Key, clock.UtcNow);
            db.Seasons.Add(season);
        }
        season.Update(r.Name, r.Description ?? new LocalizedText(""), r.Icon, r.Color, r.StartsAt, r.EndsAt, r.XpPerTier, r.Tiers ?? [], r.RepeatReward);
        if (await db.Seasons.AnyAsync(s => s.Id != season.Id && s.StartsAt < season.EndsAt && s.EndsAt > season.StartsAt, ct))
            throw new DomainException("Seasons cannot overlap", "SEASON_OVERLAP");
        audit.Record(id is null ? AuditActions.SeasonCreated : AuditActions.SeasonUpdated, nameof(Season), season.Id.ToString(), before, SeasonDto.From(season));
        await db.SaveChangesAsync(ct);
        return SeasonDto.From(season);
    }

    public async Task DeleteSeasonAsync(Guid id, CancellationToken ct = default)
    {
        var season = await db.Seasons.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new NotFoundException("Season not found");
        if (season.StartsAt <= clock.UtcNow) throw new DomainException("A season that has started cannot be deleted", "SEASON_STARTED");
        audit.Record(AuditActions.SeasonDeleted, nameof(Season), id.ToString(), SeasonDto.From(season), null);
        db.Seasons.Remove(season);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<SeasonEvent>> EventsAsync(CancellationToken ct = default) =>
        await db.SeasonEvents.AsNoTracking().OrderByDescending(e => e.StartsAt).ToListAsync(ct);

    public async Task<SeasonEvent> SaveEventAsync(Guid? id, SaveEventRequest r, CancellationToken ct = default)
    {
        SeasonEvent e;
        object? before = null;
        if (id is { } existing)
        {
            e = await db.SeasonEvents.FirstOrDefaultAsync(x => x.Id == existing, ct) ?? throw new NotFoundException("Event not found");
            if (e.Key != r.Key) throw new DomainException("The key of an event cannot change", "EVENT_INVALID");
            before = new { e.Name, e.StartsAt, e.EndsAt, e.XpMultiplier, quests = e.Quests.Count };
        }
        else
        {
            if (await db.SeasonEvents.AnyAsync(x => x.Key == r.Key, ct)) throw new DomainException("This key is taken", "EVENT_KEY_TAKEN");
            e = SeasonEvent.Create(r.Key, clock.UtcNow);
            db.SeasonEvents.Add(e);
        }
        if (r.SeasonId is { } sid && !await db.Seasons.AnyAsync(s => s.Id == sid, ct)) throw new DomainException("Unknown season", "EVENT_INVALID");
        e.Update(r.SeasonId, r.Name, r.Description ?? new LocalizedText(""), r.Icon, r.Color, r.StartsAt, r.EndsAt, r.XpMultiplier, r.Quests ?? []);
        audit.Record(id is null ? AuditActions.EventCreated : AuditActions.EventUpdated, nameof(SeasonEvent), e.Id.ToString(), before,
            new { e.Name, e.StartsAt, e.EndsAt, e.XpMultiplier, quests = e.Quests.Count });
        await db.SaveChangesAsync(ct);
        return e;
    }

    public async Task DeleteEventAsync(Guid id, CancellationToken ct = default)
    {
        var e = await db.SeasonEvents.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Event not found");
        if (e.StartsAt <= clock.UtcNow) throw new DomainException("An event that has started cannot be deleted", "EVENT_STARTED");
        audit.Record(AuditActions.EventDeleted, nameof(SeasonEvent), id.ToString(), new { e.Key, e.Name }, null);
        db.SeasonEvents.Remove(e);
        await db.SaveChangesAsync(ct);
    }
}
