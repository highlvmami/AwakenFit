using AwakenFit.Api.Controllers.Admin;
using AwakenFit.Application.Chat;
using AwakenFit.Application.Combat;
using AwakenFit.Application.Competition;
using AwakenFit.Domain.Competition;
using AwakenFit.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AwakenFit.Api.Controllers;

/// <summary>Stage 10 — guilds (D2), the guild room (L4) and raids (D5).</summary>
[Route("api/guilds")]
public sealed class GuildsController(IGuildService guilds) : UserControllerBase
{
    /// <summary>Your guild (with members, weekly quests and the raid), or what you need to found or join one.</summary>
    [HttpGet("mine")]
    public Task<MyGuildDto> Mine(CancellationToken ct) => guilds.MineAsync(ct);

    /// <summary>Guilds by name or tag, strongest first. Without a query: the top guilds.</summary>
    [HttpGet]
    public Task<IReadOnlyList<GuildSummaryDto>> Search([FromQuery] string? q, CancellationToken ct) => guilds.SearchAsync(q, ct);

    [HttpGet("{id:guid}")]
    public Task<GuildDetailDto> Get(Guid id, CancellationToken ct) => guilds.GetAsync(id, ct);

    /// <summary>Founds a guild (level and gold cost from the admin settings). The founder becomes its leader.</summary>
    [HttpPost]
    public Task<GuildDetailDto> Create(SaveGuildRequest request, CancellationToken ct) => guilds.CreateAsync(request, ct);

    /// <summary>Leader only.</summary>
    [HttpPut("{id:guid}")]
    public Task<GuildDetailDto> Update(Guid id, SaveGuildRequest request, CancellationToken ct) => guilds.UpdateAsync(id, request, ct);

    /// <summary>Leader only: removes the guild for everyone.</summary>
    [HttpDelete("{id:guid}")]
    public Task<MyGuildDto> Disband(Guid id, CancellationToken ct) => guilds.DisbandAsync(id, ct);

    /// <summary>Joins an open guild, or asks to join one that reviews requests.</summary>
    [HttpPost("{id:guid}/join")]
    public Task<MyGuildDto> Join(Guid id, CancellationToken ct) => guilds.JoinAsync(id, ct);

    [HttpDelete("{id:guid}/request")]
    public Task<MyGuildDto> CancelRequest(Guid id, CancellationToken ct) => guilds.CancelRequestAsync(id, ct);

    /// <summary>Leader and officers.</summary>
    [HttpPost("{id:guid}/requests/{requestId:guid}/accept")]
    public Task<GuildDetailDto> Accept(Guid id, Guid requestId, CancellationToken ct) => guilds.DecideAsync(id, requestId, true, ct);

    [HttpPost("{id:guid}/requests/{requestId:guid}/decline")]
    public Task<GuildDetailDto> Decline(Guid id, Guid requestId, CancellationToken ct) => guilds.DecideAsync(id, requestId, false, ct);

    /// <summary>Leaves your guild. A leaving leader hands over to the longest-serving officer (or member).</summary>
    [HttpPost("leave")]
    public Task<MyGuildDto> Leave(CancellationToken ct) => guilds.LeaveAsync(ct);

    [HttpDelete("{id:guid}/members/{userId:guid}")]
    public Task<GuildDetailDto> Kick(Guid id, Guid userId, CancellationToken ct) => guilds.KickAsync(id, userId, ct);

    /// <summary>Leader only. "Leader" hands the guild over.</summary>
    [HttpPut("{id:guid}/members/{userId:guid}/role")]
    public Task<GuildDetailDto> Role(Guid id, Guid userId, GuildRoleRequest request, CancellationToken ct) =>
        guilds.SetRoleAsync(id, userId, request.Role, ct);

    /// <summary>D5 — leader or officer summons a raid boss; members' workouts deal the damage.</summary>
    [HttpPost("{id:guid}/raids")]
    public Task<GuildDetailDto> StartRaid(Guid id, StartRaidRequest request, CancellationToken ct) => guilds.StartRaidAsync(id, request.BossKey, ct);

    /// <summary>L4 — the guild room (stored encrypted; moderators can read it, audited).</summary>
    [HttpGet("{id:guid}/chat")]
    public Task<GuildChatDto> Chat(Guid id, [FromQuery] DateTimeOffset? before, CancellationToken ct) => guilds.ChatAsync(id, before, ct);

