namespace AwakenFit.Domain.Combat;

/// <summary>An active skill as the engine uses it (level already applied).</summary>
public sealed record CombatSkill(string Key, SkillEffect Effect, int MpCost, double Amount, int Cooldown);

/// <summary>Anyone who fights. Percentages are whole numbers (85 = 85 %).</summary>
public sealed record Combatant
{
    public string Key { get; init; } = "";
    public string Name { get; init; } = "";
    public string Icon { get; init; } = "";
    public double MaxHp { get; init; } = 100;
    public double MaxMp { get; init; }
    public double Damage { get; init; } = 10;
    public double Defense { get; init; }
    public double HitRate { get; init; } = 85;
    public double DodgeRate { get; init; } = 5;
    public double CritChance { get; init; } = 5;
    public double CritDamage { get; init; } = 150;
    public double AttackSpeed { get; init; } = 1;
    public double DamageReduction { get; init; }
    public double HpRegen { get; init; }
    public double MpRegen { get; init; }
    public double EnrageBelow { get; init; }
    public double EnrageMultiplier { get; init; } = 1;
    public IReadOnlyList<CombatSkill> Skills { get; init; } = [];

    public static Combatant FromMonster(string key, MonsterSpec m, string name) => new()
    {
        Key = key, Name = name, Icon = m.Icon, MaxHp = m.Stats.Hp, Damage = m.Stats.Damage, Defense = m.Stats.Defense, HitRate = m.Stats.HitRate,
        DodgeRate = m.Stats.DodgeRate, CritChance = m.Stats.CritChance, CritDamage = m.Stats.CritDamage, AttackSpeed = m.Stats.AttackSpeed,
        DamageReduction = m.Stats.DamageReduction, EnrageBelow = m.EnrageBelow, EnrageMultiplier = m.EnrageMultiplier,
    };
}

/// <summary>HP and MP potions the hunter takes into a fight (J4).</summary>
public sealed record PotionBag(int HpPotions, double HpAmount, int MpPotions, double MpAmount);

public enum CombatAction { Attack, Skill, Heal, Potion, Miss, Defeat, Wave, Enrage, Regen }

/// <summary>One line of the battle log. HP and MP are the values after the action.</summary>
public sealed record CombatEvent(int Turn, int Wave, CombatAction Action, string Actor, string Target, double Amount, bool Crit, string? Skill,
    double HeroHp, double HeroMp, double TargetHp);

public sealed record CombatResult(bool Won, int Turns, double HeroHp, double HeroMp, int HpPotionsUsed, int MpPotionsUsed, IReadOnlyList<string> Defeated,
    IReadOnlyList<CombatEvent> Log);

/// <summary>Numbers of the battle itself (CombatBalance).</summary>
public sealed record CombatRules
{
    public int MaxTurns { get; init; } = 300;
    public double MinHit { get; init; } = 5;
    public double MaxHit { get; init; } = 95;
    public double DefenseFactor { get; init; } = 0.5;
    public double RollMin { get; init; } = 0.9;
    public double RollMax { get; init; } = 1.1;
    /// <summary>The hunter drinks an HP potion below this HP share.</summary>
    public double PotionBelow { get; init; } = 0.35;
}

