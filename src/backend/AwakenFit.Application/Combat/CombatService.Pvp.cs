using System.Text.Json;
using AwakenFit.Application.Common;
using AwakenFit.Application.Competition;
using AwakenFit.Domain;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Combat;
using AwakenFit.Domain.Economy;
using AwakenFit.Domain.Competition;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Notifications;
using AwakenFit.Domain.Progression;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Combat;

/// <summary>
/// D4 — PvP duels. The attacker's hunter fights a server-side snapshot of the defender with the same engine as gates and
/// bosses. To keep duels fair both sides fight on stats and equipment only (no skills, potions or regeneration), so being
/// online or having skills equipped does not decide the duel. Both Elo ratings change; the attacker is rewarded for the
/// first few wins of the day.
/// </summary>
public sealed partial class CombatService
{
    private const string RivalId = "w1-1";
    private const int PvpHistory = 15;
    private const int PvpCandidatePool = 200;

    public async Task<PvpOverviewDto> GetPvpAsync(CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var s = (await settings.GetCompetitionAsync(ct)).Pvp;
        var profile = await EnsurePvpAsync(me, s, ct);
        var level = (await progression.GetForUserAsync(me, ct)).Level;
        var day = Today();
        var today = await db.PvpMatches.AsNoTracking().Where(m => m.AttackerId == me && m.Day == day).ToListAsync(ct);

        // Suggestions: hunters near my rating who are strong enough for PvP. Players without a ladder entry count at the start rating.
        var balance = await settings.GetGameBalanceAsync(ct);
        var minXp = Leveling.TotalXpForLevel(s.MinLevel, balance.Leveling);
        var blocked = await db.UserBlocks.AsNoTracking().Where(b => b.BlockerId == me || b.BlockedId == me)
            .Select(b => b.BlockerId == me ? b.BlockedId : b.BlockerId).ToListAsync(ct);
        var pool = await (from p in db.UserProgress.AsNoTracking()
                          where p.TotalXp >= minXp && p.UserId != me && !blocked.Contains(p.UserId)
                          join v in db.PvpProfiles.AsNoTracking() on p.UserId equals v.UserId into vs
                          from v in vs.DefaultIfEmpty()
                          select new { p.UserId, Rating = v == null ? s.StartRating : v.Rating })
            .OrderBy(x => Math.Abs(x.Rating - profile.Rating)).Take(PvpCandidatePool).ToListAsync(ct);
        var attacked = today.GroupBy(m => m.DefenderId).ToDictionary(g => g.Key, g => g.Count());
        var picks = pool.Where(x => Math.Abs(x.Rating - profile.Rating) <= s.MatchRange && attacked.GetValueOrDefault(x.UserId) < s.SameOpponentPerDay)
            // The same day shows the same faces; tomorrow brings new ones.
            .OrderBy(x => Market.Roll($"pvp|{me}|{day:yyyy-MM-dd}|{x.UserId}")).Take(s.Suggestions).ToList();
        if (picks.Count < s.Suggestions)
            picks.AddRange(pool.Where(x => picks.All(p => p.UserId != x.UserId) && attacked.GetValueOrDefault(x.UserId) < s.SameOpponentPerDay)
                .Take(s.Suggestions - picks.Count));
        var history = await db.PvpMatches.AsNoTracking().Where(m => m.AttackerId == me || m.DefenderId == me).OrderByDescending(m => m.CreatedAt)
            .Take(PvpHistory).ToListAsync(ct);
        var cards = await social.CardsAsync(me, picks.Select(p => p.UserId).Concat(history.Select(h => h.AttackerId == me ? h.DefenderId : h.AttackerId)), ct);

        var suggestions = picks.Where(p => cards.ContainsKey(p.UserId))
            .Select(p => new PvpOpponentDto(cards[p.UserId], p.Rating, PvpTiers.For(p.Rating, s.Tiers), attacked.ContainsKey(p.UserId))).ToList();
        return new PvpOverviewDto(await PvpProfileDtoAsync(profile, today, level, s, ct), suggestions,
            history.Where(h => cards.ContainsKey(h.AttackerId == me ? h.DefenderId : h.AttackerId)).Select(h => MatchDto(h, me, cards)).ToList(),
            s.Tiers.OrderBy(t => t.MinRating).ToList(), s.WinReward);
    }

