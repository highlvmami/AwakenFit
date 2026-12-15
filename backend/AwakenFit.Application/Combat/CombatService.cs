using System.Collections.Concurrent;
using System.Text.Json;
using AwakenFit.Application.Auditing;
using AwakenFit.Application.Common;
using AwakenFit.Application.Economy;
using AwakenFit.Application.Motivation;
using AwakenFit.Application.Progression;
using AwakenFit.Application.Settings;
using AwakenFit.Domain;
using AwakenFit.Domain.Auditing;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Combat;
using AwakenFit.Domain.Economy;
using AwakenFit.Domain.Motivation;
using AwakenFit.Domain.Progression;
using AwakenFit.Domain.Social;
using Microsoft.EntityFrameworkCore;

namespace AwakenFit.Application.Combat;

public interface ICombatService
{
    Task<CombatOverviewDto> GetOverviewAsync(CancellationToken ct = default);
    Task<BattleDto> EnterGateAsync(string gateKey, CancellationToken ct = default);
    Task<BattleDto> FightBossAsync(CancellationToken ct = default);
    Task<BattleDto> TakeExamAsync(CancellationToken ct = default);
    Task<BattleDto> GetBattleAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<BattleSummaryDto>> GetHistoryAsync(CancellationToken ct = default);

    Task<ClassesDto> GetClassesAsync(CancellationToken ct = default);
    Task<ClassesDto> AwakenAsync(string classKey, CancellationToken ct = default);
    Task<SkillTreeDto> GetSkillsAsync(CancellationToken ct = default);
    Task<SkillTreeDto> LearnAsync(string skillKey, CancellationToken ct = default);
    Task<SkillTreeDto> SetEquippedAsync(IReadOnlyList<string> skills, CancellationToken ct = default);
    Task<TitlesDto> GetTitlesAsync(CancellationToken ct = default);
    Task<TitlesDto> SetTitleAsync(string? key, CancellationToken ct = default);
    Task<CodexDto> GetCodexAsync(CancellationToken ct = default);
    Task<EventDto?> GetEventAsync(CancellationToken ct = default);
    Task<EventDto?> MarkEventSeenAsync(CancellationToken ct = default);
    /// <summary>Today's event of any user (scheduled notifications); rolls it if needed, never reveals it early.</summary>
    Task<EventDto?> EventForUserAsync(Guid userId, CancellationToken ct = default);

    Task<CombatBalance> GetBalanceAsync(CancellationToken ct = default);
    Task<CombatBalance> SaveBalanceAsync(CombatBalance balance, CancellationToken ct = default);
    Task<CombatDashboardDto> GetDashboardAsync(CancellationToken ct = default);
    Task<AdminCombatDto> AdminGetAsync(Guid userId, CancellationToken ct = default);
    Task<AdminCombatDto> AdminUpdateAsync(Guid userId, AdminCombatUpdate request, CancellationToken ct = default);
    Task<SimulationDto> SimulateAsync(SimulateRequest request, CancellationToken ct = default);

    /// <summary>D4 — the PvP screen: rating, tier, suggested opponents and recent duels.</summary>
    Task<AwakenFit.Application.Competition.PvpOverviewDto> GetPvpAsync(CancellationToken ct = default);
    Task<AwakenFit.Application.Competition.DuelResultDto> DuelAsync(AwakenFit.Application.Competition.DuelRequest request, CancellationToken ct = default);
}

