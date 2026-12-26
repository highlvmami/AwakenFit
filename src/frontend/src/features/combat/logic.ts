import { loc } from '../training/types'
import type { Battle, CombatEvent, Skill, Unit } from './types'

export const RANK_COLORS: Record<string, string> = { F: '#78716c', E: '#9ca3af', D: '#22c55e', C: '#3b82f6', B: '#a855f7', A: '#ef4444', S: '#facc15' }
/** Dungeon classes, lowest first. */
export const DUNGEON_RANKS = ['F', 'E', 'D', 'C', 'B', 'A', 'S'] as const

export const rankColor = (rank: string | null | undefined) => RANK_COLORS[rank ?? 'E'] ?? RANK_COLORS.E

/** State of the battlefield after a log line, so the player can jump to any point. */
export interface Frame {
  index: number
  wave: number
  heroHp: number
  heroMp: number
  hp: Record<string, number>
  defeated: string[]
  enraged: string[]
  event: CombatEvent | null
}

export function allUnits(b: Pick<Battle, 'waves'>): Unit[] {
  return b.waves.flat()
}

/** Replays the server log into frames: frame 0 is the start, frame i is after log line i-1. */
export function buildFrames(b: Pick<Battle, 'hero' | 'waves' | 'log'>): Frame[] {
  const hp: Record<string, number> = Object.fromEntries(allUnits(b).map((u) => [u.id, u.maxHp]))
  const defeated: string[] = []
  const enraged: string[] = []
  let heroHp = b.hero.maxHp
  let heroMp = b.hero.maxMp
  let wave = 1
  const frames: Frame[] = [{ index: 0, wave, heroHp, heroMp, hp: { ...hp }, defeated: [], enraged: [], event: null }]
  b.log.forEach((e, i) => {
    heroHp = e.heroHp
    heroMp = e.heroMp
    if (e.wave > 0) wave = e.wave
    if (e.actor === 'hero' && e.target in hp) hp[e.target] = e.targetHp
    else if (e.actor in hp && e.action !== 'Defeat') hp[e.actor] = e.targetHp
    if (e.action === 'Defeat' && e.target in hp) { hp[e.target] = 0; defeated.push(e.target) }
    if (e.action === 'Enrage') enraged.push(e.actor)
    frames.push({ index: i + 1, wave, heroHp, heroMp, hp: { ...hp }, defeated: [...defeated], enraged: [...enraged], event: e })
  })
  return frames
}

/** Delay before the next log line: waves and defeats get a beat, the rest moves quickly. */
export function stepDelay(e: CombatEvent | null, speed: number): number {
  const base = e?.action === 'Wave' ? 900 : e?.action === 'Defeat' || e?.action === 'Enrage' ? 650 : e?.crit ? 550 : 380
  return Math.round(base / Math.max(0.25, speed))
}

/** One line of the battle log in the user's language. */
export function describe(e: CombatEvent, b: Pick<Battle, 'waves' | 'skills'>, lang: string, t: (k: string, o?: Record<string, unknown>) => string): string {
  const units = Object.fromEntries(allUnits(b).map((u) => [u.id, loc(u.name, lang)]))
  const name = (id: string) => (id === 'hero' ? t('combat.you') : units[id] ?? id)
  const skill = e.skill ? loc(b.skills[e.skill]?.name ?? { tr: e.skill, en: e.skill }, lang) : ''
  const amount = Math.round(e.amount)
  switch (e.action) {
    case 'Wave': return t('combat.log.wave', { wave: e.wave, n: amount })
    case 'Attack': return t(e.crit ? 'combat.log.crit' : 'combat.log.attack', { a: name(e.actor), b: name(e.target), n: amount })
    case 'Skill': return t('combat.log.skill', { a: name(e.actor), skill, b: name(e.target), n: amount })
    case 'Heal': return t('combat.log.heal', { skill, n: amount })
    case 'Potion': return t(e.target === 'MP' ? 'combat.log.mpPotion' : 'combat.log.hpPotion', { n: amount })
    case 'Miss': return t('combat.log.miss', { a: name(e.actor), b: name(e.target) })
    case 'Defeat': return t('combat.log.defeat', { b: name(e.target) })
    case 'Enrage': return t('combat.log.enrage', { a: name(e.actor) })
    default: return ''
  }
}

export function percent(value: number, max: number): number {
  return max <= 0 ? 0 : Math.max(0, Math.min(100, (value / max) * 100))
}

/** How the win chance reads: green, amber or red. */
export function chanceTone(winChance: number): 'easy' | 'even' | 'hard' {
  return winChance >= 75 ? 'easy' : winChance >= 40 ? 'even' : 'hard'
}

export const CHANCE_COLORS = { easy: 'text-emerald-300', even: 'text-amber-300', hard: 'text-red-300' } as const

/** Skill tree columns: common skills first, then the class tree, each by tier. */
export function skillTiers(skills: Skill[]): { common: Skill[][]; cls: Skill[][] } {
  const byTier = (list: Skill[]) => {
    const tiers = [...new Set(list.map((s) => s.tier))].sort((a, b) => a - b)
    return tiers.map((tier) => list.filter((s) => s.tier === tier))
  }
  return { common: byTier(skills.filter((s) => !s.class)), cls: byTier(skills.filter((s) => s.class)) }
}

/** Moves a skill one step up or down in the battle order. */
export function moveSkill(order: string[], key: string, dir: -1 | 1): string[] {
  const i = order.indexOf(key)
  const j = i + dir
  if (i < 0 || j < 0 || j >= order.length) return order
  const next = [...order]
  ;[next[i], next[j]] = [next[j], next[i]]
  return next
}

/** "2 sa 05 dk" style time left until an ISO instant. */
export function timeLeft(iso: string, now: number): { h: number; m: number; done: boolean } {
  const ms = Date.parse(iso) - now
  if (ms <= 0) return { h: 0, m: 0, done: true }
  const total = Math.ceil(ms / 60_000)
  return { h: Math.floor(total / 60), m: total % 60, done: false }
}

/** Non-zero parts of a rank perk, in display order (value is a percent, or a count for entries). */
export function perkLines(p: { xpPct: number; goldPct: number; luckPct: number; damagePct: number; hpPct: number; extraEntries: number }) {
  const rows: { key: 'xp' | 'gold' | 'luck' | 'damage' | 'hp' | 'entries'; value: number }[] = [
    { key: 'xp', value: p.xpPct }, { key: 'gold', value: p.goldPct }, { key: 'luck', value: p.luckPct },
    { key: 'damage', value: p.damagePct }, { key: 'hp', value: p.hpPct }, { key: 'entries', value: p.extraEntries },
  ]
  return rows.filter((r) => r.value > 0)
}

/** "13h 05m" until the boost ends; null once it is over. */
export function boostRemaining(endsAt: string | null | undefined, now: number): string | null {
  if (!endsAt) return null
  const ms = new Date(endsAt).getTime() - now
  if (!(ms > 0)) return null
  const mins = Math.ceil(ms / 60000)
  return `${Math.floor(mins / 60)}h ${String(mins % 60).padStart(2, '0')}m`
}

/** Ring and ray count of the rank frame: E has none, S has the most. */
export function rankTier(rank: string | null | undefined): number {
  return Math.max(0, ['E', 'D', 'C', 'B', 'A', 'S'].indexOf(rank ?? 'E'))
}