    public async Task<DuelResultDto> DuelAsync(DuelRequest r, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var opponent = r.UserId is { } id ? await users.GetAsync(id, ct)
            : !string.IsNullOrWhiteSpace(r.UserName) ? await users.FindByUserNameAsync(r.UserName, ct) : null;
        if (opponent is null) throw new NotFoundException("Hunter not found");
        if (opponent.Id == me) throw new DomainException("You cannot duel yourself", "PVP_SELF");
        if (await friendGraph.BlockedEitherWayAsync(me, opponent.Id, ct)) throw new NotFoundException("Hunter not found");
        return await Locked(me, () => DuelCoreAsync(me, opponent, ct), ct);
    }

    private async Task<DuelResultDto> DuelCoreAsync(Guid me, UserSummary opponent, CancellationToken ct)
    {
        var s = (await settings.GetCompetitionAsync(ct)).Pvp;
        var day = Today();
        var today = await db.PvpMatches.AsNoTracking().Where(m => m.AttackerId == me && m.Day == day).ToListAsync(ct);
        if (today.Count >= s.AttacksPerDay) throw new DomainException($"At most {s.AttacksPerDay} duels a day", "PVP_LIMIT");
        if (today.Count(m => m.DefenderId == opponent.Id) >= s.SameOpponentPerDay)
            throw new DomainException("You already fought this hunter today", "PVP_SAME_OPPONENT");

        var c = await LoadAsync(me, ct);
        if (c.Level < s.MinLevel) throw new DomainException($"PvP opens at level {s.MinLevel}", "PVP_LEVEL_LOW");
        var o = await LoadAsync(opponent.Id, ct);
        if (o.Level < s.MinLevel) throw new DomainException($"This hunter is below level {s.MinLevel}", "PVP_OPPONENT_LOW");

        var now = clock.UtcNow;
        // Stats and equipment only on both sides (see the class summary).
        var hero = Hero(c, false) with { Skills = [], HpRegen = 0, MpRegen = 0 };
        var rival = Hero(o, false) with { Key = "rival", Name = RivalId, Icon = "⚔️", Skills = [], HpRegen = 0, MpRegen = 0 };
        var seed = Random.Shared.Next(1, int.MaxValue);
        var result = CombatEngine.Run(hero, [[rival]], new PotionBag(0, 0, 0, 0), c.Balance.Rules, seed);
        var outcome = PvpTiers.Outcome(result.Won, result.HeroHp);

        var mine = await EnsurePvpAsync(me, s, ct);
        var theirs = await EnsurePvpAsync(opponent.Id, s, ct);
        var (before, theirBefore) = (mine.Rating, theirs.Rating);
        var (da, dd) = Elo.Deltas(mine.Rating, theirs.Rating, outcome, s.KFactor);
        mine.Record(outcome, da, s.MinRating, now);
        theirs.Record(Invert(outcome), dd, s.MinRating, now);
        var rewarded = outcome == DuelResult.Win && today.Count(m => m.Rewarded) < s.RewardedWinsPerDay;

        var heroUnit = Unit(hero, HeroId, HeroId, new LocalizedText("Avcı", "Hunter"), c.State.Rank, false);
        var rivalUnit = Unit(rival, RivalId, "rival", new LocalizedText(opponent.UserName), o.State.Rank, false);
        var name = new LocalizedText($"Düello: {opponent.UserName}", $"Duel: {opponent.UserName}");
        var replay = new Replay(name, "⚔️", heroUnit, [new List<UnitDto> { rivalUnit }], result.Log, 0, 0, rewarded ? s.WinReward : null, null, new());
        var battle = Battle.Create(me, BattleKinds.Pvp, opponent.Id.ToString("N"), seed, result.Won, result.Turns, c.Day, Calendar.IsoWeek(c.Day),
            JsonSerializer.Serialize(replay, Json), rewarded, now);
        db.Battles.Add(battle);
        var match = PvpMatch.Create(me, opponent.Id, battle.Id, outcome, before, theirBefore, mine.Rating - before, theirs.Rating - theirBefore, rewarded,
            day, now);
        db.PvpMatches.Add(match);
        if (rewarded) db.RewardGrants.Add(RewardGrant.Create(me, GrantKinds.Pvp, match.Id, "win", s.WinReward, c.Day, now));
        await db.SaveChangesAsync(ct);
        if (rewarded) await progression.RebuildAsync(me, now, ct);

        var key = outcome switch { DuelResult.Win => "pvp-defended-lost", DuelResult.Loss => "pvp-defended-won", _ => "pvp-defended-draw" };
        var delta = theirs.Rating - theirBefore;
        await notifier.NotifyAsync(opponent.Id, NotificationTypes.Pvp, key, new Dictionary<string, string>
        {
            ["user"] = user.UserName ?? "?", ["rating"] = theirs.Rating.ToString(), ["delta"] = delta >= 0 ? $"+{delta}" : delta.ToString(),
        }, "/pvp", $"pvp:{match.Id}", ct);

        var cards = await social.CardsAsync(me, [opponent.Id], ct);
        var level = (await progression.GetForUserAsync(me, ct)).Level;
        var todayAfter = await db.PvpMatches.AsNoTracking().Where(m => m.AttackerId == me && m.Day == day).ToListAsync(ct);
        return new DuelResultDto(ToDto(battle, replay), MatchDto(match, me, cards), await PvpProfileDtoAsync(mine, todayAfter, level, s, ct));
    }

