import { describe, expect, it } from 'vitest'
import { buildFrames, chanceTone, describe as describeLine, moveSkill, percent, skillTiers, stepDelay, timeLeft } from './logic'
import type { Battle, CombatEvent, Skill, Unit } from './types'

const unit = (id: string, hp: number): Unit => ({
  id, key: id === 'hero' ? 'hero' : 'goblin', name: { tr: id === 'hero' ? 'Avcı' : 'Goblin', en: null }, icon: '👺', rank: 'E', maxHp: hp, maxMp: 50,
  damage: 10, defense: 0, hitRate: 85, dodgeRate: 5, critChance: 5, attackSpeed: 1, boss: false,
})
const ev = (p: Partial<CombatEvent>): CombatEvent => ({
  turn: 1, wave: 1, action: 'Attack', actor: 'hero', target: 'w1-1', amount: 0, crit: false, skill: null, heroHp: 100, heroMp: 50, targetHp: 0, ...p,
})

const battle: Pick<Battle, 'hero' | 'waves' | 'log' | 'skills'> = {
  hero: unit('hero', 100),
  waves: [[unit('w1-1', 40), unit('w1-2', 40)]],
  skills: { 'power-strike': { name: { tr: 'Güçlü darbe', en: 'Power strike' }, icon: '💥' } },
  log: [
    ev({ turn: 0, action: 'Wave', actor: '', target: '', amount: 2 }),
    ev({ turn: 1, action: 'Attack', target: 'w1-1', amount: 25, targetHp: 15 }),
    ev({ turn: 2, action: 'Attack', actor: 'w1-2', target: 'hero', amount: 8, heroHp: 92, targetHp: 40 }),
    ev({ turn: 3, action: 'Skill', skill: 'power-strike', target: 'w1-1', amount: 20, heroMp: 42, heroHp: 92, targetHp: 0 }),
    ev({ turn: 3, action: 'Defeat', target: 'w1-1', heroHp: 92, heroMp: 42 }),
    ev({ turn: 4, action: 'Enrage', actor: 'w1-2', target: '', amount: 1.3, heroHp: 92, heroMp: 42, targetHp: 9 }),
  ],
}

describe('battle replay', () => {
  it('turns the log into frames with hp per unit', () => {
    const f = buildFrames(battle)
    expect(f).toHaveLength(battle.log.length + 1)
    expect(f[0].hp['w1-1']).toBe(40)
    expect(f[2].hp['w1-1']).toBe(15)
    expect(f[3].heroHp).toBe(92)
    expect(f[4].heroMp).toBe(42)
    expect(f[5].defeated).toEqual(['w1-1'])
    expect(f[6].enraged).toEqual(['w1-2'])
    expect(f[6].hp['w1-2']).toBe(9)
  })

  it('describes lines and paces the replay', () => {
    const t = (k: string, o?: Record<string, unknown>) => `${k}:${JSON.stringify(o ?? {})}`
    expect(describeLine(battle.log[3], battle, 'tr', t)).toContain('Güçlü darbe')
    expect(describeLine(battle.log[2], battle, 'tr', t)).toContain('combat.you')
    expect(stepDelay(battle.log[0], 1)).toBeGreaterThan(stepDelay(battle.log[1], 1))
    expect(stepDelay(battle.log[1], 2)).toBe(190)
  })
})

describe('combat helpers', () => {
  it('rates chances and clamps bars', () => {
    expect(chanceTone(90)).toBe('easy')
    expect(chanceTone(50)).toBe('even')
    expect(chanceTone(10)).toBe('hard')
    expect(percent(150, 100)).toBe(100)
    expect(percent(5, 0)).toBe(0)
  })

  it('orders skills and their tiers', () => {
    expect(moveSkill(['a', 'b', 'c'], 'c', -1)).toEqual(['a', 'c', 'b'])
    expect(moveSkill(['a', 'b'], 'a', -1)).toEqual(['a', 'b'])
    const s = (key: string, tier: number, cls: string | null) => ({ key, tier, class: cls }) as Skill
    const tiers = skillTiers([s('x', 2, null), s('y', 1, null), s('z', 1, 'mage')])
    expect(tiers.common.map((l) => l.map((x) => x.key))).toEqual([['y'], ['x']])
    expect(tiers.cls[0][0].key).toBe('z')
  })

  it('counts time left', () => {
    const now = Date.parse('2026-12-06T10:00:00Z')
    expect(timeLeft('2026-12-06T12:05:00Z', now)).toEqual({ h: 2, m: 5, done: false })
    expect(timeLeft('2026-12-06T09:00:00Z', now).done).toBe(true)
  })
})

describe('rank perks', () => {
  it('lists only the non-zero perks in order', async () => {
    const { perkLines } = await import('./logic')
    expect(perkLines({ xpPct: 8, goldPct: 0, luckPct: 5, damagePct: 0, hpPct: 3, extraEntries: 1 }).map((r) => r.key)).toEqual(['xp', 'luck', 'hp', 'entries'])
    expect(perkLines({ xpPct: 0, goldPct: 0, luckPct: 0, damagePct: 0, hpPct: 0, extraEntries: 0 })).toEqual([])
  })
  it('formats the boost time left and ends at zero', async () => {
    const { boostRemaining } = await import('./logic')
    const now = Date.parse('2026-01-01T00:00:00Z')
    expect(boostRemaining('2026-01-01T13:05:00Z', now)).toBe('13h 05m')
    expect(boostRemaining('2025-12-31T23:00:00Z', now)).toBeNull()
    expect(boostRemaining(null, now)).toBeNull()
  })
  it('rank tier grows from E to S', async () => {
    const { rankTier } = await import('./logic')
    expect([rankTier('E'), rankTier('B'), rankTier('S'), rankTier(undefined)]).toEqual([0, 3, 5, 0])
  })
})
