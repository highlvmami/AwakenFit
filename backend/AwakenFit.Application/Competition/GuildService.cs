using AwakenFit.Application.Chat;
using AwakenFit.Application.Common;
using AwakenFit.Application.Notifications;
using AwakenFit.Application.Progression;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Social;
using AwakenFit.Domain;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Competition;
using AwakenFit.Domain.Economy;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Notifications;
using AwakenFit.Domain.Social;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Competition;

public interface IGuildService
{
    Task<MyGuildDto> MineAsync(CancellationToken ct = default);
    Task<IReadOnlyList<GuildSummaryDto>> SearchAsync(string? query, CancellationToken ct = default);
    Task<GuildDetailDto> GetAsync(Guid guildId, CancellationToken ct = default);
    Task<GuildDetailDto> CreateAsync(SaveGuildRequest request, CancellationToken ct = default);
    Task<GuildDetailDto> UpdateAsync(Guid guildId, SaveGuildRequest request, CancellationToken ct = default);
    /// <summary>Open guilds: joins at once. Request guilds: sends a request to the leader and officers.</summary>
    Task<MyGuildDto> JoinAsync(Guid guildId, CancellationToken ct = default);
    Task<MyGuildDto> CancelRequestAsync(Guid guildId, CancellationToken ct = default);
    Task<GuildDetailDto> DecideAsync(Guid guildId, Guid requestId, bool accept, CancellationToken ct = default);
    Task<MyGuildDto> LeaveAsync(CancellationToken ct = default);
    Task<GuildDetailDto> KickAsync(Guid guildId, Guid userId, CancellationToken ct = default);
    /// <summary>Officer/member changes; giving <see cref="GuildRole.Leader"/> hands the guild over (the old leader becomes an officer).</summary>
    Task<GuildDetailDto> SetRoleAsync(Guid guildId, Guid userId, GuildRole role, CancellationToken ct = default);
    Task<MyGuildDto> DisbandAsync(Guid guildId, CancellationToken ct = default);
    Task<GuildDetailDto> StartRaidAsync(Guid guildId, string bossKey, CancellationToken ct = default);
    Task<GuildChatDto> ChatAsync(Guid guildId, DateTimeOffset? before, CancellationToken ct = default);
    Task<MessageDto> SendAsync(Guid guildId, string text, CancellationToken ct = default);
    Task<GuildChatDto> PinAsync(Guid guildId, Guid? messageId, CancellationToken ct = default);
    Task<GuildSummaryDto> SummaryAsync(Guild guild, CancellationToken ct = default);
}

