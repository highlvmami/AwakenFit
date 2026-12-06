using AwakenFit.Domain;
using AwakenFit.Domain.Catalog;
using AwakenFit.Domain.Combat;
using AwakenFit.Domain.Motivation;

namespace AwakenFit.Tests.Domain;

public sealed class CombatDomainTests
{
    private static readonly CombatRules Rules = new();
    private static readonly PotionBag NoPotions = new(0, 0, 0, 0);

    private static Combatant Hero(double hp = 300, double dmg = 30, double speed = 1, IReadOnlyList<CombatSkill>? skills = null, double mp = 0) => new()
    {
        Key = "hero", Name = "Hero", MaxHp = hp, MaxMp = mp, Damage = dmg, HitRate = 95, DodgeRate = 5, CritChance = 5, CritDamage = 150,
        AttackSpeed = speed, Skills = skills ?? [],
    };

    private static Combatant Foe(string key = "slime", double hp = 100, double dmg = 8, double speed = 1) => new()
    {
        Key = key, Name = key, MaxHp = hp, Damage = dmg, HitRate = 85, DodgeRate = 5, AttackSpeed = speed,
    };

    private static IReadOnlyList<IReadOnlyList<Combatant>> Waves(params Combatant[][] waves) => waves.Select(w => (IReadOnlyList<Combatant>)w).ToList();

    [Fact]
    public void Same_seed_replays_the_same_battle()
    {
        var a = CombatEngine.Run(Hero(), Waves([Foe(), Foe("goblin")]), NoPotions, Rules, 42);
        var b = CombatEngine.Run(Hero(), Waves([Foe(), Foe("goblin")]), NoPotions, Rules, 42);
        Assert.Equal(a.Log, b.Log);
        Assert.Equal(a.Won, b.Won);
    }

    [Fact]
    public void A_strong_hunter_wins_and_a_weak_one_loses()
    {
        Assert.True(CombatEngine.Run(Hero(), Waves([Foe()]), NoPotions, Rules, 1).Won);
        var lost = CombatEngine.Run(Hero(hp: 50, dmg: 2), Waves([Foe(hp: 1000, dmg: 30)]), NoPotions, Rules, 1);
        Assert.False(lost.Won);
        Assert.Equal(0, lost.HeroHp);
    }

    [Fact]
    public void Damage_follows_the_spec_formula_floor_of_one()
    {
        // Defense 1000 × 0.5 swallows every hit: final damage is clamped to 1.
        var wall = Foe(hp: 5) with { Defense = 1000 };
        var r = CombatEngine.Run(Hero(), Waves([wall]), NoPotions, Rules, 3);
        Assert.All(r.Log.Where(e => e.Action == CombatAction.Attack && e.Actor == "Hero"), e => Assert.Equal(1, e.Amount));
    }

    [Fact]
    public void Hit_chance_is_clamped_so_some_attacks_always_land()
    {
        var ghost = Foe(hp: 30) with { DodgeRate = 95 };
        var r = CombatEngine.Run(Hero() with { HitRate = 50 }, Waves([ghost]), NoPotions, Rules with { MaxTurns = 2000 }, 9);
        Assert.Contains(r.Log, e => e.Actor == "Hero" && e.Action == CombatAction.Attack);
        Assert.Contains(r.Log, e => e.Actor == "Hero" && e.Action == CombatAction.Miss);
    }

    [Fact]
    public void Faster_fighters_act_more_often()
    {
        var r = CombatEngine.Run(Hero(hp: 10_000, dmg: 1, speed: 2), Waves([Foe(hp: 10_000, dmg: 1)]), NoPotions, Rules with { MaxTurns = 90 }, 5);
        var hero = r.Log.Count(e => e.Actor == "Hero");
        var foe = r.Log.Count(e => e.Actor == "slime");
        Assert.InRange(hero, foe * 2 - 2, foe * 2 + 2);
    }

    [Fact]
    public void Hp_carries_over_between_waves_and_every_wave_is_logged()
    {
        var r = CombatEngine.Run(Hero(), Waves([Foe()], [Foe("orc")]), NoPotions, Rules, 11);
        Assert.Equal(2, r.Log.Count(e => e.Action == CombatAction.Wave));
        Assert.Equal(["slime", "orc"], r.Defeated);
    }

    [Fact]
    public void Potions_are_drunk_when_hp_runs_low()
    {
        var r = CombatEngine.Run(Hero(hp: 100, dmg: 10), Waves([Foe(hp: 400, dmg: 15)]), new PotionBag(2, 50, 0, 0), Rules, 7);
        Assert.Equal(2, r.HpPotionsUsed);
        Assert.Equal(2, r.Log.Count(e => e.Action == CombatAction.Potion));
    }

    [Fact]
    public void Skills_cost_mp_and_respect_cooldowns()
    {
        var fireball = new CombatSkill("fireball", SkillEffect.Damage, 10, 100, 2);
        var r = CombatEngine.Run(Hero(dmg: 5, mp: 30, skills: [fireball]), Waves([Foe(hp: 2000, dmg: 1)]), NoPotions, Rules with { MaxTurns = 40 }, 2);
        var casts = r.Log.Where(e => e.Skill == "fireball").Select(e => e.Turn).ToList();
        Assert.Equal(3, casts.Count); // 30 MP / 10
        Assert.All(casts.Zip(casts.Skip(1)), p => Assert.True(p.Second - p.First >= 3));
    }