    private static DuelResult Invert(DuelResult r) => r switch { DuelResult.Win => DuelResult.Loss, DuelResult.Loss => DuelResult.Win, _ => DuelResult.Draw };

    private DateOnly Today() => DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

    private async Task<PvpProfile> EnsurePvpAsync(Guid uid, PvpSettings s, CancellationToken ct)
    {
        var p = await db.PvpProfiles.FirstOrDefaultAsync(x => x.UserId == uid, ct);
        if (p is not null) return p;
        p = PvpProfile.Create(uid, s.StartRating, clock.UtcNow);
        db.PvpProfiles.Add(p);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.DiscardChanges();
            p = await db.PvpProfiles.FirstAsync(x => x.UserId == uid, ct);
        }
        return p;
    }

    private async Task<PvpProfileDto> PvpProfileDtoAsync(PvpProfile p, IReadOnlyList<PvpMatch> today, int level, PvpSettings s, CancellationToken ct)
    {
        var tier = PvpTiers.For(p.Rating, s.Tiers);
        var next = s.Tiers.Where(t => t.MinRating > p.Rating).OrderBy(t => t.MinRating).FirstOrDefault();
        int? rank = p.Played == 0 ? null
            : await db.PvpProfiles.CountAsync(x => x.Rating > p.Rating && x.Wins + x.Losses + x.Draws > 0, ct) + 1;
        return new PvpProfileDto(p.Rating, p.PeakRating, p.Wins, p.Losses, p.Draws, tier, next, Math.Max(0, s.AttacksPerDay - today.Count),
            Math.Max(0, s.RewardedWinsPerDay - today.Count(m => m.Rewarded)), s.MinLevel, level >= s.MinLevel, rank);
    }

    private static PvpMatchDto MatchDto(PvpMatch m, Guid me, IReadOnlyDictionary<Guid, AwakenFit.Application.Social.UserCardDto> cards)
    {
        var attacking = m.AttackerId == me;
        var other = attacking ? m.DefenderId : m.AttackerId;
        var result = attacking ? m.Result : Invert(m.Result);
        var delta = attacking ? m.AttackerDelta : m.DefenderDelta;
        var after = (attacking ? m.AttackerRatingBefore : m.DefenderRatingBefore) + delta;
        return new PvpMatchDto(m.Id, m.BattleId, attacking, cards[other], result, delta, after, attacking && m.Rewarded, m.CreatedAt);
    }
}