/// <summary>
/// Stage 8 — spec §7 combat and the Solo Leveling systems: gates (A3), the weekly boss (A4), rank exams (A5), awakening
/// and classes (A6), the skill tree (A7), titles (A9), the codex (J6) and random events (J2). Battles are computed on the
/// server from the hunter's real stats; rewards join the progression ledger as sticky grants.
/// </summary>
public sealed partial class CombatService(
    IAppDbContext db,
    ICurrentUser user,
    IClock clock,
    ISystemSettingsService settings,
    IContentService content,
    IProgressionService progression,
    IGearService gear,
    ICombatBonusService bonuses,
    IAuditService audit,
    AwakenFit.Application.Feed.IFeedPublisher feed,
    IUserDirectory users,
    AwakenFit.Application.Social.ISocialService social,
    AwakenFit.Application.Social.IFriendGraph friendGraph,
    AwakenFit.Application.Notifications.INotifier notifier) : ICombatService
{
    private const string HeroId = "hero";
    private const int ChanceRuns = 40;
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> Locks = new();
    private static readonly JsonSerializerOptions Json = ContentService.Json;

    private static async Task<T> Locked<T>(Guid uid, Func<Task<T>> work, CancellationToken ct)
    {
        var gate = Locks.GetOrAdd(uid, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try { return await work(); }
        finally { gate.Release(); }
    }

    /// <summary>Everything a fight or a screen needs about one hunter, read once.</summary>
    private sealed record Ctx(
        Guid UserId,
        UserCombat State,
        ProgressDto Progress,
        ActivitySnapshot Activity,
        CombatCatalog Catalog,
        CombatBalance Balance,
        int DawnHour,
        int NightHour,
        GearState Gear,
        List<Battle> Today,
        int BossWins)
    {
        public DateOnly Day => Activity.Today;
        public int Level => Progress.Level;
    }

    private async Task<Ctx> LoadAsync(Guid uid, CancellationToken ct)
    {
        var state = await EnsureStateAsync(uid, ct);
        var progress = await progression.GetForUserAsync(uid, ct);
        var activity = await progression.GetActivityAsync(uid, ct);
        var mb = await settings.GetMotivationBalanceAsync(ct);
        var today = activity.Today;
        var battles = await db.Battles.AsNoTracking().Where(x => x.UserId == uid && x.Day == today).ToListAsync(ct);
        var bossWins = await db.RewardGrants.CountAsync(g => g.UserId == uid && g.Kind == GrantKinds.Boss, ct);
        return new Ctx(uid, state, progress, activity, await bonuses.CatalogAsync(ct), await settings.GetCombatAsync(ct), mb.TimeOfDay.DawnHour,
            mb.TimeOfDay.NightHour, await gear.ReadAsync(uid, progress.TotalXp, ct), battles, bossWins);
    }

    private async Task<UserCombat> EnsureStateAsync(Guid uid, CancellationToken ct)
    {
        var state = await db.UserCombats.FirstOrDefaultAsync(c => c.UserId == uid, ct);
        if (state is not null) return state;
        state = UserCombat.Create(uid, clock.UtcNow);
        db.UserCombats.Add(state);
        await db.SaveChangesAsync(ct);
        return state;
    }

    // ================================================================================================ overview

    public async Task<CombatOverviewDto> GetOverviewAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var ev = await GetEventAsync(ct);
        var c = await LoadAsync(uid, ct);
        var hero = Hero(c);
        var potions = Potions(c);
        var heroDto = HeroDto(c, hero, potions);

        var gates = c.Catalog.GateOrder.Select(k => GateDto(c, k, hero, potions.Bag)).ToList();
        var boss = BossDto(c, hero, potions.Bag);
        var exam = ExamDto(c, hero, potions.Bag);
        var recent = await db.Battles.AsNoTracking().Where(x => x.UserId == uid).OrderByDescending(x => x.CreatedAt).Take(8).ToListAsync(ct);
        var cls = c.State.ClassKey is { } ck && c.Catalog.Classes.TryGetValue(ck, out var cs) ? cs : null;
        var title = c.State.Title is { } tk && c.Catalog.Titles.TryGetValue(tk, out var ts) ? ts : null;
        return new CombatOverviewDto(c.State.Rank, HunterRanks.Next(c.State.Rank), c.Level, cls is null ? null : c.State.ClassKey, cls?.Name, cls?.Icon,
            cls?.Color, cls is null && c.Level >= c.Balance.AwakeningLevel && c.Catalog.Classes.Count > 0, c.Balance.AwakeningLevel,
            title is null ? null : c.State.Title, title?.Name, title?.Icon, FreeSkillPoints(c), c.BossWins, heroDto, gates, boss, exam, ev,
            recent.Select(b => Summary(b, c.Catalog)).ToList(), await PerksAsync(c, ct));
    }

    private async Task<RankPerksDto> PerksAsync(Ctx c, CancellationToken ct)
    {
        var passed = await PassedExamsAsync(c.UserId, ct);
        var boost = RankPerkRules.ActiveBoost(c.Balance.RankPerks, passed, clock.UtcNow, c.Balance.RankBoostHours);
        var next = HunterRanks.Next(c.State.Rank);
        return new RankPerksDto(RankPerkRules.For(c.Balance.RankPerks, c.State.Rank), next is null ? null : RankPerkRules.For(c.Balance.RankPerks, next),
            c.Balance.RankPerks.OrderBy(p => HunterRanks.Index(p.Rank)).ToList(), boost?.Kind, boost?.EndsAt, c.Balance.RankBoostFactor);
    }

    private async Task<List<(string Rank, DateTimeOffset At)>> PassedExamsAsync(Guid uid, CancellationToken ct) =>
        (await db.Battles.AsNoTracking().Where(x => x.UserId == uid && x.Kind == BattleKinds.Exam && x.Won).Select(x => new { x.SourceKey, x.CreatedAt }).ToListAsync(ct))
        .Select(x => (x.SourceKey, x.CreatedAt)).ToList();

    // ================================================================================================ hero

    private sealed record PotionPick(PotionBag Bag, List<(InventoryItem Row, double Amount)> Hp, List<(InventoryItem Row, double Amount)> Mp);

    /// <summary>J4 — the strongest HP and MP potions in the bag, up to the per-battle limit of each kind.</summary>
    private static PotionPick Potions(Ctx c)
    {
        List<(InventoryItem, double)> Pick(EffectType type)
        {
            var list = new List<(InventoryItem, double)>();
            var rows = c.Gear.Items
                .Select(i => (Row: i, Spec: c.Gear.Catalog.TryGetValue(i.ItemKey, out var s) ? s : null))
                .Where(x => x.Spec?.Effect?.Type == type && c.Level >= x.Spec.MinLevel)
                .OrderByDescending(x => x.Spec!.Effect!.Amount).ToList();
            foreach (var (row, spec) in rows)
                for (var i = 0; i < row.Quantity && list.Count < c.Balance.MaxPotionsPerBattle; i++) list.Add((row, spec!.Effect!.Amount));
            return list;
        }
        var hp = Pick(EffectType.HpPotion);
        var mp = Pick(EffectType.MpPotion);
        return new PotionPick(new PotionBag(hp.Count, hp.Count == 0 ? 0 : Math.Round(hp.Average(x => x.Item2), 1), mp.Count,
            mp.Count == 0 ? 0 : Math.Round(mp.Average(x => x.Item2), 1)), hp, mp);
    }

    private static double D(ProgressDto p, string key) => p.Derived.FirstOrDefault(d => d.Key == key)?.Value ?? 0;

    private static Combatant HeroFrom(ProgressDto p, IReadOnlyList<CombatSkill> skills) => new()
    {
        Key = HeroId, Name = HeroId, Icon = "🗡️", MaxHp = D(p, "maxHp"), MaxMp = D(p, "maxMp"), Damage = D(p, "physicalDamage"),
        Defense = D(p, "defense"), HitRate = D(p, "hitRate"), DodgeRate = D(p, "dodgeRate"), CritChance = D(p, "critChance"),
        CritDamage = D(p, "critDamage"), AttackSpeed = Math.Max(0.1, D(p, "attackSpeed")), DamageReduction = D(p, "damageReduction"),
        HpRegen = D(p, "hpRegen"), MpRegen = D(p, "mpRegen"), Skills = skills,
    };

    private static Combatant Hero(Ctx c, bool perks = true)
    {
        var hero = HeroFrom(c.Progress, HeroSkills(c).Select(s => s.Skill).ToList());
        if (!perks) return hero;
        var perk = RankPerkRules.For(c.Balance.RankPerks, c.State.Rank);
        return hero with
        {
            MaxHp = hero.MaxHp * (1 + perk.HpPct / 100), Damage = hero.Damage * (1 + perk.DamagePct / 100), CritChance = hero.CritChance + perk.LuckPct,
        };
    }

    private static List<(CombatSkill Skill, SkillSpec Spec, int Level)> HeroSkills(Ctx c)
    {
        var list = new List<(CombatSkill, SkillSpec, int)>();
        foreach (var key in c.State.Equipped.Take(c.Balance.MaxEquippedSkills))
        {
            if (!c.Catalog.Skills.TryGetValue(key, out var s) || s.Kind != SkillKind.Active) continue;
            if (s.Class is not null && s.Class != c.State.ClassKey) continue;
            if (!c.State.Skills.TryGetValue(key, out var lvl) || lvl <= 0) continue;
            var amount = SkillRules.Amount(s, lvl, D(c.Progress, "skillDamage"), D(c.Progress, "physicalDamage"));
            list.Add((new CombatSkill(key, s.Effect, s.MpCost, amount, s.Cooldown), s, lvl));
        }
        return list;
    }

    private static HeroDto HeroDto(Ctx c, Combatant hero, PotionPick potions) => new(
        Unit(hero, HeroId, HeroId, new LocalizedText("Avcı", "Hunter"), c.State.Rank, false),
        hero.HpRegen, hero.MpRegen,
        HeroSkills(c).Select(s => new CombatSkillDto(s.Skill.Key, s.Spec.Name, s.Spec.Icon, s.Spec.Effect, s.Level, s.Skill.MpCost, s.Skill.Amount,
            s.Skill.Cooldown)).ToList(),
        potions.Bag.HpPotions, potions.Bag.HpAmount, potions.Bag.MpPotions, potions.Bag.MpAmount, c.Balance.MaxPotionsPerBattle);

    private static UnitDto Unit(Combatant u, string id, string key, LocalizedText name, string? rank, bool boss) => new(id, key, name, u.Icon, rank,
        Math.Round(u.MaxHp, 1), Math.Round(u.MaxMp, 1), Math.Round(u.Damage, 1), Math.Round(u.Defense, 1), Math.Round(u.HitRate, 1),
        Math.Round(u.DodgeRate, 1), Math.Round(u.CritChance, 1), Math.Round(u.AttackSpeed, 2), boss);

    // ================================================================================================ enemies

    /// <summary>Waves of combatants with unique log names ("w1-2") and their display units.</summary>
    private sealed record Lineup(List<IReadOnlyList<Combatant>> Waves, List<IReadOnlyList<UnitDto>> Units);

    private static Lineup Build(IReadOnlyList<IReadOnlyList<(string Key, bool Boss)>> waves, CombatCatalog cat, BossSpec? bossSpec = null,
        string? bossKey = null)
    {
        var fighters = new List<IReadOnlyList<Combatant>>();
        var units = new List<IReadOnlyList<UnitDto>>();
        for (var w = 0; w < waves.Count; w++)
        {
            var f = new List<Combatant>();
            var u = new List<UnitDto>();
            for (var i = 0; i < waves[w].Count; i++)
            {
                var (key, isBoss) = waves[w][i];
                MonsterSpec? spec = isBoss && bossSpec is not null && key == bossKey ? bossSpec.AsMonster() : cat.Monsters.GetValueOrDefault(key);
                if (spec is null) continue;
                var id = $"w{w + 1}-{i + 1}";
                var unit = Combatant.FromMonster(key, spec, id);
                f.Add(unit);
                u.Add(Unit(unit, id, key, spec.Name, spec.Rank, isBoss));
            }
            if (f.Count == 0) continue;
            fighters.Add(f);
            units.Add(u);
        }
        return new Lineup(fighters, units);
    }

    private static Lineup GateLineup(GateSpec g, CombatCatalog cat)
    {
        // A dungeon is three waves: two of monsters, then the boss alone. Older gates with more waves keep their first two.
        var hasBoss = !string.IsNullOrWhiteSpace(g.Boss);
        var waves = g.Waves.Take(hasBoss ? 2 : g.Waves.Count).Select(w => (IReadOnlyList<(string, bool)>)w.Select(k => (k, false)).ToList()).ToList();
        if (hasBoss) waves.Add([(g.Boss, true)]);
        return Build(waves, cat);
    }

    private static int RankEntries(Ctx c, string rank) =>
        c.Today.Count(x => x.Kind == BattleKinds.Gate && c.Catalog.Gates.TryGetValue(x.SourceKey, out var g) && g.Rank == rank);

    private static int RankEntriesMax(Ctx c, string rank) =>
        (c.Balance.DungeonEntriesPerDay.TryGetValue(rank, out var n) ? n : 3) + RankPerkRules.For(c.Balance.RankPerks, c.State.Rank).ExtraEntries;

    private static Lineup BossLineup(string key, BossSpec b, CombatCatalog cat)
    {
        var waves = new List<IReadOnlyList<(string, bool)>>();
        if (b.Minions.Count > 0) waves.Add(b.Minions.Select(m => (m, false)).ToList());
        waves.Add([(key, true)]);
        return Build(waves, cat, b, key);
    }

    private static Lineup ExamLineup(RankExam e, CombatCatalog cat) => Build([[(e.Boss, true)]], cat);

    private static double Chance(Combatant hero, Lineup l, PotionBag potions, CombatBalance b) =>
        l.Waves.Count == 0 ? 0 : CombatEngine.WinRate(hero, l.Waves, potions, b.Rules, ChanceRuns);

    private RequirementDto Requirement(TrainingRequirement r, Ctx c)
    {
        var progress = Requirements.Progress(r, c.Activity.Facts, c.Day, c.DawnHour, c.NightHour);
        return new RequirementDto(r.Metric, r.Filter, r.Target, r.Days, progress, progress >= r.Target - 1e-9);
    }

    // ================================================================================================ A3 gates

    private static int MaxGateAttempts(GateSpec g, CombatBalance b) => g.DailyClears + b.GateExtraAttempts;

    private string? GateBlock(Ctx c, string key, GateSpec g)
    {
        if (c.Level < g.MinLevel) return "GATE_LEVEL";
        if (DungeonRanks.Index(c.State.Rank) < DungeonRanks.Index(g.Rank) - 1) return "GATE_RANK";
        var today = c.Today.Where(x => x.Kind == BattleKinds.Gate && x.SourceKey == key).ToList();
        if (today.Count(x => x.Won) >= g.DailyClears) return "GATE_CLEARED";
        if (today.Count >= MaxGateAttempts(g, c.Balance)) return "GATE_ATTEMPTS";
        if (RankEntries(c, g.Rank) >= RankEntriesMax(c, g.Rank)) return "GATE_RANK_LIMIT";
        if (!Requirements.Met(g.Requirement, c.Activity.Facts, c.Day, c.DawnHour, c.NightHour)) return "GATE_REQUIREMENT";
        return null;
    }

    private GateDto GateDto(Ctx c, string key, Combatant hero, PotionBag potions)
    {
        var g = c.Catalog.Gates[key];
        var lineup = GateLineup(g, c.Catalog);
        var today = c.Today.Where(x => x.Kind == BattleKinds.Gate && x.SourceKey == key).ToList();
        return new GateDto(key, g.Name, g.Description, g.Icon, g.Rank, g.MinLevel, Requirement(g.Requirement, c), lineup.Units, g.Reward, g.DailyClears,
            today.Count(x => x.Won), today.Count, MaxGateAttempts(g, c.Balance), GateBlock(c, key, g), Chance(hero, lineup, potions, c.Balance),
            Math.Max(0, RankEntriesMax(c, g.Rank) - RankEntries(c, g.Rank)), RankEntriesMax(c, g.Rank));
    }

    public Task<BattleDto> EnterGateAsync(string gateKey, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        return Locked(uid, async () =>
        {
            var c = await LoadAsync(uid, ct);
            if (!c.Catalog.Gates.TryGetValue(gateKey, out var g)) throw new NotFoundException("Gate not found");
            if (GateBlock(c, gateKey, g) is { } block) throw new DomainException("This gate cannot be entered now", block);
            var clears = c.Today.Count(x => x.Kind == BattleKinds.Gate && x.SourceKey == gateKey && x.Won);
            return await FightAsync(c, BattleKinds.Gate, gateKey, g.Name, g.Icon, GateLineup(g, c.Catalog), won =>
                won ? (GrantKinds.Gate, $"{gateKey}|{c.Day:yyyy-MM-dd}|{clears + 1}", g.Reward) : null, ct);
        }, ct);
    }

    // ================================================================================================ A4 weekly boss

    private (string Key, BossSpec Spec)? WeeklyBossOf(Ctx c) =>
        WeeklyBoss.Pick(c.Catalog.BossPool, c.Day) is { } k && c.Catalog.Bosses.TryGetValue(k, out var s) ? (k, s) : null;

    private async Task<bool> WonBossThisWeekAsync(Guid uid, string week, CancellationToken ct) =>
        await db.Battles.AnyAsync(x => x.UserId == uid && x.Kind == BattleKinds.Boss && x.Week == week && x.Won, ct);

    private static string? BossBlock(Ctx c, BossSpec b)
    {
        if (c.Level < b.MinLevel) return "BOSS_LEVEL";
        if (c.Balance.BossNeedsWorkoutThisWeek && !c.Activity.Facts.Any(f => f.Day >= Calendar.WeekStart(c.Day))) return "BOSS_WORKOUT";
        if (c.Today.Count(x => x.Kind == BattleKinds.Boss) >= c.Balance.BossAttemptsPerDay) return "BOSS_ATTEMPTS";
        return null;
    }

    private BossDto? BossDto(Ctx c, Combatant hero, PotionBag potions)
    {
        if (WeeklyBossOf(c) is not { } pick) return null;
        var (key, b) = pick;
        var lineup = BossLineup(key, b, c.Catalog);
        var week = Calendar.IsoWeek(c.Day);
        var bossUnit = lineup.Units.Last().Last();
        var minions = lineup.Units.Count > 1 ? lineup.Units[0] : [];
        // Week winners are known from today's rows only if they won today; the overview asks the database.
        var wonThisWeek = db.Battles.AsNoTracking().Any(x => x.UserId == c.UserId && x.Kind == BattleKinds.Boss && x.Week == week && x.Won);
        return new BossDto(key, b.Name, b.Description, b.Icon, b.Rank, b.MinLevel, bossUnit, minions, b.Reward, week,
            Calendar.WeekStart(c.Day).AddDays(6), c.Today.Count(x => x.Kind == BattleKinds.Boss), c.Balance.BossAttemptsPerDay, wonThisWeek,
            c.Activity.Facts.Any(f => f.Day >= Calendar.WeekStart(c.Day)), BossBlock(c, b), Chance(hero, lineup, potions, c.Balance));
    }

    public Task<BattleDto> FightBossAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        return Locked(uid, async () =>
        {
            var c = await LoadAsync(uid, ct);
            if (WeeklyBossOf(c) is not { } pick) throw new DomainException("No boss this week", "BOSS_NONE");
            var (key, b) = pick;
            if (BossBlock(c, b) is { } block) throw new DomainException("The boss cannot be fought now", block);
            var week = Calendar.IsoWeek(c.Day);
            var first = !await WonBossThisWeekAsync(uid, week, ct);
            // The reward (and its skill point) comes with the first win of the week.
            return await FightAsync(c, BattleKinds.Boss, key, b.Name, b.Icon, BossLineup(key, b, c.Catalog), won =>
                won && first ? (GrantKinds.Boss, $"{key}|{week}", b.Reward) : null, ct);
        }, ct);
    }

    // ================================================================================================ A5 rank exam

    private static RankExam? NextExam(Ctx c) =>
        HunterRanks.Next(c.State.Rank) is { } next ? c.Balance.Exams.FirstOrDefault(e => e.Rank == next) : null;

    private static string? ExamBlock(Ctx c, RankExam e)
    {
        if (!c.Catalog.Monsters.ContainsKey(e.Boss)) return "EXAM_NONE";
        if (c.Level < e.MinLevel) return "EXAM_LEVEL";
        if (c.Today.Count(x => x.Kind == BattleKinds.Exam) >= c.Balance.ExamAttemptsPerDay) return "EXAM_ATTEMPTS";
        if (!Requirements.Met(e.Requirement, c.Activity.Facts, c.Day, c.DawnHour, c.NightHour)) return "EXAM_REQUIREMENT";
        return null;
    }

    private ExamDto? ExamDto(Ctx c, Combatant hero, PotionBag potions)
    {
        if (NextExam(c) is not { } e || !c.Catalog.Monsters.ContainsKey(e.Boss)) return null;
        var lineup = ExamLineup(e, c.Catalog);
        return new ExamDto(e.Rank, e.MinLevel, Requirement(e.Requirement, c), lineup.Units[0][0], e.Reward,
            c.Today.Count(x => x.Kind == BattleKinds.Exam), c.Balance.ExamAttemptsPerDay, ExamBlock(c, e), Chance(hero, lineup, potions, c.Balance));
    }

    public Task<BattleDto> TakeExamAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        return Locked(uid, async () =>
        {
            var c = await LoadAsync(uid, ct);
            if (NextExam(c) is not { } e) throw new DomainException("There is no exam to take", "EXAM_NONE");
            if (ExamBlock(c, e) is { } block) throw new DomainException("The exam cannot be taken now", block);
            var boss = c.Catalog.Monsters[e.Boss];
            return await FightAsync(c, BattleKinds.Exam, e.Rank, boss.Name, boss.Icon, ExamLineup(e, c.Catalog), won =>
                won ? (GrantKinds.Exam, e.Rank, e.Reward) : null, ct, rankUp: e.Rank);
        }, ct);
    }

    // ================================================================================================ the fight

    private sealed record Replay(LocalizedText Name, string Icon, UnitDto Hero, List<IReadOnlyList<UnitDto>> Waves, IReadOnlyList<CombatEvent> Log,
        int HpPotionsUsed, int MpPotionsUsed, Reward? Reward, string? RankUp, Dictionary<string, SkillLabelDto> Skills);

    private async Task<BattleDto> FightAsync(Ctx c, string kind, string source, LocalizedText name, string icon, Lineup lineup,
        Func<bool, (string Kind, string Key, Reward Reward)?> rewardFor, CancellationToken ct, string? rankUp = null)
    {
        if (lineup.Waves.Count == 0) throw new DomainException("This fight has no enemies", "COMBAT_EMPTY");
        var now = clock.UtcNow;
        var hero = Hero(c);
        var potions = Potions(c);
        var seed = Random.Shared.Next(1, int.MaxValue);
        var result = CombatEngine.Run(hero, lineup.Waves, potions.Bag, c.Balance.Rules, seed);

        // J4 — only the potions that were drunk leave the bag.
        void Consume(List<(InventoryItem Row, double Amount)> picked, int used)
        {
            foreach (var group in picked.Take(used).GroupBy(p => p.Row.Id))
            {
                var row = db.InventoryItems.Local.FirstOrDefault(i => i.Id == group.Key) ?? db.InventoryItems.Attach(group.First().Row).Entity;
                if (row.Take(group.Count())) db.InventoryItems.Remove(row);
            }
        }
        Consume(potions.Hp, result.HpPotionsUsed);
        Consume(potions.Mp, result.MpPotionsUsed);

        var grant = rewardFor(result.Won);
        if (grant is { } gr) db.RewardGrants.Add(RewardGrant.Create(c.UserId, gr.Kind, null, gr.Key, gr.Reward, c.Day, now));
        var promoted = result.Won && rankUp is not null;
        if (promoted)
        {
            var state = await db.UserCombats.FirstAsync(x => x.UserId == c.UserId, ct);
            state.SetRank(rankUp!, now);
            // The one-time rank chest, together with the rank's bonus reward.
            var perk = RankPerkRules.For(c.Balance.RankPerks, rankUp);
            if (!string.IsNullOrEmpty(perk.Chest) || perk.Bonus.Gold > 0 || perk.Bonus.Diamonds > 0 || perk.Bonus.Items.Count > 0)
            {
                var chest = new Reward { Gold = perk.Bonus.Gold, Diamonds = perk.Bonus.Diamonds, Xp = perk.Bonus.Xp, Stats = perk.Bonus.Stats,
                    BonusPoints = perk.Bonus.BonusPoints, Items = new Dictionary<string, int>(perk.Bonus.Items) };
                if (!string.IsNullOrEmpty(perk.Chest)) chest.Items[perk.Chest] = chest.Items.GetValueOrDefault(perk.Chest) + 1;
                db.RewardGrants.Add(RewardGrant.Create(c.UserId, GrantKinds.RankChest, null, rankUp!, chest, c.Day, now));
            }
        }

        // J6 — defeated monsters, and the gate or boss itself on a win.
        var found = result.Defeated.Distinct().Select(k => (CodexKinds.Monster, k)).ToList();
        if (result.Won && kind == BattleKinds.Gate) found.Add((CodexKinds.Gate, source));
        if (result.Won && kind == BattleKinds.Boss) found.Add((CodexKinds.Boss, source));
        await AddCodexAsync(c.UserId, found, now, ct);

        // D6 — rank promotions and boss kills go to the friends' feed.
        if (promoted)
            await feed.PublishAsync(c.UserId, FeedKinds.RankUp, $"rank:{rankUp}", new Dictionary<string, string> { ["rank"] = rankUp! }, now, null, ct);
        if (result.Won && kind == BattleKinds.Boss)
            await feed.PublishAsync(c.UserId, FeedKinds.Boss, $"boss:{Calendar.IsoWeek(c.Day)}", new Dictionary<string, string>
            {
                ["boss"] = source, ["nameTr"] = name.Tr, ["nameEn"] = name.En ?? name.Tr, ["icon"] = icon,
            }, now, null, ct);

        var skills = HeroSkills(c).ToDictionary(s => s.Skill.Key, s => new SkillLabelDto(s.Spec.Name, s.Spec.Icon));
        var heroUnit = Unit(hero, HeroId, HeroId, new LocalizedText("Avcı", "Hunter"), promoted ? rankUp : c.State.Rank, false);
        var replay = new Replay(name, icon, heroUnit, lineup.Units, result.Log, result.HpPotionsUsed, result.MpPotionsUsed, grant?.Reward,
            promoted ? rankUp : null, skills);
        var battle = Battle.Create(c.UserId, kind, source, seed, result.Won, result.Turns, c.Day, Calendar.IsoWeek(c.Day),
            JsonSerializer.Serialize(replay, Json), grant is not null, now);
        db.Battles.Add(battle);
        await db.SaveChangesAsync(ct);
        if (grant is not null) await progression.RebuildAsync(c.UserId, now, ct);
        return ToDto(battle, replay);
    }

    private async Task AddCodexAsync(Guid uid, IEnumerable<(string Kind, string Key)> found, DateTimeOffset now, CancellationToken ct)
    {
        var list = found.Distinct().ToList();
        if (list.Count == 0) return;
        var have = (await db.CodexEntries.AsNoTracking().Where(x => x.UserId == uid).Select(x => new { x.Kind, x.Key }).ToListAsync(ct))
            .Select(x => (x.Kind, x.Key)).ToHashSet();
        foreach (var f in list.Where(f => !have.Contains(f))) db.CodexEntries.Add(CodexEntry.Create(uid, f.Kind, f.Key, now));
    }

    private static BattleDto ToDto(Battle b, Replay r) => new(b.Id, b.Kind, b.SourceKey, r.Name, r.Icon, b.Won, b.Turns, b.CreatedAt, r.Hero, r.Waves,
        r.Log, r.HpPotionsUsed, r.MpPotionsUsed, r.Reward, r.RankUp, r.Skills);

    private static Replay? Read(Battle b)
    {
        try { return JsonSerializer.Deserialize<Replay>(b.Data, Json); }
        catch (JsonException) { return null; }
    }

    private static BattleSummaryDto Summary(Battle b, CombatCatalog cat)
    {
        var (name, icon) = b.Kind switch
        {
            BattleKinds.Gate when cat.Gates.TryGetValue(b.SourceKey, out var g) => (g.Name, g.Icon),
            BattleKinds.Boss when cat.Bosses.TryGetValue(b.SourceKey, out var x) => (x.Name, x.Icon),
            BattleKinds.Exam => (new LocalizedText($"{b.SourceKey} rütbe sınavı", $"{b.SourceKey}-rank exam"), "🎖️"),
            BattleKinds.Pvp => (new LocalizedText("Düello", "Duel"), "⚔️"),
            _ => (new LocalizedText(b.SourceKey), "⚔️"),
        };
        return new BattleSummaryDto(b.Id, b.Kind, b.SourceKey, name, icon, b.Won, b.Turns, b.CreatedAt, b.Rewarded);
    }

    public async Task<BattleDto> GetBattleAsync(Guid id, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        // D4 — the defender of a duel may watch it too.
        var b = await db.Battles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && (x.UserId == uid
            || (x.Kind == BattleKinds.Pvp && db.PvpMatches.Any(m => m.BattleId == x.Id && m.DefenderId == uid))), ct)
            ?? throw new NotFoundException("Battle not found");
        var r = Read(b) ?? throw new NotFoundException("Battle replay is not available");
        return ToDto(b, r);
    }

    public async Task<IReadOnlyList<BattleSummaryDto>> GetHistoryAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var cat = await bonuses.CatalogAsync(ct);
        var rows = await db.Battles.AsNoTracking().Where(x => x.UserId == uid).OrderByDescending(x => x.CreatedAt).Take(50).ToListAsync(ct);
        return rows.Select(b => Summary(b, cat)).ToList();
    }

    // ================================================================================================ A6 awakening

    public async Task<ClassesDto> GetClassesAsync(CancellationToken ct = default)
    {
        var c = await LoadAsync(user.RequireUserId(), ct);
        return ClassesDto(c);
    }

    private static ClassesDto ClassesDto(Ctx c)
    {
        var stats = c.Progress.Stats.ToDictionary(s => s.Code, s => s.Training + s.Allocated);
        var ranked = Classes.Recommend(c.Catalog.Classes.Select(kv => (kv.Key, kv.Value)), stats);
        var best = ranked.FirstOrDefault().Key;
        var current = c.State.ClassKey is { } k && c.Catalog.Classes.ContainsKey(k) ? k : null;
        return new ClassesDto(current, c.Level >= c.Balance.AwakeningLevel, c.Balance.AwakeningLevel, c.Level,
            current is null ? 0 : c.Balance.ClassChangeDiamonds, c.Progress.Diamonds,
            ranked.Select(r =>
            {
                var s = c.Catalog.Classes[r.Key];
                return new ClassDto(r.Key, s.Name, s.Description, s.Icon, s.Color, s.Primary, s.Stats, s.Bonuses, r.Score, r.Key == best);
            }).ToList());
    }

    public Task<ClassesDto> AwakenAsync(string classKey, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        return Locked(uid, async () =>
        {
            var c = await LoadAsync(uid, ct);
            if (!c.Catalog.Classes.ContainsKey(classKey)) throw new DomainException("Unknown class", "CLASS_UNKNOWN");
            if (c.Level < c.Balance.AwakeningLevel) throw new DomainException("Awakening needs a higher level", "CLASS_LEVEL");
            var state = await db.UserCombats.FirstAsync(x => x.UserId == uid, ct);
            if (state.ClassKey == classKey) throw new DomainException("This is already your class", "CLASS_SAME");
            var now = clock.UtcNow;
            if (state.ClassKey is not null && c.Catalog.Classes.ContainsKey(state.ClassKey) && c.Balance.ClassChangeDiamonds > 0)
            {
                // A class change costs diamonds and refunds the old class' skills (their points return).
                var p = await db.UserProgress.FirstAsync(x => x.UserId == uid, ct);
                if (p.Diamonds < c.Balance.ClassChangeDiamonds) throw new DomainException("Not enough diamonds", "WALLET_NOT_ENOUGH");
                db.WalletTransactions.Add(WalletTransaction.Create(uid, 0, -c.Balance.ClassChangeDiamonds, WalletReasons.ClassChange, classKey, 1, c.Day, now));
                p.SetWallet(p.Gold, p.Diamonds - c.Balance.ClassChangeDiamonds);
            }
            var classSkills = state.Skills.Keys.Where(k => c.Catalog.Skills.TryGetValue(k, out var s) && s.Class is not null && s.Class != classKey).ToList();
            state.Forget(classSkills, now);
            state.Awaken(classKey, now);
            await db.SaveChangesAsync(ct);
            return ClassesDto(await LoadAsync(uid, ct));
        }, ct);
    }

    // ================================================================================================ A7 skills

    private static (int Earned, SkillPointSourcesDto Sources) EarnedPoints(Ctx c)
    {
        var b = c.Balance;
        var sources = new SkillPointSourcesDto(c.Level / b.LevelsPerSkillPoint, HunterRanks.Index(c.State.Rank) * b.SkillPointsPerRank,
            c.BossWins * b.SkillPointsPerBossWin);
        return (SkillRules.Earned(c.Level, c.State.Rank, c.BossWins, b), sources);
    }

    private static int FreeSkillPoints(Ctx c) => Math.Max(0, EarnedPoints(c).Earned - SkillRules.Spent(c.State.Skills));

    public async Task<SkillTreeDto> GetSkillsAsync(CancellationToken ct = default) => SkillTree(await LoadAsync(user.RequireUserId(), ct));

    private static SkillTreeDto SkillTree(Ctx c)
    {
        var (earned, sources) = EarnedPoints(c);
        var spent = SkillRules.Spent(c.State.Skills);
        var free = Math.Max(0, earned - spent);
        var sd = D(c.Progress, "skillDamage");
        var pd = D(c.Progress, "physicalDamage");
        var skills = c.Catalog.Skills
            .Where(kv => kv.Value.Class is null || kv.Value.Class == c.State.ClassKey)
            .OrderBy(kv => kv.Value.Class is null ? 0 : 1).ThenBy(kv => kv.Value.Tier).ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv =>
            {
                var s = kv.Value;
                var lvl = c.State.Skills.TryGetValue(kv.Key, out var l) ? l : 0;
                return new SkillDto(kv.Key, s.Name, s.Description, s.Icon, s.Class, s.Kind, s.Tier, s.Requires, s.MaxLevel, s.MinLevel, s.Effect, s.MpCost,
                    s.Cooldown, lvl, lvl == 0 ? 0 : SkillRules.Amount(s, lvl, sd, pd), SkillRules.Amount(s, Math.Min(s.MaxLevel, lvl + 1), sd, pd),
                    s.Stats, s.Bonuses, SkillRules.Block(kv.Key, s, c.State.Skills, c.State.ClassKey, c.Level, free, c.Catalog.Skills),
                    c.State.Equipped.Contains(kv.Key));
            }).ToList();
        return new SkillTreeDto(c.State.ClassKey, earned, spent, free, sources, c.Balance.MaxEquippedSkills, c.State.Equipped, skills);
    }

    public Task<SkillTreeDto> LearnAsync(string skillKey, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        return Locked(uid, async () =>
        {
            var c = await LoadAsync(uid, ct);
            if (!c.Catalog.Skills.TryGetValue(skillKey, out var s)) throw new DomainException("Unknown skill", "SKILL_UNKNOWN");
            if (SkillRules.Block(skillKey, s, c.State.Skills, c.State.ClassKey, c.Level, FreeSkillPoints(c), c.Catalog.Skills) is { } block)
                throw new DomainException("The skill cannot be learned now", block);
            var state = await db.UserCombats.FirstAsync(x => x.UserId == uid, ct);
            var now = clock.UtcNow;
            var first = !state.Skills.ContainsKey(skillKey);
            state.Learn(skillKey, now);
            // A newly learned active skill goes into a free battle slot by itself.
            if (first && s.Kind == SkillKind.Active && state.Equipped.Count < c.Balance.MaxEquippedSkills)
                state.SetEquipped(state.Equipped.Append(skillKey).ToList(), now);
            await db.SaveChangesAsync(ct);
            return SkillTree(await LoadAsync(uid, ct));
        }, ct);
    }

    public Task<SkillTreeDto> SetEquippedAsync(IReadOnlyList<string> skills, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        return Locked(uid, async () =>
        {
            var c = await LoadAsync(uid, ct);
            var keys = (skills ?? []).Distinct().ToList();
            if (keys.Count > c.Balance.MaxEquippedSkills) throw new DomainException("Too many skills", "SKILL_EQUIP");
            foreach (var k in keys)
                if (!c.Catalog.Skills.TryGetValue(k, out var s) || s.Kind != SkillKind.Active || !c.State.Skills.ContainsKey(k)
                    || (s.Class is not null && s.Class != c.State.ClassKey))
                    throw new DomainException("Only learned active skills can be taken into battle", "SKILL_EQUIP");
            var state = await db.UserCombats.FirstAsync(x => x.UserId == uid, ct);
            state.SetEquipped(keys, clock.UtcNow);
            await db.SaveChangesAsync(ct);
            return SkillTree(await LoadAsync(uid, ct));
        }, ct);
    }

    // ================================================================================================ A9 titles

    private async Task<TitleContext> TitleContextAsync(Guid uid, UserCombat state, int level, int bossWins, CancellationToken ct)
    {
        var achievements = await content.ActiveAsync<AchievementSpec>(ContentTypes.Achievement, ct);
        var byId = achievements.ToDictionary(a => a.Id, a => a.Key);
        var tiers = (await db.RewardGrants.AsNoTracking().Where(g => g.UserId == uid && g.Kind == GrantKinds.Achievement && g.SourceId != null)
                .Select(g => new { g.SourceId, g.Key }).ToListAsync(ct))
            .Where(g => byId.ContainsKey(g.SourceId!.Value)).Select(g => $"{byId[g.SourceId!.Value]}|{g.Key}").ToHashSet();
        var codex = await CodexAsync(uid, ct);
        var percent = codex.Categories.Sum(x => x.Total) == 0 ? 0
            : Codex.Percent(codex.Categories.Sum(x => x.Found), codex.Categories.Sum(x => x.Total));
        // J5 — prestige titles.
        var prestige = await db.UserProgress.AsNoTracking().Where(p => p.UserId == uid).Select(p => p.PrestigeLevel).FirstOrDefaultAsync(ct);
        return new TitleContext(tiers, state.Rank, level, bossWins, percent, prestige, await ChampionRanksAsync(uid, ct));
    }

    /// <summary>Ranks in which the hunter topped the leaderboard of an ended season (rank held at its end, season XP).</summary>
    private async Task<IReadOnlySet<string>> ChampionRanksAsync(Guid uid, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var seasons = await db.Seasons.AsNoTracking().Where(x => x.EndsAt <= now).ToListAsync(ct);
        if (seasons.Count == 0) return new HashSet<string>();
        var exams = await db.Battles.AsNoTracking().Where(x => x.Kind == BattleKinds.Exam && x.Won)
            .Select(x => new { x.UserId, x.SourceKey, x.CreatedAt }).ToListAsync(ct);
        var won = new HashSet<string>();
        foreach (var s in seasons)
        {
            var wk = await db.WorkoutRewards.AsNoTracking().Where(r => r.Counted && r.StartedAt >= s.StartsAt && r.StartedAt < s.EndsAt)
                .GroupBy(r => r.UserId).Select(g => new { g.Key, Xp = g.Sum(r => (long)r.Xp) }).ToListAsync(ct);
            var xp = wk.ToDictionary(x => x.Key, x => x.Xp);
            var rankAt = exams.GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => RankPerkRules.RankAt(
                g.Select(x => (x.SourceKey, x.CreatedAt)).ToList(), s.EndsAt));
            foreach (var (rank, winner) in SeasonChampions.Winners(xp, rankAt))
                if (winner == uid) won.Add(rank);
        }
        return won;
    }

    public async Task<TitlesDto> GetTitlesAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var state = await EnsureStateAsync(uid, ct);
        var level = (await progression.GetForUserAsync(uid, ct)).Level;
        var bossWins = await db.RewardGrants.CountAsync(g => g.UserId == uid && g.Kind == GrantKinds.Boss, ct);
        var tc = await TitleContextAsync(uid, state, level, bossWins, ct);
        var titles = (await bonuses.CatalogAsync(ct)).Titles;
        return new TitlesDto(state.Title is { } t && titles.ContainsKey(t) ? t : null, titles
            .Select(kv => new TitleDto(kv.Key, kv.Value.Name, kv.Value.Description, kv.Value.Icon, kv.Value.Unlock, kv.Value.Value, kv.Value.Tier,
                kv.Value.Stats, kv.Value.Bonuses, Titles.Unlocked(kv.Value, tc), state.Title == kv.Key))
            .OrderByDescending(t => t.Unlocked).ThenBy(t => t.Unlock).ThenBy(t => t.Key, StringComparer.Ordinal).ToList());
    }

    public async Task<TitlesDto> SetTitleAsync(string? key, CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var state = await EnsureStateAsync(uid, ct);
        if (!string.IsNullOrEmpty(key))
        {
            var titles = (await bonuses.CatalogAsync(ct)).Titles;
            if (!titles.TryGetValue(key, out var spec)) throw new DomainException("Unknown title", "TITLE_UNKNOWN");
            var level = (await progression.GetForUserAsync(uid, ct)).Level;
            var bossWins = await db.RewardGrants.CountAsync(g => g.UserId == uid && g.Kind == GrantKinds.Boss, ct);
            if (!Titles.Unlocked(spec, await TitleContextAsync(uid, state, level, bossWins, ct)))
                throw new DomainException("This title is still locked", "TITLE_LOCKED");
        }
        state.SetTitle(string.IsNullOrEmpty(key) ? null : key, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        return await GetTitlesAsync(ct);
    }

    // ================================================================================================ J6 codex

    public async Task<CodexDto> GetCodexAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        var codex = await CodexAsync(uid, ct);
        // Completion milestones pay once per category and percentage.
        var b = await settings.GetCombatAsync(ct);
        var have = (await db.RewardGrants.AsNoTracking().Where(g => g.UserId == uid && g.Kind == GrantKinds.Codex).Select(g => g.Key).ToListAsync(ct))
            .ToHashSet();
        var now = clock.UtcNow;
        var today = (await progression.GetActivityAsync(uid, ct)).Today;
        var added = false;
        foreach (var cat in codex.Categories)
            foreach (var m in cat.Reached.Where(m => !have.Contains($"{cat.Kind}|{m}")))
            {
                db.RewardGrants.Add(RewardGrant.Create(uid, GrantKinds.Codex, null, $"{cat.Kind}|{m}", b.CodexReward, today, now));
                added = true;
            }
        if (added)
        {
            await db.SaveChangesAsync(ct);
            await progression.RebuildAsync(uid, now, ct);
        }
        return codex;
    }

    private async Task<CodexDto> CodexAsync(Guid uid, CancellationToken ct)
    {
        var b = await settings.GetCombatAsync(ct);
        var cat = await bonuses.CatalogAsync(ct);
        var items = await gear.CatalogAsync(ct);
        var found = await db.CodexEntries.AsNoTracking().Where(x => x.UserId == uid).ToListAsync(ct);
        // Items owned before the codex existed count too.
        var owned = await db.InventoryItems.AsNoTracking().Where(i => i.UserId == uid).Select(i => i.ItemKey).Distinct().ToListAsync(ct);
        var at = found.GroupBy(x => (x.Kind, x.Key)).ToDictionary(g => g.Key, g => (DateTimeOffset?)g.Min(x => x.FoundAt));
        foreach (var k in owned) at.TryAdd((CodexKinds.Item, k), null);

        CodexCategoryDto Category(string kind, IEnumerable<(string Key, LocalizedText Name, string Icon, string? Grade)> all)
        {
            var entries = all.Select(e => new CodexEntryDto(e.Key, e.Name, e.Icon, e.Grade, at.ContainsKey((kind, e.Key)),
                at.TryGetValue((kind, e.Key), out var when) ? when : null)).ToList();
            var n = entries.Count(e => e.Found);
            var percent = Codex.Percent(n, entries.Count);
            return new CodexCategoryDto(kind, n, entries.Count, percent, b.CodexMilestones, Codex.Reached(percent, b.CodexMilestones), entries);
        }

        // Exam bosses are monsters too but stay out of the hunt list until met.
        return new CodexDto([
            Category(CodexKinds.Monster, cat.Monsters.OrderBy(m => HunterRanks.Index(m.Value.Rank)).ThenBy(m => m.Key, StringComparer.Ordinal)
                .Select(m => (m.Key, m.Value.Name, m.Value.Icon, (string?)m.Value.Rank))),
            Category(CodexKinds.Item, items.OrderBy(i => i.Value.Rarity).ThenBy(i => i.Key, StringComparer.Ordinal)
                .Select(i => (i.Key, i.Value.Name, i.Value.Icon, (string?)i.Value.Rarity.ToString()))),
            Category(CodexKinds.Gate, cat.GateOrder.Select(k => (k, cat.Gates[k].Name, cat.Gates[k].Icon, (string?)cat.Gates[k].Rank))),
            Category(CodexKinds.Boss, cat.Bosses.OrderBy(x => HunterRanks.Index(x.Value.Rank)).ThenBy(x => x.Key, StringComparer.Ordinal)
                .Select(x => (x.Key, x.Value.Name, x.Value.Icon, (string?)x.Value.Rank))),
        ], b.CodexReward);
    }

    // ================================================================================================ J2 random events

    public async Task<EventDto?> GetEventAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        return await Locked(uid, () => EventAsync(uid, false, ct), ct);
    }

    public async Task<EventDto?> MarkEventSeenAsync(CancellationToken ct = default)
    {
        var uid = user.RequireUserId();
        return await Locked(uid, () => EventAsync(uid, true, ct), ct);
    }

    public Task<EventDto?> EventForUserAsync(Guid userId, CancellationToken ct = default) =>
        Locked(userId, () => EventAsync(userId, false, ct), ct);

    private async Task<EventDto?> EventAsync(Guid uid, bool markSeen, CancellationToken ct)
    {
        var activity = await progression.GetActivityAsync(uid, ct);
        var today = activity.Today;
        var now = clock.UtcNow;
        var b = await settings.GetCombatAsync(ct);
        var cat = await bonuses.CatalogAsync(ct);
        var row = await db.UserEvents.FirstOrDefaultAsync(e => e.UserId == uid && e.Day == today, ct);
        if (row is null)
        {
            var pool = cat.EventPool.Where(p => cat.Events[p.Key].MinLevel <= activity.Level).ToList();
            if (RandomEvents.Roll(uid, today, pool, b) is not { } roll) return null;
            var zone = LocalTime.Zone(activity.TimeZone);
            var localStart = today.ToDateTime(TimeOnly.MinValue).AddHours(roll.StartHour);
            var starts = new DateTimeOffset(localStart, zone.GetUtcOffset(localStart));
            // Not revealed before it starts: an emergency quest arrives without warning.
            if (now < starts) return null;
            var spec = cat.Events[roll.Key];
            row = UserEvent.Create(uid, roll.Key, today, starts, starts.AddHours(spec.Hours), spec.XpMultiplier);
            db.UserEvents.Add(row);
            await db.SaveChangesAsync(ct);
            // Workouts already logged inside the window get the event's XP multiplier.
            if (spec.XpMultiplier != 1) await progression.RebuildAsync(uid, starts, ct);
        }
        if (!cat.Events.TryGetValue(row.EventKey, out var ev)) return null;

        var mb = await settings.GetMotivationBalanceAsync(ct);
        var window = activity.Facts.Where(f => f.StartedAt >= row.StartsAt && f.StartedAt < row.EndsAt).ToList();
        var progress = Math.Round(MetricEvaluator.Evaluate(ev.Requirement.Metric, ev.Requirement.Filter, window, null, mb.TimeOfDay.DawnHour,
            mb.TimeOfDay.NightHour), 2);
        var met = progress >= ev.Requirement.Target - 1e-9;
        var changed = false;
        if (met && row.CompletedAt is null)
        {
            row.Complete(window.Count > 0 ? window.Max(f => f.StartedAt) : now);
            db.RewardGrants.Add(RewardGrant.Create(uid, GrantKinds.Event, row.Id, row.EventKey, ev.Reward, today, now));
            changed = true;
        }
        if (markSeen && !row.Seen)
        {
            row.MarkSeen();
            changed = true;
        }
        if (changed)
        {
            await db.SaveChangesAsync(ct);
            if (row.CompletedAt is not null) await progression.RebuildAsync(uid, now, ct);
        }
        var status = row.CompletedAt is not null ? "completed" : now >= row.EndsAt ? "missed" : now >= row.StartsAt ? "active" : "upcoming";
        return new EventDto(row.Id, row.EventKey, ev.Name, ev.Description, ev.Icon, row.StartsAt, row.EndsAt, row.XpMultiplier,
            new RequirementDto(ev.Requirement.Metric, ev.Requirement.Filter, ev.Requirement.Target, ev.Requirement.Days, progress, met),
            ev.Reward, status, row.Seen);
    }

    // ================================================================================================ admin

    public Task<CombatBalance> GetBalanceAsync(CancellationToken ct = default) => settings.GetCombatAsync(ct);

    public async Task<CombatBalance> SaveBalanceAsync(CombatBalance balance, CancellationToken ct = default)
    {
        var before = await settings.GetCombatAsync(ct);
        var saved = await settings.UpdateCombatAsync(balance, ct);
        audit.Record(AuditActions.CombatUpdated, "Settings", CombatBalance.SettingKey, before, saved);
        await db.SaveChangesAsync(ct);
        return saved;
    }

    public async Task<CombatDashboardDto> GetDashboardAsync(CancellationToken ct = default)
    {
        var from = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime).AddDays(-14);
        var battles = await db.Battles.AsNoTracking().Where(b => b.Day >= from).Select(b => new { b.Kind, b.SourceKey, b.Won }).ToListAsync(ct);
        var sources = battles.GroupBy(b => (b.Kind, b.SourceKey))
            .Select(g => new CombatSourceStatDto(g.Key.Kind, g.Key.SourceKey, g.Count(), g.Count(x => x.Won), Math.Round(g.Count(x => x.Won) * 100.0 / g.Count(), 1)))
            .OrderByDescending(s => s.Fights).ToList();
        var states = await db.UserCombats.AsNoTracking().Select(c => new { c.Rank, c.ClassKey }).ToListAsync(ct);
        var events = await db.UserEvents.AsNoTracking().Where(e => e.Day >= from).Select(e => e.CompletedAt != null).ToListAsync(ct);
        return new CombatDashboardDto(battles.Count, battles.Count(b => b.Won), sources,
            HunterRanks.All.ToDictionary(r => r, r => states.Count(s => s.Rank == r)),
            states.Where(s => s.ClassKey != null).GroupBy(s => s.ClassKey!).ToDictionary(g => g.Key, g => g.Count()),
            events.Count, events.Count(e => e));
    }

    public async Task<AdminCombatDto> AdminGetAsync(Guid userId, CancellationToken ct = default)
    {
        var state = await EnsureStateAsync(userId, ct);
        var cat = await bonuses.CatalogAsync(ct);
        var b = await settings.GetCombatAsync(ct);
        var level = (await progression.GetForUserAsync(userId, ct)).Level;
        var bossWins = await db.RewardGrants.CountAsync(g => g.UserId == userId && g.Kind == GrantKinds.Boss, ct);
        var battles = await db.Battles.AsNoTracking().Where(x => x.UserId == userId).OrderByDescending(x => x.CreatedAt).Take(20).ToListAsync(ct);
        var wins = await db.Battles.CountAsync(x => x.UserId == userId && x.Won, ct);
        var all = await db.Battles.CountAsync(x => x.UserId == userId, ct);
        var codex = await db.CodexEntries.CountAsync(x => x.UserId == userId, ct);
        return new AdminCombatDto(userId, state.Rank, state.ClassKey, state.Title, state.Skills, state.Equipped,
            SkillRules.Earned(level, state.Rank, bossWins, b), wins, all - wins, codex, battles.Select(x => Summary(x, cat)).ToList());
    }

    public async Task<AdminCombatDto> AdminUpdateAsync(Guid userId, AdminCombatUpdate r, CancellationToken ct = default)
    {
        var state = await EnsureStateAsync(userId, ct);
        var cat = await bonuses.CatalogAsync(ct);
        var before = new { state.Rank, state.ClassKey, state.Title, Skills = new Dictionary<string, int>(state.Skills) };
        var now = clock.UtcNow;
        if (r.Rank is not null)
        {
            if (!HunterRanks.IsKnown(r.Rank)) throw new DomainException("Unknown rank", "COMBAT_INVALID");
            state.SetRank(r.Rank, now);
        }
        if (r.ClearClass) state.ClearClass(now);
        else if (!string.IsNullOrEmpty(r.ClassKey))
        {
            if (!cat.Classes.ContainsKey(r.ClassKey)) throw new DomainException("Unknown class", "CLASS_UNKNOWN");
            state.Forget(state.Skills.Keys.Where(k => cat.Skills.TryGetValue(k, out var s) && s.Class is not null && s.Class != r.ClassKey).ToList(), now);
            state.Awaken(r.ClassKey, now);
        }
        if (r.ClearTitle) state.SetTitle(null, now);
        else if (!string.IsNullOrEmpty(r.Title))
        {
            if (!cat.Titles.ContainsKey(r.Title)) throw new DomainException("Unknown title", "TITLE_UNKNOWN");
            state.SetTitle(r.Title, now);
        }
        if (r.ResetSkills) state.ResetSkills(now);
        audit.Record(AuditActions.CombatAdjusted, "UserCombat", userId.ToString(), before,
            new { state.Rank, state.ClassKey, state.Title, state.Skills, reason = string.IsNullOrWhiteSpace(r.Reason) ? "admin edit" : r.Reason.Trim() });
        await db.SaveChangesAsync(ct);
        return await AdminGetAsync(userId, ct);
    }

    public async Task<SimulationDto> SimulateAsync(SimulateRequest r, CancellationToken ct = default)
    {
        if (r.Runs is < 1 or > 2000) throw new DomainException("Runs must be 1-2000", "COMBAT_INVALID");
        var cat = await bonuses.CatalogAsync(ct);
        var b = await settings.GetCombatAsync(ct);
        var lineup = r.Kind switch
        {
            BattleKinds.Gate when r.Key is not null && cat.Gates.TryGetValue(r.Key, out var g) => GateLineup(g, cat),
            BattleKinds.Boss when r.Key is not null && cat.Bosses.TryGetValue(r.Key, out var bs) => BossLineup(r.Key, bs, cat),
            BattleKinds.Exam when b.Exams.FirstOrDefault(e => e.Rank == r.Key) is { } e => ExamLineup(e, cat),
            "monster" when r.Key is not null && cat.Monsters.ContainsKey(r.Key) => Build([[(r.Key, false)]], cat),
            _ => throw new DomainException("Pick a gate, boss, exam or monster to test", "COMBAT_INVALID"),
        };
        if (lineup.Waves.Count == 0) throw new DomainException("This fight has no enemies", "COMBAT_EMPTY");

        Combatant hero;
        PotionBag potions;
        if (r.UserId is { } uid)
        {
            var c = await LoadAsync(uid, ct);
            hero = Hero(c);
            potions = Potions(c).Bag;
        }
        else
        {
            if (r.Level is < 1 or > 1000 || r.Stat is < 0 or > 10_000) throw new DomainException("Level 1-1000 and stat 0-10000", "COMBAT_INVALID");
            var gb = await settings.GetGameBalanceAsync(ct);
            var stats = StatMap.Codes.ToDictionary(c => c, _ => r.Stat);
            var derived = DerivedStats.Compute(stats, r.Level, gb.Derived).ToDictionary(d => d.Key, d => d.Value);
            double V(string k) => derived.TryGetValue(k, out var v) ? v : 0;
            hero = new Combatant
            {
                Key = HeroId, Name = HeroId, Icon = "🗡️", MaxHp = V("maxHp"), MaxMp = V("maxMp"), Damage = V("physicalDamage"), Defense = V("defense"),
                HitRate = V("hitRate"), DodgeRate = V("dodgeRate"), CritChance = V("critChance"), CritDamage = V("critDamage"),
                AttackSpeed = Math.Max(0.1, V("attackSpeed")), DamageReduction = V("damageReduction"), HpRegen = V("hpRegen"), MpRegen = V("mpRegen"),
            };
            var n = Math.Clamp(r.Potions, 0, b.MaxPotionsPerBattle);
            potions = new PotionBag(n, Math.Round(hero.MaxHp * 0.3), 0, 0);
        }

        int wins = 0, turns = 0;
        double hpLeft = 0;
        for (var i = 0; i < r.Runs; i++)
        {
            var res = CombatEngine.Run(hero, lineup.Waves, potions, b.Rules, 1000 + i);
            turns += res.Turns;
            if (!res.Won) continue;
            wins++;
            hpLeft += hero.MaxHp <= 0 ? 0 : res.HeroHp / hero.MaxHp;
        }
        return new SimulationDto(Math.Round(wins * 100.0 / r.Runs, 1), r.Runs, Math.Round((double)turns / r.Runs, 1),
            wins == 0 ? 0 : Math.Round(hpLeft * 100 / wins, 1), Unit(hero, HeroId, HeroId, new LocalizedText("Avcı", "Hunter"), null, false), lineup.Units);
    }
}