/// <summary>
/// Spec §7 — the server-side, turn-based automatic battle. Each tick everyone's action gauge fills by their attack
/// speed; whoever reaches 1 acts (hero first on ties). The same seed and inputs always give the same log, so a battle
/// can be replayed.
/// </summary>
public static class CombatEngine
{
    public static CombatResult Run(Combatant hero, IReadOnlyList<IReadOnlyList<Combatant>> waves, PotionBag potions, CombatRules rules, int seed)
    {
        var rng = new Random(seed);
        var log = new List<CombatEvent>();
        var defeated = new List<string>();
        double hp = hero.MaxHp, mp = hero.MaxMp;
        int hpLeft = potions.HpPotions, mpLeft = potions.MpPotions, turn = 0;
        var cooldowns = hero.Skills.ToDictionary(s => s.Key, _ => 0);
        var wave = 0;

        for (var w = 0; w < waves.Count; w++)
        {
            wave = w + 1;
            var enemies = waves[w].Select(e => new Foe(e)).ToList();
            log.Add(new CombatEvent(turn, w + 1, CombatAction.Wave, "", "", enemies.Count, false, null, R(hp), R(mp), 0));
            double heroGauge = 0;
            while (enemies.Any(e => e.Hp > 0))
            {
                if (turn >= rules.MaxTurns)
                    return new CombatResult(false, turn, R(hp), R(mp), potions.HpPotions - hpLeft, potions.MpPotions - mpLeft, defeated, log);
                // Advance time until someone can act.
                var alive = enemies.Where(e => e.Hp > 0).ToList();
                var step = Math.Min((1 - heroGauge) / Math.Max(0.1, hero.AttackSpeed),
                    alive.Min(e => (1 - e.Gauge) / Math.Max(0.1, e.Unit.AttackSpeed)));
                step = Math.Max(0, step);
                heroGauge += step * hero.AttackSpeed;
                foreach (var e in alive) e.Gauge += step * e.Unit.AttackSpeed;

                if (heroGauge >= 1 - 1e-9)
                {
                    heroGauge -= 1;
                    turn++;
                    var target = alive.OrderBy(e => e.Hp).First();
                    HeroAct(target);
                    if (target.Hp <= 0)
                    {
                        defeated.Add(target.Unit.Key);
                        log.Add(new CombatEvent(turn, w + 1, CombatAction.Defeat, hero.Name, target.Unit.Name, 0, false, null, R(hp), R(mp), 0));
                    }
                    // Regeneration after each of the hero's turns (FLX, WIL).
                    if (hero.HpRegen > 0 || hero.MpRegen > 0)
                    {
                        hp = Math.Min(hero.MaxHp, hp + hero.HpRegen);
                        mp = Math.Min(hero.MaxMp, mp + hero.MpRegen);
                    }
                    foreach (var k in cooldowns.Keys.ToList()) cooldowns[k] = Math.Max(0, cooldowns[k] - 1);
                    continue;
                }

                var foe = alive.Where(e => e.Gauge >= 1 - 1e-9).OrderByDescending(e => e.Gauge).FirstOrDefault();
                if (foe is null) continue;
                foe.Gauge -= 1;
                turn++;
                if (!foe.Enraged && foe.Unit.EnrageBelow > 0 && foe.Hp < foe.Unit.MaxHp * foe.Unit.EnrageBelow)
                {
                    foe.Enraged = true;
                    log.Add(new CombatEvent(turn, w + 1, CombatAction.Enrage, foe.Unit.Name, "", foe.Unit.EnrageMultiplier, false, null, R(hp), R(mp), R(foe.Hp)));
                }
                var (dmg, crit, hit) = Strike(foe.Unit.Damage * (foe.Enraged ? foe.Unit.EnrageMultiplier : 1), foe.Unit, hero);
                hp = Math.Max(0, hp - dmg);
                log.Add(new CombatEvent(turn, w + 1, hit ? CombatAction.Attack : CombatAction.Miss, foe.Unit.Name, hero.Name, R(dmg), crit, null,
                    R(hp), R(mp), R(foe.Hp)));
                if (hp <= 0)
                    return new CombatResult(false, turn, 0, R(mp), potions.HpPotions - hpLeft, potions.MpPotions - mpLeft, defeated, log);
            }
        }
        return new CombatResult(true, turn, R(hp), R(mp), potions.HpPotions - hpLeft, potions.MpPotions - mpLeft, defeated, log);

        void HeroAct(Foe target)
        {
            // 1) Low on HP: a potion, else a healing skill.
            if (hp < hero.MaxHp * rules.PotionBelow)
            {
                if (hpLeft > 0)
                {
                    hpLeft--;
                    hp = Math.Min(hero.MaxHp, hp + potions.HpAmount);
                    log.Add(new CombatEvent(turn, wave, CombatAction.Potion, hero.Name, "HP", potions.HpAmount, false, null, R(hp), R(mp), R(target.Hp)));
                    return;
                }
                var heal = Ready().Where(s => s.Effect == SkillEffect.Heal).OrderByDescending(s => s.Amount).FirstOrDefault();
                if (heal is not null)
                {
                    Use(heal);
                    hp = Math.Min(hero.MaxHp, hp + heal.Amount);
                    log.Add(new CombatEvent(turn, wave, CombatAction.Heal, hero.Name, hero.Name, R(heal.Amount), false, heal.Key, R(hp), R(mp), R(target.Hp)));
                    return;
                }
            }
            // 2) Out of MP for every skill: an MP potion.
            var cheapest = hero.Skills.Where(s => s.Effect != SkillEffect.Heal).Select(s => s.MpCost).DefaultIfEmpty(int.MaxValue).Min();
            if (cheapest != int.MaxValue && mp < cheapest && mpLeft > 0 && hero.MaxMp > 0)
            {
                mpLeft--;
                mp = Math.Min(hero.MaxMp, mp + potions.MpAmount);
                log.Add(new CombatEvent(turn, wave, CombatAction.Potion, hero.Name, "MP", potions.MpAmount, false, null, R(hp), R(mp), R(target.Hp)));
                return;
            }
            // 3) The strongest ready attack skill, else a basic attack.
            var skill = Ready().Where(s => s.Effect != SkillEffect.Heal).OrderByDescending(s => s.Amount).FirstOrDefault();
            if (skill is not null)
            {
                Use(skill);
                var (dmg, crit, hit) = Strike(skill.Amount, hero, target.Unit);
                target.Hp = Math.Max(0, target.Hp - dmg);
                if (skill.Effect == SkillEffect.Drain && hit) hp = Math.Min(hero.MaxHp, hp + dmg * 0.5);
                log.Add(new CombatEvent(turn, wave, hit ? CombatAction.Skill : CombatAction.Miss, hero.Name, target.Unit.Name, R(dmg), crit, skill.Key,
                    R(hp), R(mp), R(target.Hp)));
                return;
            }
            var basic = Strike(hero.Damage, hero, target.Unit);
            target.Hp = Math.Max(0, target.Hp - basic.Damage);
            log.Add(new CombatEvent(turn, wave, basic.Hit ? CombatAction.Attack : CombatAction.Miss, hero.Name, target.Unit.Name, R(basic.Damage), basic.Crit,
                null, R(hp), R(mp), R(target.Hp)));
        }

        IEnumerable<CombatSkill> Ready() => hero.Skills.Where(s => cooldowns[s.Key] == 0 && mp >= s.MpCost);

        void Use(CombatSkill s)
        {
            mp -= s.MpCost;
            cooldowns[s.Key] = s.Cooldown + 1;
        }

        // §7: hit = clamp(hit − dodge, 5, 95); damage = base × roll (× crit); final = max(1, d × (1 − DR) − defense × 0.5).
        (double Damage, bool Crit, bool Hit) Strike(double power, Combatant attacker, Combatant defender)
        {
            var hitChance = Math.Clamp(attacker.HitRate - defender.DodgeRate, rules.MinHit, rules.MaxHit);
            if (rng.NextDouble() * 100 >= hitChance) return (0, false, false);
            var dmg = power * (rules.RollMin + rng.NextDouble() * (rules.RollMax - rules.RollMin));
            var crit = rng.NextDouble() * 100 < attacker.CritChance;
            if (crit) dmg *= attacker.CritDamage / 100;
            var final = Math.Max(1, dmg * (1 - Math.Clamp(defender.DamageReduction, 0, 95) / 100) - defender.Defense * rules.DefenseFactor);
            return (final, crit, true);
        }
    }

    /// <summary>Win rate over many seeds, for the admin balance tester.</summary>
    public static double WinRate(Combatant hero, IReadOnlyList<IReadOnlyList<Combatant>> waves, PotionBag potions, CombatRules rules, int runs = 100)
    {
        var wins = 0;
        for (var i = 0; i < runs; i++) if (Run(hero, waves, potions, rules, 1000 + i).Won) wins++;
        return Math.Round(wins * 100.0 / runs, 1);
    }

    private static double R(double v) => Math.Round(v, 1);

    private sealed class Foe(Combatant unit)
    {
        public Combatant Unit { get; } = unit;
        public double Hp { get; set; } = unit.MaxHp;
        public double Gauge { get; set; }
        public bool Enraged { get; set; }
    }
}
