using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Application.Settings;
using AwakenFit.Application.Social;
using AwakenFit.Domain;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Competition;
using AwakenFit.Domain.Motivation;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Competition;

public interface IAdminCompetitionService
{
    Task<CompetitionDashboardDto> DashboardAsync(CancellationToken ct = default);
    Task<CompetitionSettings> GetSettingsAsync(CancellationToken ct = default);
    Task<CompetitionSettings> SaveSettingsAsync(CompetitionSettings value, CancellationToken ct = default);
    Task<IReadOnlyList<AdminGuildDto>> GuildsAsync(string? query, CancellationToken ct = default);
    Task<AdminGuildDto> UpdateGuildAsync(Guid id, AdminGuildUpdate request, CancellationToken ct = default);
    Task DisbandGuildAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<LeagueDto>> LeaguesAsync(CancellationToken ct = default);
    Task<LeagueDto> SaveLeagueAsync(Guid? id, SaveLeagueRequest request, CancellationToken ct = default);
    Task<AdminPvpDto> GetPvpAsync(Guid userId, CancellationToken ct = default);
    Task<AdminPvpDto> SetPvpAsync(Guid userId, AdminPvpUpdate request, CancellationToken ct = default);
}

/// <summary>Stage 10 admin (spec §10): numbers, guild moderation, school and city lists, PvP corrections. Every change is audited.</summary>
public sealed class AdminCompetitionService(
    IAppDbContext db,
    IClock clock,
    ISystemSettingsService settings,
    IAuditService audit,
    IUserDirectory users,
    IProfanityService profanity,
    IRealtime realtime,
    IGuildService guilds,
    IWorldBossService worldBoss) : IAdminCompetitionService
{
    public async Task<CompetitionDashboardDto> DashboardAsync(CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var today = CompetitionLedger.Day(now);
        var week = now.AddDays(-7);
        return new CompetitionDashboardDto(
            await db.Guilds.CountAsync(ct),
            await db.GuildMembers.CountAsync(ct),
            await db.GuildRaids.CountAsync(r => r.Status == BossFightStatus.Active, ct),
            await db.GuildRaids.CountAsync(r => r.Status == BossFightStatus.Defeated, ct),
            await db.PvpProfiles.CountAsync(p => p.Wins + p.Losses + p.Draws > 0, ct),
            await db.PvpMatches.CountAsync(m => m.Day == today, ct),
            await db.Challenges.CountAsync(c => c.Status == ChallengeStatus.Active, ct),
            await db.WorkoutTags.CountAsync(t => t.Status == TagStatus.Pending, ct),
            await db.RewardGrants.CountAsync(g => g.Kind == GrantKinds.Partner && g.GrantedAt >= week, ct),
            await worldBoss.CurrentAsync(ct));
    }

    public Task<CompetitionSettings> GetSettingsAsync(CancellationToken ct = default) => settings.GetCompetitionAsync(ct);

    /// <summary>The settings service validates and writes the old → new value to the audit log.</summary>
    public Task<CompetitionSettings> SaveSettingsAsync(CompetitionSettings value, CancellationToken ct = default) =>
        settings.UpdateCompetitionAsync(value, ct);

    public async Task<IReadOnlyList<AdminGuildDto>> GuildsAsync(string? query, CancellationToken ct = default)
    {
        var q = db.Guilds.AsNoTracking();
        var text = (query ?? "").Trim();
        if (text.Length > 0)
        {
            var norm = Guild.Normalize(text);
            q = q.Where(g => g.NormalizedName.Contains(norm) || g.Tag == norm);
        }
        var list = await q.OrderByDescending(g => g.TotalXp).Take(200).ToListAsync(ct);
        var running = await db.GuildRaids.AsNoTracking().Where(r => r.Status == BossFightStatus.Active).Select(r => r.GuildId).ToListAsync(ct);
        var result = new List<AdminGuildDto>();
        foreach (var g in list) result.Add(new AdminGuildDto(await guilds.SummaryAsync(g, ct), g.CreatedAt, running.Contains(g.Id)));
        return result;
    }

    /// <summary>Moderation: rename an offensive guild or clean its description.</summary>
    public async Task<AdminGuildDto> UpdateGuildAsync(Guid id, AdminGuildUpdate r, CancellationToken ct = default)
    {
        var g = await db.Guilds.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Guild not found");
        var norm = Guild.Normalize(r.Name ?? "");
        if (await db.Guilds.AnyAsync(x => x.NormalizedName == norm && x.Id != id, ct)) throw new DomainException("This guild name is taken", "GUILD_NAME_TAKEN");
        if ((await profanity.GetAsync(ct)).IsOffensiveName(r.Name)) throw new DomainException("Choose another name", "GUILD_NAME_OFFENSIVE");
        var before = new { g.Name, g.Tag, g.Description, g.Icon };
        g.Update(r.Name ?? "", r.Tag, r.Description, r.Icon, g.JoinPolicy, g.MinLevel, clock.UtcNow);
        audit.Record(AuditActions.GuildAdminUpdated, nameof(Guild), id.ToString(), before, new { g.Name, g.Tag, g.Description, g.Icon });
        await db.SaveChangesAsync(ct);
        var running = await db.GuildRaids.AnyAsync(x => x.GuildId == id && x.Status == BossFightStatus.Active, ct);
        return new AdminGuildDto(await guilds.SummaryAsync(g, ct), g.CreatedAt, running);
    }

    public async Task DisbandGuildAsync(Guid id, CancellationToken ct = default)
    {
        var g = await db.Guilds.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Guild not found");
        var members = await db.GuildMembers.AsNoTracking().Where(m => m.GuildId == id).Select(m => m.UserId).ToListAsync(ct);
        audit.Record(AuditActions.GuildAdminDisbanded, nameof(Guild), id.ToString(), new { g.Name, g.Tag, members = members.Count, g.TotalXp }, null);
        await GuildOps.DisbandAsync(db, g, ct);
        await db.SaveChangesAsync(ct);
        await realtime.ToUsersAsync(members, RealtimeEvents.Guild, new { guildId = id, disbanded = true }, ct);
    }

    public async Task<IReadOnlyList<LeagueDto>> LeaguesAsync(CancellationToken ct = default) =>
        (await db.Leagues.AsNoTracking().OrderBy(l => l.Kind).ThenBy(l => l.Name).ToListAsync(ct)).Select(LeaderboardService.ToDto).ToList();

    public async Task<LeagueDto> SaveLeagueAsync(Guid? id, SaveLeagueRequest r, CancellationToken ct = default)
    {
        if (r.CityId is { } city && !await db.Leagues.AnyAsync(l => l.Id == city && l.Kind == LeagueKind.City, ct))
            throw new DomainException("Unknown city", "LEAGUE_INVALID");
        var norm = (r.Name ?? "").Trim().ToUpperInvariant();
        if (await db.Leagues.AnyAsync(l => l.Kind == r.Kind && l.NormalizedName == norm && l.Id != id, ct))
            throw new DomainException("This name is already in the list", "LEAGUE_EXISTS");
        League league;
        object? before = null;
        if (id is { } existing)
        {
            league = await db.Leagues.FirstOrDefaultAsync(l => l.Id == existing, ct) ?? throw new NotFoundException("League not found");
            if (league.Kind != r.Kind) throw new DomainException("The kind of an entry cannot change", "LEAGUE_INVALID");
            before = LeaderboardService.ToDto(league);
            league.Update(r.Name ?? "", r.CityId, r.IsActive);
        }
        else
        {
            league = League.Create(r.Kind, r.Name ?? "", r.CityId, clock.UtcNow);
            if (!r.IsActive) league.Update(league.Name, league.CityId, false);
            db.Leagues.Add(league);
        }
        var dto = LeaderboardService.ToDto(league);
        audit.Record(AuditActions.LeagueSaved, nameof(League), league.Id.ToString(), before, dto);
        await db.SaveChangesAsync(ct);
        return dto;
    }

    public async Task<AdminPvpDto> GetPvpAsync(Guid userId, CancellationToken ct = default)
    {
        var s = (await settings.GetCompetitionAsync(ct)).Pvp;
        var name = (await users.GetAsync(userId, ct))?.UserName ?? throw new NotFoundException("User not found");
        var p = await db.PvpProfiles.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == userId, ct);
        var rating = p?.Rating ?? s.StartRating;
        return new AdminPvpDto(userId, name, rating, p?.Wins ?? 0, p?.Losses ?? 0, p?.Draws ?? 0, PvpTiers.For(rating, s.Tiers).Key);
    }

    public async Task<AdminPvpDto> SetPvpAsync(Guid userId, AdminPvpUpdate r, CancellationToken ct = default)
    {
        var s = (await settings.GetCompetitionAsync(ct)).Pvp;
        if (r.Rating is < 0 or > 10_000) throw new DomainException("Rating must be 0-10000", "PVP_INVALID");
        if (await users.GetAsync(userId, ct) is null) throw new NotFoundException("User not found");
        var p = await db.PvpProfiles.FirstOrDefaultAsync(x => x.UserId == userId, ct);
        if (p is null)
        {
            p = PvpProfile.Create(userId, s.StartRating, clock.UtcNow);
            db.PvpProfiles.Add(p);
        }
        var before = p.Rating;
        p.SetRating(r.Rating, clock.UtcNow);
        audit.Record(AuditActions.PvpAdjusted, nameof(PvpProfile), userId.ToString(), new { rating = before }, new { rating = p.Rating });
        await db.SaveChangesAsync(ct);
        return await GetPvpAsync(userId, ct);
    }
}