/// <summary>
/// D2 guilds: founding, joining (open or by request), roles, leaving and disbanding; the guild room (L4, encrypted like private
/// chat and moderated the same way); weekly guild quests and raids (D5). Scores come from <see cref="ICompetitionTracker"/>.
/// </summary>
public sealed class GuildService(
    IAppDbContext db,
    ICurrentUser user,
    IClock clock,
    ISystemSettingsService settings,
    IUserDirectory users,
    IProgressionService progression,
    IProfanityService profanity,
    ISocialService social,
    IChatService chat,
    IMessageCipher cipher,
    INotifier notifier,
    IRealtime realtime,
    ICompetitionTracker tracker) : IGuildService
{
    public const int SearchTake = 30;
    public const int PastRaids = 5;

    // ================================================================================================ reading

    public async Task<MyGuildDto> MineAsync(CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var s = await settings.GetCompetitionAsync(ct);
        var progress = await progression.GetForUserAsync(me, ct);
        var member = await db.GuildMembers.AsNoTracking().FirstOrDefaultAsync(m => m.UserId == me, ct);
        GuildDetailDto? detail = null;
        if (member is not null && await db.Guilds.AsNoTracking().FirstOrDefaultAsync(g => g.Id == member.GuildId, ct) is { } guild)
            detail = await DetailAsync(guild, me, s, ct);
        var pending = await db.GuildJoinRequests.AsNoTracking().Where(r => r.UserId == me && r.Status == GuildRequestStatus.Pending)
            .Select(r => r.GuildId).ToListAsync(ct);
        return new MyGuildDto(detail, s.Guild.MinLevelToCreate, s.Guild.CreateCostGold, progress.Level, progress.Gold, pending,
            await CanJoinAtAsync(me, s, ct));
    }

    public async Task<IReadOnlyList<GuildSummaryDto>> SearchAsync(string? query, CancellationToken ct = default)
    {
        user.RequireUserId();
        var q = db.Guilds.AsNoTracking();
        var text = (query ?? "").Trim();
        if (text.Length > 0)
        {
            var norm = Guild.Normalize(text);
            q = q.Where(g => g.NormalizedName.Contains(norm) || g.Tag == norm);
        }
        var list = await q.OrderByDescending(g => g.TotalXp).ThenBy(g => g.CreatedAt).Take(SearchTake).ToListAsync(ct);
        return await SummariesAsync(list, ct);
    }

    public async Task<GuildDetailDto> GetAsync(Guid guildId, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var guild = await db.Guilds.AsNoTracking().FirstOrDefaultAsync(g => g.Id == guildId, ct) ?? throw new NotFoundException("Guild not found");
        return await DetailAsync(guild, me, await settings.GetCompetitionAsync(ct), ct);
    }

    public async Task<GuildSummaryDto> SummaryAsync(Guild guild, CancellationToken ct = default) => (await SummariesAsync([guild], ct))[0];

    private async Task<List<GuildSummaryDto>> SummariesAsync(IReadOnlyList<Guild> guilds, CancellationToken ct)
    {
        if (guilds.Count == 0) return [];
        var s = await settings.GetCompetitionAsync(ct);
        var ids = guilds.Select(g => g.Id).ToList();
        var counts = await db.GuildMembers.AsNoTracking().Where(m => ids.Contains(m.GuildId)).GroupBy(m => m.GuildId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var leaders = await users.GetUserNamesAsync(guilds.Select(g => g.LeaderId), ct);
        return guilds.Select(g =>
        {
            var level = GuildRules.Level(g.TotalXp, s.Guild).Level;
            return new GuildSummaryDto(g.Id, g.Name, g.Tag, g.Icon, g.Description, g.JoinPolicy, g.MinLevel, level, g.TotalXp,
                counts.GetValueOrDefault(g.Id), GuildRules.MemberLimit(level, s.Guild), leaders.GetValueOrDefault(g.LeaderId));
        }).ToList();
    }

    private async Task<GuildDetailDto> DetailAsync(Guild guild, Guid me, CompetitionSettings s, CancellationToken ct)
    {
        var members = await db.GuildMembers.AsNoTracking().Where(m => m.GuildId == guild.Id).ToListAsync(ct);
        var mine = members.FirstOrDefault(m => m.UserId == me);
        var summary = (await SummariesAsync([guild], ct))[0];
        var (level, into, next) = GuildRules.Level(guild.TotalXp, s.Guild);
        var (week, weekStart) = CompetitionLedger.Week(clock.UtcNow);
        var rows = await CompetitionLedger.GuildWeekAsync(db, members, weekStart, ct);

        var requests = new List<GuildRequestDto>();
        var requestRows = mine?.CanManage == true
            ? await db.GuildJoinRequests.AsNoTracking().Where(r => r.GuildId == guild.Id && r.Status == GuildRequestStatus.Pending)
                .OrderBy(r => r.CreatedAt).ToListAsync(ct)
            : [];
        var cards = await social.CardsAsync(me, members.Select(m => m.UserId).Concat(requestRows.Select(r => r.UserId)), ct);
        foreach (var r in requestRows)
            if (cards.TryGetValue(r.UserId, out var c)) requests.Add(new GuildRequestDto(r.Id, c, r.CreatedAt));

        var memberDtos = members.Where(m => cards.ContainsKey(m.UserId))
            .Select(m => new GuildMemberDto(cards[m.UserId], m.Role, m.JoinedAt, m.ContributedXp, rows.Where(r => r.UserId == m.UserId).Sum(r => r.Xp)))
            .OrderByDescending(m => m.Role).ThenByDescending(m => m.WeekXp).ThenBy(m => m.JoinedAt).ToList();

        // D2 — this week's shared goals.
        var keys = s.Guild.Quests.Select(q => $"{q.Key}|{week}").ToList();
        var paid = await db.RewardGrants.AsNoTracking()
            .Where(g => g.Kind == GrantKinds.GuildQuest && g.SourceId == guild.Id && g.UserId == me && keys.Contains(g.Key)).Select(g => g.Key).ToListAsync(ct);
        var quests = s.Guild.Quests.Select(q =>
        {
            var progress = Math.Round(rows.Sum(r => CompetitionLedger.Value(q.Metric, r)), 1);
            var target = GuildRules.QuestTarget(q, members.Count);
            return new GuildQuestDto(q.Key, q.Name, q.Icon, q.Metric, target, progress, progress >= target, q.Reward, rows.Any(r => r.UserId == me),
                paid.Contains($"{q.Key}|{week}"));
        }).ToList();

        // D5 — the running raid, the last few and what can be summoned.
        var raids = await db.GuildRaids.AsNoTracking().Where(r => r.GuildId == guild.Id).OrderByDescending(r => r.StartsAt).Take(PastRaids + 1).ToListAsync(ct);
        var active = raids.FirstOrDefault(r => r.Status == BossFightStatus.Active);
        var raidDtos = new List<GuildRaidDto>();
        foreach (var r in raids) raidDtos.Add(await RaidDtoAsync(r, me, ct));
        var lastEnd = raids.Where(r => r.Status != BossFightStatus.Active).Select(r => r.FinishedAt ?? r.EndsAt).DefaultIfEmpty().Max();
        DateTimeOffset? nextRaid = active is not null ? null : lastEnd == default ? null : lastEnd.AddHours(s.Raid.CooldownHours);
        if (nextRaid <= clock.UtcNow) nextRaid = null;
        var bosses = s.Raid.Bosses.Select(b => new RaidBossOptionDto(b.Key, b.Name, b.Icon, b.MinGuildLevel, Math.Round(b.HpPerMember * Math.Max(1, members.Count)),
            b.DurationHours, b.Reward, level >= b.MinGuildLevel)).ToList();

        var pending = mine is null && await db.GuildJoinRequests.AnyAsync(r => r.GuildId == guild.Id && r.UserId == me && r.Status == GuildRequestStatus.Pending, ct);
        return new GuildDetailDto(summary, into, next, mine?.Role, memberDtos, requests, quests, week,
            active is null ? null : raidDtos.First(r => r.Id == active.Id), raidDtos.Where(r => active is null || r.Id != active.Id).Take(PastRaids).ToList(),
            bosses, nextRaid, mine is null ? null : guild.ConversationId, pending, guild.CreatedAt);
    }

    private async Task<GuildRaidDto> RaidDtoAsync(GuildRaid r, Guid me, CancellationToken ct)
    {
        var rows = await db.RaidContributions.AsNoTracking().Where(c => c.RaidId == r.Id && c.Damage > 0).OrderByDescending(c => c.Damage).ToListAsync(ct);
        var cards = await social.CardsAsync(me, rows.Select(c => c.UserId), ct);
        return new GuildRaidDto(r.Id, r.BossKey, r.Name, r.Icon, r.MaxHp, r.Hp, r.Damage, r.StartsAt, r.EndsAt, r.Status, r.Reward,
            rows.Where(c => cards.ContainsKey(c.UserId)).Select(c => new RaidContributorDto(cards[c.UserId], c.Damage, c.Workouts)).ToList(),
            rows.FirstOrDefault(c => c.UserId == me)?.Damage ?? 0);
    }

    // ================================================================================================ founding and settings

    public async Task<GuildDetailDto> CreateAsync(SaveGuildRequest r, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var s = await settings.GetCompetitionAsync(ct);
        if (await db.GuildMembers.AnyAsync(m => m.UserId == me, ct)) throw new DomainException("Leave your guild first", "GUILD_ALREADY_MEMBER");
        var progress = await progression.GetForUserAsync(me, ct);
        if (progress.Level < s.Guild.MinLevelToCreate)
            throw new DomainException($"Founding a guild opens at level {s.Guild.MinLevelToCreate}", "GUILD_LEVEL_LOW");
        await EnsureNameAsync(r.Name, r.Tag, null, ct);

        var now = clock.UtcNow;
        var guild = Guild.Create(me, r.Name, r.Tag, r.Description, r.Icon, r.JoinPolicy, r.MinLevel, now);
        var conversation = Conversation.ForGuild(guild.Id, me, now);
        guild.AttachConversation(conversation.Id);
        var guildId = guild.Id;
        if (s.Guild.CreateCostGold > 0)
        {
            var wallet = await db.UserProgress.FirstAsync(p => p.UserId == me, ct);
            if (wallet.Gold < s.Guild.CreateCostGold) throw new DomainException("Not enough gold", "WALLET_NOT_ENOUGH");
            db.WalletTransactions.Add(WalletTransaction.Create(me, -s.Guild.CreateCostGold, 0, WalletReasons.Guild, guildId.ToString("N")[..12], 1,
                CompetitionLedger.Day(now), now));
            wallet.SetWallet(wallet.Gold - s.Guild.CreateCostGold, wallet.Diamonds);
        }
        db.Conversations.Add(conversation);
        db.Guilds.Add(guild);
        db.GuildMembers.Add(GuildMember.Create(guild.Id, me, GuildRole.Leader, now));
        // Founding cancels the founder's open requests elsewhere.
        foreach (var req in await db.GuildJoinRequests.Where(x => x.UserId == me && x.Status == GuildRequestStatus.Pending).ToListAsync(ct))
            req.Decide(GuildRequestStatus.Cancelled, me, now);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.DiscardChanges();
            throw new DomainException("This guild name is taken", "GUILD_NAME_TAKEN");
        }
        await tracker.RefreshAsync(me, ct);
        return await GetAsync(guild.Id, ct);
    }

    public async Task<GuildDetailDto> UpdateAsync(Guid guildId, SaveGuildRequest r, CancellationToken ct = default)
    {
        var (guild, mine) = await ManagedAsync(guildId, leaderOnly: true, ct);
        await EnsureNameAsync(r.Name, r.Tag, guild.Id, ct);
        guild.Update(r.Name, r.Tag, r.Description, r.Icon, r.JoinPolicy, r.MinLevel, clock.UtcNow);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.DiscardChanges();
            throw new DomainException("This guild name is taken", "GUILD_NAME_TAKEN");
        }
        return await GetAsync(guildId, ct);
    }

    /// <summary>O7 — offensive guild names and tags are refused; names are unique regardless of case.</summary>
    private async Task EnsureNameAsync(string name, string tag, Guid? self, CancellationToken ct)
    {
        var filter = await profanity.GetAsync(ct);
        if (filter.IsOffensiveName(name) || filter.IsOffensiveName(tag)) throw new DomainException("Choose another name", "GUILD_NAME_OFFENSIVE");
        var norm = Guild.Normalize(name ?? "");
        if (await db.Guilds.AnyAsync(g => g.NormalizedName == norm && g.Id != self, ct)) throw new DomainException("This guild name is taken", "GUILD_NAME_TAKEN");
    }

    // ================================================================================================ membership

    public async Task<MyGuildDto> JoinAsync(Guid guildId, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var s = await settings.GetCompetitionAsync(ct);
        var guild = await db.Guilds.FirstOrDefaultAsync(g => g.Id == guildId, ct) ?? throw new NotFoundException("Guild not found");
        if (await db.GuildMembers.AnyAsync(m => m.UserId == me, ct)) throw new DomainException("Leave your guild first", "GUILD_ALREADY_MEMBER");
        if (await CanJoinAtAsync(me, s, ct) is { } at)
            throw new DomainException($"You can join a new guild after {at:u}", "GUILD_COOLDOWN");
        var progress = await progression.GetForUserAsync(me, ct);
        if (progress.Level < guild.MinLevel) throw new DomainException($"This guild accepts level {guild.MinLevel}+", "GUILD_LEVEL_LOW");
        await EnsureRoomAsync(guild, s, ct);
        var now = clock.UtcNow;

        if (guild.JoinPolicy == GuildJoinPolicy.Open)
        {
            await AddMemberAsync(guild, me, now, ct);
            foreach (var other in await db.GuildJoinRequests.Where(x => x.UserId == me && x.Status == GuildRequestStatus.Pending).ToListAsync(ct))
                other.Decide(GuildRequestStatus.Cancelled, me, now);
            await db.SaveChangesAsync(ct);
            await tracker.RefreshAsync(me, ct);
            await PushGuildAsync(guild.Id, ct);
            return await MineAsync(ct);
        }

        if (await db.GuildJoinRequests.AnyAsync(r => r.GuildId == guildId && r.UserId == me && r.Status == GuildRequestStatus.Pending, ct))
            throw new DomainException("Your request is waiting", "GUILD_REQUEST_PENDING");
        if (await db.GuildJoinRequests.CountAsync(r => r.GuildId == guildId && r.Status == GuildRequestStatus.Pending, ct) >= s.Guild.MaxPendingRequests)
            throw new DomainException("This guild has too many open requests", "GUILD_REQUESTS_FULL");
        db.GuildJoinRequests.Add(GuildJoinRequest.Create(guildId, me, now));
        await db.SaveChangesAsync(ct);
        var managers = await db.GuildMembers.AsNoTracking().Where(m => m.GuildId == guildId && m.Role != GuildRole.Member).Select(m => m.UserId).ToListAsync(ct);
        foreach (var m in managers)
            await notifier.NotifyAsync(m, NotificationTypes.Guild, "guild-request",
                new Dictionary<string, string> { ["guild"] = guild.Name, ["user"] = user.UserName ?? "?" }, "/guild", $"guild-request:{guildId}:{me}:{now:yyyyMMddHH}", ct);
        await PushGuildAsync(guild.Id, ct);
        return await MineAsync(ct);
    }

    public async Task<MyGuildDto> CancelRequestAsync(Guid guildId, CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var req = await db.GuildJoinRequests.FirstOrDefaultAsync(r => r.GuildId == guildId && r.UserId == me && r.Status == GuildRequestStatus.Pending, ct)
            ?? throw new NotFoundException("Request not found");
        req.Decide(GuildRequestStatus.Cancelled, me, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        return await MineAsync(ct);
    }

    public async Task<GuildDetailDto> DecideAsync(Guid guildId, Guid requestId, bool accept, CancellationToken ct = default)
    {
        var (guild, mine) = await ManagedAsync(guildId, leaderOnly: false, ct);
        var req = await db.GuildJoinRequests.FirstOrDefaultAsync(r => r.Id == requestId && r.GuildId == guildId, ct) ?? throw new NotFoundException("Request not found");
        var now = clock.UtcNow;
        if (!accept)
        {
            req.Decide(GuildRequestStatus.Declined, mine.UserId, now);
            await db.SaveChangesAsync(ct);
            return await GetAsync(guildId, ct);
        }
        var s = await settings.GetCompetitionAsync(ct);
        if (await db.GuildMembers.AnyAsync(m => m.UserId == req.UserId, ct))
        {
            // They joined another guild meanwhile.
            req.Decide(GuildRequestStatus.Cancelled, mine.UserId, now);
            await db.SaveChangesAsync(ct);
            throw new DomainException("This hunter is already in a guild", "GUILD_ALREADY_MEMBER");
        }
        await EnsureRoomAsync(guild, s, ct);
        req.Decide(GuildRequestStatus.Accepted, mine.UserId, now);
        await AddMemberAsync(guild, req.UserId, now, ct);
        foreach (var other in await db.GuildJoinRequests.Where(r => r.UserId == req.UserId && r.Id != req.Id && r.Status == GuildRequestStatus.Pending).ToListAsync(ct))
            other.Decide(GuildRequestStatus.Cancelled, null, now);
        await db.SaveChangesAsync(ct);
        await tracker.RefreshAsync(req.UserId, ct);
        await notifier.NotifyAsync(req.UserId, NotificationTypes.Guild, "guild-accepted", new Dictionary<string, string> { ["guild"] = guild.Name }, "/guild",
            $"guild-accepted:{guildId}:{req.Id}", ct);
        await PushGuildAsync(guild.Id, ct);
        return await GetAsync(guildId, ct);
    }

    public async Task<MyGuildDto> LeaveAsync(CancellationToken ct = default)
    {
        var me = user.RequireUserId();
        var member = await db.GuildMembers.FirstOrDefaultAsync(m => m.UserId == me, ct) ?? throw new NotFoundException("You are not in a guild");
        var guild = await db.Guilds.FirstAsync(g => g.Id == member.GuildId, ct);
        var others = await db.GuildMembers.Where(m => m.GuildId == guild.Id && m.UserId != me).ToListAsync(ct);
        var now = clock.UtcNow;
        if (others.Count == 0)
        {
            await DisbandCoreAsync(guild, now, ct);
            await MarkLeftAsync(me, now, ct);
            await db.SaveChangesAsync(ct);
            return await MineAsync(ct);
        }
        if (member.Role == GuildRole.Leader)
        {
            var next = GuildRules.Successor(others)!;
            next.SetRole(GuildRole.Leader);
            guild.SetLeader(next.UserId, now);
        }
        await RemoveMemberAsync(guild, member, now, ct);
        await MarkLeftAsync(me, now, ct);
        await db.SaveChangesAsync(ct);
        await PushGuildAsync(guild.Id, ct);
        return await MineAsync(ct);
    }

    public async Task<GuildDetailDto> KickAsync(Guid guildId, Guid userId, CancellationToken ct = default)
    {
        var (guild, mine) = await ManagedAsync(guildId, leaderOnly: false, ct);
        var target = await db.GuildMembers.FirstOrDefaultAsync(m => m.GuildId == guildId && m.UserId == userId, ct) ?? throw new NotFoundException("Member not found");
        if (!GuildRules.CanActOn(mine.Role, target.Role)) throw new ForbiddenAppException("GUILD_FORBIDDEN", "You cannot remove this member");
        var now = clock.UtcNow;
        // No join cooldown for someone who was removed: they did not choose to hop.
        await RemoveMemberAsync(guild, target, now, ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(userId, NotificationTypes.Guild, "guild-removed", new Dictionary<string, string> { ["guild"] = guild.Name }, "/guild",
            $"guild-removed:{guildId}:{userId}:{now:yyyyMMddHHmm}", ct);
        await PushGuildAsync(guild.Id, ct, extra: [userId]);
        return await GetAsync(guildId, ct);
    }

    public async Task<GuildDetailDto> SetRoleAsync(Guid guildId, Guid userId, GuildRole role, CancellationToken ct = default)
    {
        var (guild, mine) = await ManagedAsync(guildId, leaderOnly: true, ct);
        var target = await db.GuildMembers.FirstOrDefaultAsync(m => m.GuildId == guildId && m.UserId == userId, ct) ?? throw new NotFoundException("Member not found");
        if (target.UserId == mine.UserId) throw new DomainException("You cannot change your own role", "GUILD_INVALID");
        var s = await settings.GetCompetitionAsync(ct);
        var now = clock.UtcNow;
        if (role == GuildRole.Leader)
        {
            target.SetRole(GuildRole.Leader);
            mine.SetRole(GuildRole.Officer);
            guild.SetLeader(target.UserId, now);
        }
        else
        {
            if (role == GuildRole.Officer && target.Role != GuildRole.Officer
                && await db.GuildMembers.CountAsync(m => m.GuildId == guildId && m.Role == GuildRole.Officer, ct) >= s.Guild.MaxOfficers)
                throw new DomainException($"At most {s.Guild.MaxOfficers} officers", "GUILD_OFFICERS_FULL");
            target.SetRole(role);
        }
        await db.SaveChangesAsync(ct);
        var lang = (await users.GetAsync(userId, ct))?.Language;
        await notifier.NotifyAsync(userId, NotificationTypes.Guild, "guild-role", new Dictionary<string, string>
        {
            ["guild"] = guild.Name, ["role"] = RoleName(target.Role, lang),
        }, "/guild", $"guild-role:{guildId}:{userId}:{target.Role}:{now:yyyyMMddHHmm}", ct);
        await PushGuildAsync(guild.Id, ct);
        return await GetAsync(guildId, ct);
    }

    public async Task<MyGuildDto> DisbandAsync(Guid guildId, CancellationToken ct = default)
    {
        var (guild, _) = await ManagedAsync(guildId, leaderOnly: true, ct);
        var memberIds = await db.GuildMembers.Where(m => m.GuildId == guildId).Select(m => m.UserId).ToListAsync(ct);
        var now = clock.UtcNow;
        await DisbandCoreAsync(guild, now, ct);
        foreach (var id in memberIds) await MarkLeftAsync(id, now, ct);
        await db.SaveChangesAsync(ct);
        await realtime.ToUsersAsync(memberIds, RealtimeEvents.Guild, new { guildId, disbanded = true }, ct);
        return await MineAsync(ct);
    }

    private Task DisbandCoreAsync(Guild guild, DateTimeOffset now, CancellationToken ct) => GuildOps.DisbandAsync(db, guild, ct);

    private async Task AddMemberAsync(Guild guild, Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        db.GuildMembers.Add(GuildMember.Create(guild.Id, userId, GuildRole.Member, now));
        if (!await db.ConversationMembers.AnyAsync(m => m.ConversationId == guild.ConversationId && m.UserId == userId, ct))
            db.ConversationMembers.Add(ConversationMember.Create(guild.ConversationId, userId, now));
    }

    private async Task RemoveMemberAsync(Guild guild, GuildMember member, DateTimeOffset now, CancellationToken ct)
    {
        // The guild keeps the XP its member earned while inside.
        guild.Archive(member.ContributedXp);
        db.GuildMembers.Remove(member);
        var cm = await db.ConversationMembers.FirstOrDefaultAsync(m => m.ConversationId == guild.ConversationId && m.UserId == member.UserId, ct);
        if (cm is not null) db.ConversationMembers.Remove(cm);
        var rest = await db.GuildMembers.AsNoTracking().Where(m => m.GuildId == guild.Id && m.UserId != member.UserId).SumAsync(m => m.ContributedXp, ct);
        guild.SetTotal(rest);
    }

    private async Task MarkLeftAsync(Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        var a = await db.UserAffiliations.FirstOrDefaultAsync(x => x.UserId == userId, ct);
        if (a is null)
        {
            a = UserAffiliation.Create(userId, now);
            db.UserAffiliations.Add(a);
        }
        a.LeftGuild(now);
    }

    private async Task<DateTimeOffset?> CanJoinAtAsync(Guid me, CompetitionSettings s, CancellationToken ct)
    {
        var left = await db.UserAffiliations.AsNoTracking().Where(a => a.UserId == me).Select(a => a.LastGuildLeftAt).FirstOrDefaultAsync(ct);
        if (left is not { } l) return null;
        var at = l.AddHours(s.Guild.RejoinCooldownHours);
        return at > clock.UtcNow ? at : null;
    }

    private async Task EnsureRoomAsync(Guild guild, CompetitionSettings s, CancellationToken ct)
    {
        var level = GuildRules.Level(guild.TotalXp, s.Guild).Level;
        if (await db.GuildMembers.CountAsync(m => m.GuildId == guild.Id, ct) >= GuildRules.MemberLimit(level, s.Guild))
            throw new DomainException("This guild is full", "GUILD_FULL");
    }

    private async Task<(Guild Guild, GuildMember Me)> ManagedAsync(Guid guildId, bool leaderOnly, CancellationToken ct)
    {
        var me = user.RequireUserId();
        var member = await db.GuildMembers.FirstOrDefaultAsync(m => m.GuildId == guildId && m.UserId == me, ct)
            ?? throw new NotFoundException("Guild not found");
        if (leaderOnly ? member.Role != GuildRole.Leader : !member.CanManage)
            throw new ForbiddenAppException("GUILD_FORBIDDEN", leaderOnly ? "Only the leader can do this" : "Only the leader and officers can do this");
        var guild = await db.Guilds.FirstAsync(g => g.Id == guildId, ct);
        return (guild, member);
    }

    private async Task<(Guild Guild, GuildMember Me)> MemberAsync(Guid guildId, CancellationToken ct)
    {
        var me = user.RequireUserId();
        var member = await db.GuildMembers.AsNoTracking().FirstOrDefaultAsync(m => m.GuildId == guildId && m.UserId == me, ct)
            ?? throw new NotFoundException("Guild not found");
        return (await db.Guilds.AsNoTracking().FirstAsync(g => g.Id == guildId, ct), member);
    }

    /// <summary>Tells online members to reload the guild screen.</summary>
    private async Task PushGuildAsync(Guid guildId, CancellationToken ct, IEnumerable<Guid>? extra = null)
    {
        var ids = await db.GuildMembers.AsNoTracking().Where(m => m.GuildId == guildId).Select(m => m.UserId).ToListAsync(ct);
        await realtime.ToUsersAsync(ids.Concat(extra ?? []), RealtimeEvents.Guild, new { guildId }, ct);
    }

    private static string RoleName(GuildRole role, string? lang) => (role, lang) switch
    {
        (GuildRole.Leader, "en") => "Leader",
        (GuildRole.Officer, "en") => "Officer",
        (_, "en") => "Member",
        (GuildRole.Leader, _) => "Lider",
        (GuildRole.Officer, _) => "Yardımcı",
        _ => "Üye",
    };

    // ================================================================================================ raids (D5)

    public async Task<GuildDetailDto> StartRaidAsync(Guid guildId, string bossKey, CancellationToken ct = default)
    {
        var (guild, mine) = await ManagedAsync(guildId, leaderOnly: false, ct);
        var s = await settings.GetCompetitionAsync(ct);
        var boss = s.Raid.Bosses.FirstOrDefault(b => b.Key == bossKey) ?? throw new NotFoundException("Raid boss not found");
        var level = GuildRules.Level(guild.TotalXp, s.Guild).Level;
        if (level < boss.MinGuildLevel) throw new DomainException($"This boss needs guild level {boss.MinGuildLevel}", "RAID_LOCKED");
        if (await db.GuildRaids.AnyAsync(r => r.GuildId == guildId && r.Status == BossFightStatus.Active, ct))
            throw new DomainException("A raid is already running", "RAID_RUNNING");
        var now = clock.UtcNow;
        var last = await db.GuildRaids.AsNoTracking().Where(r => r.GuildId == guildId).OrderByDescending(r => r.StartsAt).FirstOrDefaultAsync(ct);
        if (last is not null && (last.FinishedAt ?? last.EndsAt).AddHours(s.Raid.CooldownHours) > now)
            throw new DomainException("The guild is still recovering from the last raid", "RAID_COOLDOWN");

        var members = await db.GuildMembers.AsNoTracking().Where(m => m.GuildId == guildId).Select(m => m.UserId).ToListAsync(ct);
        var raid = GuildRaid.Start(guildId, boss, members.Count, s.Raid.DamagePerXp, mine.UserId, now);
        db.GuildRaids.Add(raid);
        await db.SaveChangesAsync(ct);
        var names = await users.GetManyAsync(members, ct);
        foreach (var m in members)
            await notifier.NotifyAsync(m, NotificationTypes.Raid, NotificationTypes.Raid, new Dictionary<string, string>
            {
                ["boss"] = names.GetValueOrDefault(m)?.Language == "en" ? boss.Name.En ?? boss.Name.Tr : boss.Name.Tr,
                ["until"] = raid.EndsAt.ToString("dd.MM HH:mm", System.Globalization.CultureInfo.InvariantCulture) + " UTC", ["guild"] = guild.Name,
            }, "/guild", $"raid:{raid.Id}", ct);
        await PushGuildAsync(guildId, ct);
        return await GetAsync(guildId, ct);
    }

    // ================================================================================================ guild room (L4)

    public async Task<GuildChatDto> ChatAsync(Guid guildId, DateTimeOffset? before, CancellationToken ct = default)
    {
        var (guild, mine) = await MemberAsync(guildId, ct);
        var page = await chat.MessagesAsync(guild.ConversationId, before, ct);
        var conv = await db.Conversations.AsNoTracking().FirstAsync(c => c.Id == guild.ConversationId, ct);
        MessageDto? pinned = null;
        if (conv.PinnedMessageId is { } pid && await db.ChatMessages.AsNoTracking().FirstOrDefaultAsync(m => m.Id == pid, ct) is { } pm)
            pinned = new MessageDto(pm.Id, pm.ConversationId, pm.SenderId, pm.RemovedAt is null ? cipher.Decrypt(pm.Encrypted) : null, pm.SentAt,
                pm.RemovedAt is not null);
        var senderIds = page.Items.Select(m => m.SenderId).ToList();
        if (pinned is not null) senderIds.Add(pinned.SenderId);
        var names = await users.GetUserNamesAsync(senderIds.Distinct(), ct);
        var chatSettings = await settings.GetSocialAsync(ct);
        return new GuildChatDto(guild.ConversationId, pinned, page.Items, page.HasMore, names, mine.CanManage, chatSettings.MaxMessageLength);
    }

    public async Task<MessageDto> SendAsync(Guid guildId, string text, CancellationToken ct = default)
    {
        var (guild, _) = await MemberAsync(guildId, ct);
        return await chat.SendAsync(guild.ConversationId, text, ct);
    }

    public async Task<GuildChatDto> PinAsync(Guid guildId, Guid? messageId, CancellationToken ct = default)
    {
        var (guild, _) = await ManagedAsync(guildId, leaderOnly: false, ct);
        var conv = await db.Conversations.FirstAsync(c => c.Id == guild.ConversationId, ct);
        if (messageId is { } id && !await db.ChatMessages.AnyAsync(m => m.Id == id && m.ConversationId == conv.Id && m.RemovedAt == null, ct))
            throw new NotFoundException("Message not found");
        conv.Pin(messageId);
        await db.SaveChangesAsync(ct);
        var ids = await db.GuildMembers.AsNoTracking().Where(m => m.GuildId == guildId).Select(m => m.UserId).ToListAsync(ct);
        await realtime.ToUsersAsync(ids, RealtimeEvents.Guild, new { guildId, pinned = messageId }, ct);
        return await ChatAsync(guildId, null, ct);
    }
}

/// <summary>Guild clean-up shared by the leader's "disband" and the admin panel.</summary>
public static class GuildOps
{
    /// <summary>
    /// Removes the guild and its members, requests and raids. The chat room stays (without members) so reported messages can
    /// still be moderated.
    /// </summary>
    public static async Task DisbandAsync(IAppDbContext db, Guild guild, CancellationToken ct)
    {
        foreach (var m in await db.GuildMembers.Where(m => m.GuildId == guild.Id).ToListAsync(ct)) db.GuildMembers.Remove(m);
        foreach (var m in await db.ConversationMembers.Where(m => m.ConversationId == guild.ConversationId).ToListAsync(ct)) db.ConversationMembers.Remove(m);
        foreach (var r in await db.GuildJoinRequests.Where(r => r.GuildId == guild.Id).ToListAsync(ct)) db.GuildJoinRequests.Remove(r);
        var raidIds = await db.GuildRaids.Where(r => r.GuildId == guild.Id).Select(r => r.Id).ToListAsync(ct);
        foreach (var c in await db.RaidContributions.Where(c => raidIds.Contains(c.RaidId)).ToListAsync(ct)) db.RaidContributions.Remove(c);
        foreach (var r in await db.GuildRaids.Where(r => r.GuildId == guild.Id).ToListAsync(ct)) db.GuildRaids.Remove(r);
        db.Guilds.Remove(guild);
    }
}