    [Fact]
    public void Bosses_enrage_below_their_threshold()
    {
        var boss = Foe("boss", hp: 300, dmg: 5) with { EnrageBelow = 0.5, EnrageMultiplier = 2 };
        var r = CombatEngine.Run(Hero(hp: 2000), Waves([boss]), NoPotions, Rules, 4);
        Assert.Single(r.Log, e => e.Action == CombatAction.Enrage);
    }

    [Fact]
    public void Skill_points_come_from_level_rank_and_boss_wins()
    {
        var b = new CombatBalance();
        Assert.Equal(10, SkillRules.Earned(20, "E", 0, b));
        Assert.Equal(10 + 4 + 3, SkillRules.Earned(20, "C", 3, b));
    }

    [Fact]
    public void Skill_trees_need_class_prerequisite_and_points()
    {
        var all = new Dictionary<string, SkillSpec>
        {
            ["slash"] = new() { Name = new("Kesik"), Class = "warrior", Tier = 1 },
            ["whirl"] = new() { Name = new("Kasırga"), Class = "warrior", Tier = 2 },
            ["fire"] = new() { Name = new("Ateş"), Class = "mage", Tier = 1 },
        };
        var none = new Dictionary<string, int>();
        Assert.Equal("SKILL_CLASS", SkillRules.Block("fire", all["fire"], none, "warrior", 20, 5, all));
        Assert.Equal("SKILL_REQUIRES", SkillRules.Block("whirl", all["whirl"], none, "warrior", 20, 5, all));
        Assert.Null(SkillRules.Block("whirl", all["whirl"], new Dictionary<string, int> { ["slash"] = 1 }, "warrior", 20, 5, all));
        Assert.Equal("SKILL_POINTS", SkillRules.Block("slash", all["slash"], none, "warrior", 20, 0, all));
    }

    [Fact]
    public void Classes_are_recommended_by_the_strongest_stats()
    {
        var classes = new[]
        {
            ("warrior", new ClassSpec { Name = new("Savaşçı"), Primary = ["STR"] }),
            ("mage", new ClassSpec { Name = new("Büyücü"), Primary = ["INT", "WIL"] }),
        };
        var r = Classes.Recommend(classes, new Dictionary<string, int> { ["STR"] = 10, ["INT"] = 20, ["WIL"] = 10 });
        Assert.Equal("mage", r[0].Key);
        Assert.Equal(15, r[0].Score);
    }

    [Fact]
    public void Weekly_boss_and_events_are_stable_for_the_same_input()
    {
        var pool = new List<(string, int)> { ("a", 10), ("b", 10), ("c", 10) };
        var monday = new DateOnly(2026, 12, 7);
        Assert.Equal(WeeklyBoss.Pick(pool, monday), WeeklyBoss.Pick(pool, monday.AddDays(6)));
        var user = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var b = new CombatBalance { EventChancePerDay = 1 };
        var e = RandomEvents.Roll(user, monday, pool, b);
        Assert.NotNull(e);
        Assert.Equal(e, RandomEvents.Roll(user, monday, pool, b));
        Assert.InRange(e!.Value.StartHour, b.EventFromHour, b.EventUntilHour);
        Assert.Null(RandomEvents.Roll(user, monday, pool, b with { EventChancePerDay = 0 }));
    }

    [Fact]
    public void Requirements_read_training_from_their_window()
    {
        var today = new DateOnly(2026, 12, 6);
        ActivityFact F(DateOnly d, double km) => new(Guid.NewGuid(), DateTimeOffset.UtcNow, d, 10, Guid.Empty, AwakenFit.Domain.Catalog.SportCategory.Cardio, [],
            30, km, false, false, 100, 0, null, []);
        var facts = new[] { F(today, 3), F(today.AddDays(-1), 4) };
        var req = new TrainingRequirement { Metric = QuestMetric.DistanceKm, Target = 5, Days = 1 };
        Assert.Equal(3, Requirements.Progress(req, facts, today, 6, 23));
        Assert.True(Requirements.Met(req with { Days = 2 }, facts, today, 6, 23));
    }

    [Fact]
    public void Titles_unlock_by_achievement_rank_level_and_bosses()
    {
        var c = new TitleContext(["pushups|Gold"], "C", 15, 2, 40);
        Assert.True(Titles.Unlocked(new TitleSpec { Unlock = TitleUnlockKind.Achievement, Value = "pushups", Tier = "Gold" }, c));
        Assert.True(Titles.Unlocked(new TitleSpec { Unlock = TitleUnlockKind.Achievement, Value = "pushups" }, c));
        Assert.True(Titles.Unlocked(new TitleSpec { Unlock = TitleUnlockKind.Rank, Value = "D" }, c));
        Assert.False(Titles.Unlocked(new TitleSpec { Unlock = TitleUnlockKind.Rank, Value = "B" }, c));
        Assert.False(Titles.Unlocked(new TitleSpec { Unlock = TitleUnlockKind.Level, Value = "20" }, c));
        Assert.True(Titles.Unlocked(new TitleSpec { Unlock = TitleUnlockKind.Boss, Value = "2" }, c));
    }

    [Fact]
    public void Content_specs_reject_bad_values()
    {
        Assert.Throws<DomainException>(() => new GateSpec { Name = new("Kapı"), Waves = [] }.Validate());
        Assert.Throws<DomainException>(() => new MonsterSpec { Name = new("X"), Rank = "Z" }.Validate());
        Assert.Throws<DomainException>(() => new CombatBalance { EventFromHour = 20, EventUntilHour = 10 }.Validate());
        new CombatBalance().Validate();
    }
}