    [HttpPost("{id:guid}/chat")]
    public Task<MessageDto> Send(Guid id, SendMessageRequest request, CancellationToken ct) => guilds.SendAsync(id, request.Text, ct);

    /// <summary>Leader or officer pins a message (null unpins).</summary>
    [HttpPut("{id:guid}/chat/pin")]
    public Task<GuildChatDto> Pin(Guid id, PinMessageRequest request, CancellationToken ct) => guilds.PinAsync(id, request.MessageId, ct);
}

/// <summary>D3 leaderboards and L6 school / city leagues.</summary>
[Route("api/leaderboards")]
public sealed class LeaderboardsController(ILeaderboardService boards) : UserControllerBase
{
    /// <summary>category: Xp, DistanceKm, PushUps, Pvp · period: Week, Month, AllTime · scope: Global, Friends, Guild, School, City.</summary>
    [HttpGet]
    public Task<LeaderboardDto> Get([FromQuery] LeaderboardCategory category = LeaderboardCategory.Xp, [FromQuery] LeaderboardPeriod period = LeaderboardPeriod.Week,
        [FromQuery] LeaderboardScope scope = LeaderboardScope.Global, [FromQuery] Guid? leagueId = null, CancellationToken ct = default) =>
        boards.GetAsync(new LeaderboardQuery(category, period, scope, leagueId), ct);

    /// <summary>Guilds by total XP.</summary>
    [HttpGet("guilds")]
    public Task<IReadOnlyList<GuildBoardRowDto>> Guilds(CancellationToken ct) => boards.GuildsAsync(ct);
}

[Route("api/leagues")]
public sealed class LeaguesController(ILeaderboardService boards) : UserControllerBase
{
    /// <summary>L6 — the schools and cities to choose from, and your choice.</summary>
    [HttpGet]
    public Task<LeagueOptionsDto> Options(CancellationToken ct) => boards.LeaguesAsync(ct);

    [HttpPut("mine")]
    public Task<AffiliationDto> SetMine(AffiliationRequest request, CancellationToken ct) => boards.SetAffiliationAsync(request, ct);
}

/// <summary>D4 — PvP duels and the ladder.</summary>
[Route("api/pvp")]
public sealed class PvpController(ICombatService combat) : UserControllerBase
{
    /// <summary>Your rating and tier, duels left today, suggested opponents and recent duels.</summary>
    [HttpGet]
    public Task<PvpOverviewDto> Get(CancellationToken ct) => combat.GetPvpAsync(ct);

    /// <summary>Fights a duel; the battle is computed on the server and returned for replay.</summary>
    [HttpPost("duel")]
    public Task<DuelResultDto> Duel(DuelRequest request, CancellationToken ct) => combat.DuelAsync(request, ct);
}

/// <summary>D7 — timed challenges between friends.</summary>
[Route("api/challenges")]
public sealed class ChallengesController(IChallengeService challenges) : UserControllerBase
{
    [HttpGet]
    public Task<ChallengesDto> List(CancellationToken ct) => challenges.ListAsync(ct);

    [HttpPost]
    public Task<ChallengeDto> Create(CreateChallengeRequest request, CancellationToken ct) => challenges.CreateAsync(request, ct);

    [HttpPost("{id:guid}/accept")]
    public Task<ChallengeDto> Accept(Guid id, CancellationToken ct) => challenges.AcceptAsync(id, ct);

    /// <summary>Declines (the challenged friend) or cancels (the sender) a challenge that was not accepted yet.</summary>
    [HttpPost("{id:guid}/decline")]
    public Task<ChallengesDto> Decline(Guid id, CancellationToken ct) => challenges.DeclineAsync(id, ct);
}

/// <summary>J7 — the server-wide boss.</summary>
[Route("api/world-boss")]
public sealed class WorldBossController(IWorldBossService worldBoss) : UserControllerBase
{
    /// <summary>The running boss (or the next / the one that just ended). 204 when there is none.</summary>
    [HttpGet]
    public Task<WorldBossDto?> Current(CancellationToken ct) => worldBoss.CurrentAsync(ct);
}

/// <summary>Halı saha — tagging friends on a photo-proof match.</summary>
[Route("api")]
public sealed class TagsController(ITagService tags) : UserControllerBase
{
    [HttpGet("workouts/{id:guid}/tags")]
    public Task<WorkoutTagsDto> Get(Guid id, CancellationToken ct) => tags.GetAsync(id, ct);

