using AwakenFit.Api.Controllers.Admin;
using AwakenFit.Application.Motivation;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AwakenFit.Api.Controllers;

/// <summary>Stage 4 — quests, streak, daily bonus, achievements, chains, goals, weekly report and calendar (spec §6).</summary>
[Route("api/motivation")]
public sealed class MotivationController(IMotivationService motivation) : UserControllerBase
{
    /// <summary>Today's screen: daily/weekly quests, Penalty Dungeon, goal quests, hidden quests, streak, bonus, effects, locks and the System message.</summary>
    [HttpGet("today")]
    public Task<TodayDto> Today(CancellationToken ct) => motivation.GetTodayAsync(ct);

    /// <summary>Claim today's login bonus (7-day calendar, restarts after a missed day).</summary>
    [HttpPost("daily-bonus")]
    public Task<ClaimBonusResult> ClaimBonus(CancellationToken ct) => motivation.ClaimBonusAsync(ct);

    /// <summary>Declare today a rest day: no Penalty Dungeon tomorrow and the streak is kept (limited per week).</summary>
    [HttpPost("rest-day")]
    public Task<TodayDto> RestDay(CancellationToken ct) => motivation.DeclareRestDayAsync(ct);

    /// <summary>J3 — last night's sleep in hours; 7+ gives Rested (+XP), under 5 gives Tired (−XP) for today.</summary>
    [HttpPut("sleep")]
    public Task<TodayDto> Sleep(SleepRequest request, CancellationToken ct) => motivation.LogSleepAsync(request, ct);

    /// <summary>H6 badge wall with tiers and current values.</summary>
    [HttpGet("achievements")]
    public Task<IReadOnlyList<AchievementDto>> Achievements(CancellationToken ct) => motivation.GetAchievementsAsync(ct);

    /// <summary>H8 sport chains with step progress.</summary>
    [HttpGet("chains")]
    public Task<IReadOnlyList<ChainDto>> Chains(CancellationToken ct) => motivation.GetChainsAsync(ct);

    /// <summary>F5 personal goals.</summary>
    [HttpGet("goals")]
    public Task<IReadOnlyList<GoalDto>> Goals(CancellationToken ct) => motivation.GetGoalsAsync(ct);

    [HttpPost("goals")]
    public Task<GoalDto> CreateGoal(CreateGoalRequest request, CancellationToken ct) => motivation.CreateGoalAsync(request, ct);

    [HttpDelete("goals/{id:guid}")]
    public async Task<IActionResult> CancelGoal(Guid id, CancellationToken ct)
    {
        await motivation.CancelGoalAsync(id, ct);
        return NoContent();
    }

    /// <summary>F3 — weekly report (Monday start). Defaults to this week.</summary>
    [HttpGet("report")]
    public Task<WeeklyReportDto> Report([FromQuery] DateOnly? week, CancellationToken ct) => motivation.GetWeeklyReportAsync(week, ct);

    /// <summary>H7 — activity calendar for the last N days (7-371).</summary>
    [HttpGet("calendar")]
    public Task<CalendarDto> Calendar([FromQuery] int days = 365, CancellationToken ct = default) => motivation.GetCalendarAsync(days, ct);
}

/// <summary>Spec §10 content management: quests, achievements, chains, combos, System messages and level locks.</summary>
[Route("api/admin/content/{type}")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminContentController(IContentService content) : AdminControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ContentDto>> List(string type, CancellationToken ct) => content.ListAsync(type, ct);

    /// <summary>Create a row. The spec is validated through its domain record (see GAME_DESIGN.md for the fields).</summary>
    [HttpPost]
    public Task<ContentDto> Create(string type, SaveContentRequest request, CancellationToken ct) => content.CreateAsync(type, request, ct);

    [HttpPut("{id:guid}")]
    public Task<ContentDto> Update(string type, Guid id, SaveContentRequest request, CancellationToken ct) => content.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(string type, Guid id, CancellationToken ct)
    {
        await content.DeleteAsync(id, ct);
        return NoContent();
    }
}

/// <summary>Stage 4 balance: quest counts, streak, daily bonus calendar, penalty rule, difficulty, effects, dawn/night, goals.</summary>
[Route("api/admin/settings/motivation-balance")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminMotivationBalanceController(Application.Settings.ISystemSettingsService settings) : AdminControllerBase
{
    [HttpGet]
    public Task<MotivationBalance> Get(CancellationToken ct) => settings.GetMotivationBalanceAsync(ct);

    [HttpPut]
    public Task<MotivationBalance> Update(MotivationBalance balance, CancellationToken ct) => settings.UpdateMotivationBalanceAsync(balance, ct);

    [HttpGet("defaults")]
    public MotivationBalance Defaults() => new();
}

/// <summary>Admin view of a user's quests, goals, currencies and difficulty (spec §10).</summary>
[Route("api/admin/users/{id:guid}/motivation")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminUserMotivationController(IMotivationService motivation) : AdminControllerBase
{
    [HttpGet]
    public Task<AdminMotivationDto> Get(Guid id, CancellationToken ct) => motivation.AdminGetAsync(id, ct);

    [HttpPost("clear-penalty")]
    public Task<AdminMotivationDto> ClearPenalty(Guid id, CancellationToken ct) => motivation.AdminClearPenaltyAsync(id, ct);

    /// <summary>Replace today's daily quests with a new pick.</summary>
    [HttpPost("reroll")]
    public Task<AdminMotivationDto> Reroll(Guid id, CancellationToken ct) => motivation.AdminRerollAsync(id, ct);

    /// <summary>Send XP, gold or diamonds (e.g. maintenance compensation). Audited.</summary>
    [HttpPost("grant")]
    public Task<AdminMotivationDto> Grant(Guid id, AdminGrantRequest request, CancellationToken ct) => motivation.AdminGrantAsync(id, request, ct);

    [HttpPut("difficulty")]
    public Task<AdminMotivationDto> Difficulty(Guid id, AdminDifficultyRequest request, CancellationToken ct) => motivation.AdminSetDifficultyAsync(id, request, ct);
}
