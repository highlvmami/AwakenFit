using AwakenFit.Application.Combat;
using AwakenFit.Domain.Combat;
using AwakenFit.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AwakenFit.Api.Controllers;

/// <summary>Stage 8 — combat (spec §7): gates (A3), weekly boss (A4), rank exam (A5), awakening (A6), skills (A7), titles (A9), codex (J6), events (J2).</summary>
[Route("api/combat")]
public sealed class CombatController(ICombatService combat) : UserControllerBase
{
    /// <summary>Rank, class, hero numbers, gates, this week's boss, the next exam, today's event and recent battles.</summary>
    [HttpGet("overview")]
    public Task<CombatOverviewDto> Overview(CancellationToken ct) => combat.GetOverviewAsync(ct);

    /// <summary>A3 — enters a gate; the battle is computed on the server and returned for replay.</summary>
    [HttpPost("gates/{key}/enter")]
    public Task<BattleDto> EnterGate(string key, CancellationToken ct) => combat.EnterGateAsync(key, ct);

    /// <summary>A4 — fights this week's boss.</summary>
    [HttpPost("boss/fight")]
    public Task<BattleDto> FightBoss(CancellationToken ct) => combat.FightBossAsync(ct);

    /// <summary>A5 — takes the promotion exam to the next rank.</summary>
    [HttpPost("exam")]
    public Task<BattleDto> Exam(CancellationToken ct) => combat.TakeExamAsync(ct);

    [HttpGet("battles")]
    public Task<IReadOnlyList<BattleSummaryDto>> Battles(CancellationToken ct) => combat.GetHistoryAsync(ct);

    [HttpGet("battles/{id:guid}")]
    public Task<BattleDto> Battle(Guid id, CancellationToken ct) => combat.GetBattleAsync(id, ct);

    [HttpGet("classes")]
    public Task<ClassesDto> Classes(CancellationToken ct) => combat.GetClassesAsync(ct);

    /// <summary>A6 — the awakening: picks (or later changes) the class.</summary>
    [HttpPost("awaken")]
    public Task<ClassesDto> Awaken(AwakenRequest request, CancellationToken ct) => combat.AwakenAsync(request.ClassKey, ct);

    [HttpGet("skills")]
    public Task<SkillTreeDto> Skills(CancellationToken ct) => combat.GetSkillsAsync(ct);

    /// <summary>A7 — spends one skill point.</summary>
    [HttpPost("skills/{key}/learn")]
    public Task<SkillTreeDto> Learn(string key, CancellationToken ct) => combat.LearnAsync(key, ct);

    /// <summary>A7 — active skills taken into battle, in order.</summary>
    [HttpPut("skills/equipped")]
    public Task<SkillTreeDto> Equip(EquipSkillsRequest request, CancellationToken ct) => combat.SetEquippedAsync(request.Skills, ct);

    [HttpGet("titles")]
    public Task<TitlesDto> Titles(CancellationToken ct) => combat.GetTitlesAsync(ct);

    /// <summary>A9 — wears an unlocked title (null takes it off).</summary>
    [HttpPut("title")]
    public Task<TitlesDto> SetTitle(SetTitleRequest request, CancellationToken ct) => combat.SetTitleAsync(request.Key, ct);

    [HttpGet("codex")]
    public Task<CodexDto> Codex(CancellationToken ct) => combat.GetCodexAsync(ct);

    /// <summary>J2 — today's random event once it has started (null when there is none).</summary>
    [HttpGet("event")]
    public Task<EventDto?> Event(CancellationToken ct) => combat.GetEventAsync(ct);

    [HttpPost("event/seen")]
    public Task<EventDto?> EventSeen(CancellationToken ct) => combat.MarkEventSeenAsync(ct);
}

/// <summary>Stage 8 admin: combat balance, the balance tester, the dashboard and per-user combat state. Changes are audited.</summary>
[Authorize(Roles = Roles.Admin)]
[Route("api/admin/combat")]
public sealed class AdminCombatController(ICombatService combat) : Admin.AdminControllerBase
{
    [HttpGet("dashboard")]
    public Task<CombatDashboardDto> Dashboard(CancellationToken ct) => combat.GetDashboardAsync(ct);

    [HttpGet("balance")]
    public Task<CombatBalance> Balance(CancellationToken ct) => combat.GetBalanceAsync(ct);

    [HttpPut("balance")]
    public Task<CombatBalance> SaveBalance(CombatBalance balance, CancellationToken ct) => combat.SaveBalanceAsync(balance, ct);

    [HttpGet("balance/defaults")]
    public CombatBalance Factory() => new();

    /// <summary>Runs a fight many times and reports the win rate (balance tester).</summary>
    [HttpPost("simulate")]
    public Task<SimulationDto> Simulate(SimulateRequest request, CancellationToken ct) => combat.SimulateAsync(request, ct);

    [HttpGet("/api/admin/users/{id:guid}/combat")]
    public Task<AdminCombatDto> User(Guid id, CancellationToken ct) => combat.AdminGetAsync(id, ct);

    [HttpPut("/api/admin/users/{id:guid}/combat")]
    public Task<AdminCombatDto> UpdateUser(Guid id, AdminCombatUpdate request, CancellationToken ct) => combat.AdminUpdateAsync(id, request, ct);
}