    /// <summary>Tags friends; each gets a request to add the match to their own history.</summary>
    [HttpPost("workouts/{id:guid}/tags")]
    public Task<WorkoutTagsDto> Tag(Guid id, TagFriendsRequest request, CancellationToken ct) => tags.TagAsync(id, request, ct);

    [HttpGet("tags/incoming")]
    public Task<IReadOnlyList<IncomingTagDto>> Incoming(CancellationToken ct) => tags.IncomingAsync(ct);

    [HttpPost("tags/{id:guid}/accept")]
    public Task<IncomingTagDto> Accept(Guid id, CancellationToken ct) => tags.AcceptAsync(id, ct);

    [HttpPost("tags/{id:guid}/decline")]
    public Task Decline(Guid id, CancellationToken ct) => tags.DeclineAsync(id, ct);
}

/// <summary>
/// Stage 10 admin: competition numbers, guild moderation (moderators too), school / city lists, world bosses and PvP
/// corrections. Every change is audited.
/// </summary>
[Route("api/admin/competition")]
public sealed class AdminCompetitionController(IAdminCompetitionService admin, IWorldBossService worldBoss) : AdminControllerBase
{
    [Authorize(Roles = Roles.Admin)]
    [HttpGet("dashboard")]
    public Task<CompetitionDashboardDto> Dashboard(CancellationToken ct) => admin.DashboardAsync(ct);

    [Authorize(Roles = Roles.Admin)]
    [HttpGet("settings")]
    public Task<CompetitionSettings> Settings(CancellationToken ct) => admin.GetSettingsAsync(ct);

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("settings")]
    public Task<CompetitionSettings> SaveSettings(CompetitionSettings value, CancellationToken ct) => admin.SaveSettingsAsync(value, ct);

    [Authorize(Roles = Roles.Admin)]
    [HttpGet("settings/defaults")]
    public CompetitionSettings Defaults() => new();

    [HttpGet("guilds")]
    public Task<IReadOnlyList<AdminGuildDto>> Guilds([FromQuery] string? q, CancellationToken ct) => admin.GuildsAsync(q, ct);

    /// <summary>Moderation: rename a guild or clean its description.</summary>
    [HttpPut("guilds/{id:guid}")]
    public Task<AdminGuildDto> UpdateGuild(Guid id, AdminGuildUpdate request, CancellationToken ct) => admin.UpdateGuildAsync(id, request, ct);

    [HttpDelete("guilds/{id:guid}")]
    public Task DisbandGuild(Guid id, CancellationToken ct) => admin.DisbandGuildAsync(id, ct);

    [Authorize(Roles = Roles.Admin)]
    [HttpGet("leagues")]
    public Task<IReadOnlyList<LeagueDto>> Leagues(CancellationToken ct) => admin.LeaguesAsync(ct);

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("leagues")]
    public Task<LeagueDto> CreateLeague(SaveLeagueRequest request, CancellationToken ct) => admin.SaveLeagueAsync(null, request, ct);

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("leagues/{id:guid}")]
    public Task<LeagueDto> UpdateLeague(Guid id, SaveLeagueRequest request, CancellationToken ct) => admin.SaveLeagueAsync(id, request, ct);

    [Authorize(Roles = Roles.Admin)]
    [HttpGet("world-bosses")]
    public Task<IReadOnlyList<WorldBossDto>> WorldBosses(CancellationToken ct) => worldBoss.AdminListAsync(ct);

    /// <summary>J7 — schedules a world boss (starts now when no start is given).</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPost("world-bosses")]
    public Task<WorldBossDto> CreateWorldBoss(CreateWorldBossRequest request, CancellationToken ct) => worldBoss.CreateAsync(request, ct);

    /// <summary>Stops a world boss early; whoever already fought is still rewarded.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPost("world-bosses/{id:guid}/cancel")]
    public Task<WorldBossDto> CancelWorldBoss(Guid id, CancellationToken ct) => worldBoss.CancelAsync(id, ct);

    [Authorize(Roles = Roles.Admin)]
    [HttpGet("pvp/{userId:guid}")]
    public Task<AdminPvpDto> Pvp(Guid userId, CancellationToken ct) => admin.GetPvpAsync(userId, ct);

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("pvp/{userId:guid}")]
    public Task<AdminPvpDto> SetPvp(Guid userId, AdminPvpUpdate request, CancellationToken ct) => admin.SetPvpAsync(userId, request, ct);
}
