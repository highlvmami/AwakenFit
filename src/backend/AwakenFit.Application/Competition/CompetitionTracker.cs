using System.Globalization;
using AwakenFit.Application.Common;
using AwakenFit.Application.Notifications;
using AwakenFit.Application.Progression;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Social;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Competition;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Notifications;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Competition;

/// <summary>Keeps the Stage 10 scores in step with the progression ledger.</summary>
public interface ICompetitionTracker
{
    /// <summary>
    /// Called after a user's workouts changed (logged, edited, deleted, restored, reviewed): guild contribution and weekly
    /// quests (D2), raid damage (D5), world boss damage (J7), challenge scores (D7) and training partners (H5).
    /// </summary>
    Task RefreshAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Background job: announces world bosses, closes what ran out of time and hands out the rewards.</summary>
    Task<int> RunDueAsync(CancellationToken ct = default);

    /// <summary>Recomputes a running raid from its guild's ledger and settles it when it is over.</summary>
    Task TrackRaidAsync(Guid raidId, CancellationToken ct = default);

    /// <summary>D7 — both sides' scores from their counted workouts inside the challenge window (not saved).</summary>
    Task ScoreAsync(Challenge challenge, CancellationToken ct = default);
}

public sealed class CompetitionTracker(
    IAppDbContext db,
    IClock clock,
    ISystemSettingsService settings,
    IProgressionService progression,
    IFriendGraph graph,
    IUserDirectory users,
    INotifier notifier,
    IRealtime realtime,
    Seasons.ISeasonTracker seasons) : ICompetitionTracker
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public async Task RefreshAsync(Guid userId, CancellationToken ct = default)
    {
        var s = await settings.GetCompetitionAsync(ct);
        var now = clock.UtcNow;
        var rebuild = new HashSet<Guid>();
        await GuildAsync(userId, s, now, rebuild, ct);
        await WorldBossesAsync(userId, s, now, rebuild, ct);
        await ChallengesAsync(userId, s, now, rebuild, ct);
        await PartnerAsync(userId, s, now, rebuild, ct);
        await RebuildAsync(rebuild, now, ct);
        // Stage 12 — event quests (F1) follow the same ledger.
        await seasons.RefreshAsync(userId, ct);
    }

    public async Task TrackRaidAsync(Guid raidId, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var raid = await db.GuildRaids.FirstOrDefaultAsync(r => r.Id == raidId, ct);
        if (raid is null || raid.Status != BossFightStatus.Active) return;
        var guild = await db.Guilds.FirstOrDefaultAsync(g => g.Id == raid.GuildId, ct);
        if (guild is null) return;
        var members = await db.GuildMembers.Where(m => m.GuildId == guild.Id).ToListAsync(ct);
        var rebuild = new HashSet<Guid>();
        await TrackRaidAsync(guild, raid, members, now, rebuild, ct);
        await RebuildAsync(rebuild, now, ct);
    }

    public async Task<int> RunDueAsync(CancellationToken ct = default)
    {
        var s = await settings.GetCompetitionAsync(ct);
        var now = clock.UtcNow;
        var rebuild = new HashSet<Guid>();
        var done = 0;

        // D5 — raids whose time ran out.
        foreach (var id in await db.GuildRaids.Where(r => r.Status == BossFightStatus.Active && r.EndsAt <= now).Select(r => r.Id).ToListAsync(ct))
        {
            var raid = await db.GuildRaids.FirstAsync(r => r.Id == id, ct);
            var guild = await db.Guilds.FirstOrDefaultAsync(g => g.Id == raid.GuildId, ct);
            if (guild is null)
            {
                raid.Expire(now);
                await db.SaveChangesAsync(ct);
                continue;
            }
            var members = await db.GuildMembers.Where(m => m.GuildId == guild.Id).ToListAsync(ct);
            await TrackRaidAsync(guild, raid, members, now, rebuild, ct);
            done++;
        }

        // J7 — announce bosses that just started; close the ones out of time; settle the closed ones.
        var bosses = await db.WorldBosses.Where(b => (b.Status == BossFightStatus.Active && (b.AnnouncedAt == null || b.EndsAt <= now))
            || (b.Status != BossFightStatus.Active && !b.Settled)).ToListAsync(ct);
        foreach (var boss in bosses)
        {
            if (boss.Status == BossFightStatus.Active && boss.AnnouncedAt is null && boss.StartsAt <= now && boss.EndsAt > now)
            {
                boss.MarkAnnounced(now);
                await db.SaveChangesAsync(ct);
                await AnnounceAsync(boss, ct);
                done++;
            }
            if (boss.Status == BossFightStatus.Active && boss.EndsAt <= now)
            {
                var total = await db.WorldBossContributions.Where(c => c.BossId == boss.Id).SumAsync(c => c.Damage, ct);
                boss.Track(total, now);
                await db.SaveChangesAsync(ct);
                await BroadcastAsync(boss, ct);
            }
            if (boss.Status != BossFightStatus.Active && !boss.Settled)
            {
                await SettleWorldBossAsync(boss, s, now, rebuild, ct);
                done++;
            }
        }

        // D7 — unanswered challenges expire; finished ones are scored and paid.
        foreach (var c in await db.Challenges.Where(c => c.Status == ChallengeStatus.Pending).ToListAsync(ct))
            if (c.ExpireIfStale(now, s.Challenge.ExpireHours)) done++;
        await db.SaveChangesAsync(ct);
        foreach (var c in await db.Challenges.Where(c => c.Status == ChallengeStatus.Active && c.EndsAt <= now).ToListAsync(ct))
        {
            await ScoreAsync(c, ct);
            if (c.FinishIfDue(now))
            {
                await db.SaveChangesAsync(ct);
                await SettleChallengeAsync(c, s, now, rebuild, ct);
                done++;
            }
        }

        // Halı saha tags nobody answered.
        foreach (var t in await db.WorkoutTags.Where(t => t.Status == TagStatus.Pending).ToListAsync(ct))
            if (t.ExpireIfStale(now, s.Team.ExpireDays)) done++;
        await db.SaveChangesAsync(ct);

        await RebuildAsync(rebuild, now, ct);
        done += await seasons.RunDueAsync(ct);
        return done;
    }

    // ================================================================================================ guild (D2, D5)

    private async Task GuildAsync(Guid userId, CompetitionSettings s, DateTimeOffset now, HashSet<Guid> rebuild, CancellationToken ct)
    {
        var member = await db.GuildMembers.FirstOrDefaultAsync(m => m.UserId == userId, ct);
        if (member is null) return;
        var guild = await db.Guilds.FirstOrDefaultAsync(g => g.Id == member.GuildId, ct);
        if (guild is null) return;
        var members = await db.GuildMembers.Where(m => m.GuildId == guild.Id).ToListAsync(ct);

        var mine = await CompetitionLedger.RowsAsync(db, [userId], member.JoinedAt, null, member.JoinedAt, ct);
        member.SetContribution(mine.Sum(r => r.Xp));
        guild.SetTotal(members.Sum(m => m.ContributedXp));
        await db.SaveChangesAsync(ct);

        var raid = await db.GuildRaids.FirstOrDefaultAsync(r => r.GuildId == guild.Id && r.Status == BossFightStatus.Active, ct);
        if (raid is not null) await TrackRaidAsync(guild, raid, members, now, rebuild, ct);
        await GuildQuestsAsync(guild, members, s, now, rebuild, ct);
    }

    private async Task TrackRaidAsync(Guild guild, GuildRaid raid, List<GuildMember> members, DateTimeOffset now, HashSet<Guid> rebuild,
        CancellationToken ct)
    {
        var ids = members.Select(m => m.UserId).ToList();
        var rows = await CompetitionLedger.RowsAsync(db, ids, raid.StartsAt, raid.EndsAt, raid.StartsAt, ct);
        var joined = members.ToDictionary(m => m.UserId, m => m.JoinedAt);
        var byUser = rows.Where(r => r.StartedAt >= joined[r.UserId]).GroupBy(r => r.UserId).ToDictionary(g => g.Key, g => g.ToList());
        var contributions = await db.RaidContributions.Where(c => c.RaidId == raid.Id).ToListAsync(ct);
        foreach (var uid in ids)
        {
            var c = contributions.FirstOrDefault(x => x.UserId == uid);
            var list = byUser.GetValueOrDefault(uid) ?? [];
            if (c is null)
            {
                if (list.Count == 0) continue;
                c = RaidContribution.Create(raid.Id, uid);
                db.RaidContributions.Add(c);
                contributions.Add(c);
            }
            // Members who left keep the damage they dealt; current members follow their ledger.
            c.Set(list.Sum(r => RaidRules.DamageOf(r.Xp, raid.DamagePerXp)), list.Count, now);
        }
        var before = (raid.Damage, raid.Status);
        var finished = raid.Track(contributions.Sum(c => c.Damage), now);
        await db.SaveChangesAsync(ct);
        if (before != (raid.Damage, raid.Status))
            await realtime.ToUsersAsync(ids, Social.RealtimeEvents.Raid,
                new { guildId = guild.Id, raidId = raid.Id, hp = raid.Hp, maxHp = raid.MaxHp, damage = raid.Damage, status = raid.Status.ToString() }, ct);
        if (finished) await SettleRaidAsync(guild, raid, members, contributions, now, rebuild, ct);
    }

    private async Task SettleRaidAsync(Guild guild, GuildRaid raid, List<GuildMember> members, List<RaidContribution> contributions, DateTimeOffset now,
        HashSet<Guid> rebuild, CancellationToken ct)
    {
        var s = await settings.GetCompetitionAsync(ct);
        var current = members.Select(m => m.UserId).ToHashSet();
        var damages = contributions.Select(c => c.Damage).ToList();
        var paid = new List<RaidContribution>();
        if (raid.Status == BossFightStatus.Defeated)
        {
            foreach (var c in contributions.Where(c => c.Damage > 0 && current.Contains(c.UserId)))
            {
                var scale = RaidRules.Scale(c.Damage, damages, s.Raid.MinRewardScale, s.Raid.MaxRewardScale);
                if (scale <= 0) continue;
                db.RewardGrants.Add(RewardGrant.Create(c.UserId, GrantKinds.Raid, raid.Id, "raid", raid.Reward.Scale(scale), CompetitionLedger.Day(now), now));
                paid.Add(c);
            }
            if (!await TrySaveAsync(ct)) return;
            foreach (var c in paid) rebuild.Add(c.UserId);
        }
        var names = await users.GetManyAsync(current, ct);
        foreach (var uid in current)
        {
            var lang = names.GetValueOrDefault(uid)?.Language;
            var dmg = contributions.FirstOrDefault(c => c.UserId == uid)?.Damage ?? 0;
            var args = new Dictionary<string, string> { ["boss"] = Text(raid.Name, lang), ["damage"] = dmg.ToString("N0", Inv), ["guild"] = guild.Name };
            if (raid.Status == BossFightStatus.Defeated)
            {
                if (paid.Any(p => p.UserId == uid))
                    await notifier.NotifyAsync(uid, NotificationTypes.Raid, "raid-won", args, "/guild", $"raid-end:{raid.Id}", ct);
            }
            else await notifier.NotifyAsync(uid, NotificationTypes.Raid, "raid-lost", args, "/guild", $"raid-end:{raid.Id}", ct);
        }
    }

    private async Task GuildQuestsAsync(Guild guild, List<GuildMember> members, CompetitionSettings s, DateTimeOffset now, HashSet<Guid> rebuild,
        CancellationToken ct)
    {
        if (s.Guild.Quests.Count == 0) return;
        var (week, start) = CompetitionLedger.Week(now);
        var rows = await CompetitionLedger.GuildWeekAsync(db, members, start, ct);
        if (rows.Count == 0) return;
        var keys = s.Guild.Quests.Select(q => $"{q.Key}|{week}").ToList();
        var ids = members.Select(m => m.UserId).ToList();
        var have = (await db.RewardGrants.AsNoTracking()
                .Where(g => g.Kind == GrantKinds.GuildQuest && g.SourceId == guild.Id && keys.Contains(g.Key) && ids.Contains(g.UserId))
                .Select(g => new { g.UserId, g.Key }).ToListAsync(ct))
            .Select(x => (x.UserId, x.Key)).ToHashSet();
        var contributors = rows.Select(r => r.UserId).ToHashSet();
        var earned = new List<(Guid User, GuildQuestSpec Spec)>();
        foreach (var q in s.Guild.Quests)
        {
            var progress = rows.Sum(r => CompetitionLedger.Value(q.Metric, r));
            if (progress < GuildRules.QuestTarget(q, members.Count)) continue;
            var key = $"{q.Key}|{week}";
            foreach (var uid in contributors.Where(u => !have.Contains((u, key))))
            {
                db.RewardGrants.Add(RewardGrant.Create(uid, GrantKinds.GuildQuest, guild.Id, key, q.Reward, CompetitionLedger.Day(now), now));
                earned.Add((uid, q));
            }
        }
        if (earned.Count == 0 || !await TrySaveAsync(ct)) return;
        var names = await users.GetManyAsync(earned.Select(e => e.User), ct);
        foreach (var (uid, q) in earned)
        {
            rebuild.Add(uid);
            await notifier.NotifyAsync(uid, NotificationTypes.Guild, "guild-quest",
                new Dictionary<string, string> { ["guild"] = guild.Name, ["quest"] = Text(q.Name, names.GetValueOrDefault(uid)?.Language) }, "/guild",
                $"guild-quest:{guild.Id}:{q.Key}:{week}", ct);
        }
    }

    // ================================================================================================ world boss (J7)

    private async Task WorldBossesAsync(Guid userId, CompetitionSettings s, DateTimeOffset now, HashSet<Guid> rebuild, CancellationToken ct)
    {
        var bosses = await db.WorldBosses.Where(b => b.Status == BossFightStatus.Active && b.StartsAt <= now).ToListAsync(ct);
        foreach (var boss in bosses)
        {
            var rows = await CompetitionLedger.RowsAsync(db, [userId], boss.StartsAt, boss.EndsAt, boss.StartsAt, ct);
            var c = await db.WorldBossContributions.FirstOrDefaultAsync(x => x.BossId == boss.Id && x.UserId == userId, ct);
            if (c is null && rows.Count > 0)
            {
                c = WorldBossContribution.Create(boss.Id, userId);
                db.WorldBossContributions.Add(c);
            }
            c?.Set(rows.Sum(r => RaidRules.DamageOf(r.Xp, boss.DamagePerXp)), rows.Count, now);
            await db.SaveChangesAsync(ct);
            var total = await db.WorldBossContributions.Where(x => x.BossId == boss.Id).SumAsync(x => x.Damage, ct);
            var before = boss.Damage;
            var finished = boss.Track(total, now);
            await db.SaveChangesAsync(ct);
            if (finished || before != boss.Damage) await BroadcastAsync(boss, ct);
            if (finished) await SettleWorldBossAsync(boss, s, now, rebuild, ct);
        }
    }

    private Task BroadcastAsync(WorldBoss boss, CancellationToken ct) => realtime.ToAllAsync(Social.RealtimeEvents.WorldBoss,
        new { id = boss.Id, hp = boss.Hp, maxHp = boss.MaxHp, damage = boss.Damage, status = boss.Status.ToString() }, ct);

    private async Task AnnounceAsync(WorldBoss boss, CancellationToken ct)
    {
        foreach (var u in await users.ListActiveAsync(ct))
            await notifier.NotifyAsync(u.Id, NotificationTypes.WorldBoss, NotificationTypes.WorldBoss, new Dictionary<string, string>
            {
                ["boss"] = Text(boss.Name, u.Language), ["until"] = boss.EndsAt.ToString("dd.MM HH:mm", Inv) + " UTC",
            }, "/world-boss", $"world-boss:{boss.Id}", ct);
    }

    private async Task SettleWorldBossAsync(WorldBoss boss, CompetitionSettings s, DateTimeOffset now, HashSet<Guid> rebuild, CancellationToken ct)
    {
        if (boss.Settled || boss.Status == BossFightStatus.Active) return;
        var rows = await db.WorldBossContributions.AsNoTracking().Where(c => c.BossId == boss.Id && c.Damage > 0).ToListAsync(ct);
        var top = RaidRules.Top(rows.Select(r => (r.UserId, r.Damage, r.UpdatedAt)), s.WorldBoss.TopCount).ToHashSet();
        var won = boss.Status == BossFightStatus.Defeated;
        var day = CompetitionLedger.Day(now);
        var have = (await db.RewardGrants.AsNoTracking().Where(g => g.Kind == GrantKinds.WorldBoss && g.SourceId == boss.Id)
            .Select(g => new { g.UserId, g.Key }).ToListAsync(ct)).Select(x => (x.UserId, x.Key)).ToHashSet();
        void Grant(Guid uid, string key, Reward r)
        {
            if (!have.Contains((uid, key))) db.RewardGrants.Add(RewardGrant.Create(uid, GrantKinds.WorldBoss, boss.Id, key, r, day, now));
        }
        foreach (var r in rows)
        {
            Grant(r.UserId, "participation", s.WorldBoss.ParticipationReward);
            if (top.Contains(r.UserId)) Grant(r.UserId, "top", s.WorldBoss.TopReward);
            if (won) Grant(r.UserId, "victory", s.WorldBoss.VictoryReward);
        }
        boss.MarkSettled();
        if (!await TrySaveAsync(ct)) return;
        var names = await users.GetManyAsync(rows.Select(r => r.UserId), ct);
        foreach (var r in rows)
        {
            rebuild.Add(r.UserId);
            await notifier.NotifyAsync(r.UserId, NotificationTypes.WorldBoss, won ? "world-boss-won" : "world-boss-ended", new Dictionary<string, string>
            {
                ["boss"] = Text(boss.Name, names.GetValueOrDefault(r.UserId)?.Language), ["damage"] = r.Damage.ToString("N0", Inv),
            }, "/world-boss", $"world-boss-end:{boss.Id}", ct);
        }
    }

    // ================================================================================================ challenges (D7)

    private async Task ChallengesAsync(Guid userId, CompetitionSettings s, DateTimeOffset now, HashSet<Guid> rebuild, CancellationToken ct)
    {
        var list = await db.Challenges.Where(c => c.Status == ChallengeStatus.Active && (c.ChallengerId == userId || c.OpponentId == userId))
            .ToListAsync(ct);
        foreach (var c in list)
        {
            var before = (c.ChallengerScore, c.OpponentScore);
            await ScoreAsync(c, ct);
            var finished = c.FinishIfDue(now);
            await db.SaveChangesAsync(ct);
            if (before != (c.ChallengerScore, c.OpponentScore) || finished)
                await realtime.ToUsersAsync([c.ChallengerId, c.OpponentId], Social.RealtimeEvents.Challenge,
                    new { id = c.Id, challengerScore = c.ChallengerScore, opponentScore = c.OpponentScore, status = c.Status.ToString() }, ct);
            if (finished) await SettleChallengeAsync(c, s, now, rebuild, ct);
        }
    }

    /// <summary>Both sides' scores from their counted workouts inside the challenge window.</summary>
    public async Task ScoreAsync(Challenge c, CancellationToken ct = default)
    {
        if (c.StartsAt is not { } start || c.EndsAt is not { } end) return;
        var rows = await CompetitionLedger.RowsAsync(db, [c.ChallengerId, c.OpponentId], start, end, start, ct);
        var reps = c.Metric == ChallengeMetric.ExerciseReps && c.ExerciseId is { } ex
            ? await CompetitionLedger.RepsAsync(db, rows.Select(r => r.WorkoutId).ToList(), ex, ct)
            : null;
        double Score(Guid u) => rows.Where(r => r.UserId == u).Sum(r => CompetitionLedger.Value(c.Metric, r, reps));
        c.SetScores(Score(c.ChallengerId), Score(c.OpponentId));
    }

    private async Task SettleChallengeAsync(Challenge c, CompetitionSettings s, DateTimeOffset now, HashSet<Guid> rebuild, CancellationToken ct)
    {
        var day = CompetitionLedger.Day(now);
        var paid = new List<Guid>();
        void Grant(Guid uid, string key, Reward r)
        {
            db.RewardGrants.Add(RewardGrant.Create(uid, GrantKinds.Challenge, c.Id, key, r, day, now));
            paid.Add(uid);
        }
        if (c.WinnerId is { } winner)
        {
            Grant(winner, "win", s.Challenge.WinReward);
            var loser = c.Other(winner);
            if (c.ScoreOf(loser) > 0) Grant(loser, "lose", s.Challenge.LoserReward);
        }
        else if (c.ChallengerScore > 0)
        {
            Grant(c.ChallengerId, "tie", s.Challenge.TieReward);
            Grant(c.OpponentId, "tie", s.Challenge.TieReward);
        }
        if (!await TrySaveAsync(ct)) return;
        foreach (var u in paid) rebuild.Add(u);
        var names = await users.GetManyAsync([c.ChallengerId, c.OpponentId], ct);
        foreach (var me in new[] { c.ChallengerId, c.OpponentId })
        {
            var other = c.Other(me);
            var key = c.WinnerId is null ? "challenge-tie" : c.WinnerId == me ? "challenge-won" : "challenge-lost";
            await notifier.NotifyAsync(me, NotificationTypes.Challenge, key, new Dictionary<string, string>
            {
                ["user"] = names.GetValueOrDefault(other)?.UserName ?? "?", ["mine"] = Num(c.ScoreOf(me)), ["theirs"] = Num(c.ScoreOf(other)),
            }, "/challenges", $"challenge-end:{c.Id}", ct);
        }
    }

    // ================================================================================================ partners (H5)

    private async Task PartnerAsync(Guid userId, CompetitionSettings s, DateTimeOffset now, HashSet<Guid> rebuild, CancellationToken ct)
    {
        var p = s.Partner;
        if (p.MaxBonusesPerDay <= 0) return;
        var since = now.AddDays(-2);
        var mine = (await CompetitionLedger.RowsAsync(db, [userId], since, null, since, ct)).Where(r => r.TaggedFrom is null).ToList();
        if (mine.Count == 0) return;
        var friends = await graph.FriendIdsAsync(userId, ct);
        if (friends.Count == 0) return;
        var window = since.AddDays(-1);
        var theirs = (await CompetitionLedger.RowsAsync(db, friends, window, null, window, ct)).Where(r => r.TaggedFrom is null).ToList();
        if (theirs.Count == 0) return;

        var people = friends.Append(userId).ToList();
        var grants = await db.RewardGrants.AsNoTracking().Where(g => g.Kind == GrantKinds.Partner && people.Contains(g.UserId) && g.GrantedAt >= window)
            .Select(g => new { g.UserId, g.SourceId, g.Key, g.Day }).ToListAsync(ct);
        var have = grants.Select(g => (g.UserId, g.SourceId, g.Key)).ToHashSet();
        var perDay = grants.GroupBy(g => (g.UserId, g.Day)).ToDictionary(g => g.Key, g => g.Count());
        var pairs = new List<(Guid Friend, Guid MyWorkout, Guid TheirWorkout)>();

        foreach (var m in mine)
        foreach (var t in theirs)
        {
            if (!PartnerRules.Together(m.StartedAt, m.DurationSeconds, t.StartedAt, t.DurationSeconds, p)) continue;
            var day = CompetitionLedger.Day(m.StartedAt);
            var mineKey = (userId, (Guid?)m.WorkoutId, t.WorkoutId.ToString("N"));
            var theirKey = (t.UserId, (Guid?)t.WorkoutId, m.WorkoutId.ToString("N"));
            if (have.Contains(mineKey) || have.Contains(theirKey)) continue;
            if (perDay.GetValueOrDefault((userId, day)) >= p.MaxBonusesPerDay || perDay.GetValueOrDefault((t.UserId, day)) >= p.MaxBonusesPerDay) continue;
            db.RewardGrants.Add(RewardGrant.Create(userId, GrantKinds.Partner, m.WorkoutId, t.WorkoutId.ToString("N"), p.Reward, day, now));
            db.RewardGrants.Add(RewardGrant.Create(t.UserId, GrantKinds.Partner, t.WorkoutId, m.WorkoutId.ToString("N"), p.Reward, day, now));
            have.Add(mineKey);
            have.Add(theirKey);
            perDay[(userId, day)] = perDay.GetValueOrDefault((userId, day)) + 1;
            perDay[(t.UserId, day)] = perDay.GetValueOrDefault((t.UserId, day)) + 1;
            pairs.Add((t.UserId, m.WorkoutId, t.WorkoutId));
        }
        if (pairs.Count == 0 || !await TrySaveAsync(ct)) return;
        var names = await users.GetManyAsync(pairs.Select(x => x.Friend).Append(userId), ct);
        foreach (var (friend, mw, tw) in pairs)
        {
            rebuild.Add(userId);
            rebuild.Add(friend);
            await notifier.NotifyAsync(userId, NotificationTypes.Partner, new Dictionary<string, string> { ["user"] = names.GetValueOrDefault(friend)?.UserName ?? "?" },
                "/history", $"partner:{mw}:{tw}", ct);
            await notifier.NotifyAsync(friend, NotificationTypes.Partner, new Dictionary<string, string> { ["user"] = names.GetValueOrDefault(userId)?.UserName ?? "?" },
                "/history", $"partner:{tw}:{mw}", ct);
        }
    }

    // ================================================================================================ helpers

    private async Task RebuildAsync(IEnumerable<Guid> ids, DateTimeOffset now, CancellationToken ct)
    {
        foreach (var id in ids.ToList()) await progression.RebuildAsync(id, now, ct);
    }

    /// <summary>Grants are unique per user and source: a parallel request that paid first wins, ours is dropped.</summary>
    private async Task<bool> TrySaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            db.DiscardChanges();
            return false;
        }
    }

    private static string Text(LocalizedText t, string? lang) => lang == "en" ? t.En ?? t.Tr : t.Tr;

    private static string Num(double v) => Math.Round(v, 1).ToString("0.#", Inv);
}
