import type { Exercise, Template } from '../training/types'

/** Which weekdays (offset from today) train for N sessions a week: spread out so muscles can recover. */
export const TRAIN_OFFSETS: Record<number, number[]> = {
  2: [0, 3],
  3: [0, 2, 4],
  4: [0, 1, 3, 5],
  5: [0, 1, 3, 4, 6],
  6: [0, 1, 2, 4, 5, 6],
}

/** Which built-in program suits N sessions a week: few days need whole-body sessions, many days can split the body up. */
export const PROGRAM_FOR: Record<number, string> = { 2: 'fullbody', 3: 'fullbody', 4: 'upper-lower', 5: 'split5', 6: 'ppl' }

export interface PlanDay {
  offset: number
  rest: boolean
  template: Template | null
  /** Muscles this session works most, strongest first. */
  muscles: string[]
  /** i18n key suffix explaining the choice. */
  reason: 'freshMuscles' | 'recovery' | 'rest' | 'noTemplates'
}

/** Muscle weight of a template: working sets per primary muscle (secondary counts half). */
export function templateMuscles(tpl: Template, exercises: Map<string, Exercise>): Record<string, number> {
  const out: Record<string, number> = {}
  for (const item of tpl.items) {
    const ex = exercises.get(item.exerciseId)
    if (!ex) continue
    const sets = Math.max(1, item.targetSets)
    for (const m of ex.primaryMuscles) out[m] = (out[m] ?? 0) + sets
    for (const m of ex.secondaryMuscles) out[m] = (out[m] ?? 0) + sets / 2
  }
  return out
}

const decay = (fatigue: Record<string, number>, hours: number, halfLifeHours: number) => {
  const f = Math.pow(0.5, hours / Math.max(1, halfLifeHours))
  return Object.fromEntries(Object.entries(fatigue).map(([m, v]) => [m, v * f]))
}

/** How well a template fits right now: muscles that are rested count, tired ones count against it. */
export function freshness(weights: Record<string, number>, fatigue: Record<string, number>): number {
  const total = Object.values(weights).reduce((s, v) => s + v, 0)
  if (total === 0) return 0
  let score = 0
  for (const [m, w] of Object.entries(weights)) score += (w / total) * (100 - Math.min(100, fatigue[m] ?? 0))
  return score
}

export interface PlanInput {
  templates: Template[]
  exercises: Exercise[]
  fatigue: Record<string, number>
  halfLifeHours: number
  sessionsPerWeek: number
  /** Sport ids to plan for; empty means all. */
  sportIds?: string[]
}

/**
 * Builds a 7-day plan from today. Sessions land on spread-out days; every session takes the template whose muscles are
 * freshest at that moment, tiring those muscles for the days that follow (so the same muscles are not hit on back-to-back days).
 * If almost everything is still tired today, the first session moves to the next training slot.
 */
export function buildPlan(input: PlanInput): PlanDay[] {
  const sessions = Math.min(6, Math.max(2, Math.round(input.sessionsPerWeek)))
  const exercises = new Map(input.exercises.map((e) => [e.id, e]))
  const all = input.templates
    .filter((t) => t.isActive && t.items.length > 0 && (!input.sportIds?.length || input.sportIds.includes(t.sportId)))
    .map((t) => ({ t, w: templateMuscles(t, exercises) }))
    .filter((x) => Object.keys(x.w).length > 0)
  // The program that fits the number of days comes first; other templates are the fallback when it is not installed.
  const preferred = all.filter((x) => x.t.programKey === PROGRAM_FOR[sessions])
  const pool = preferred.length > 0 ? preferred : all
  const offsets = [...TRAIN_OFFSETS[sessions]]
  const days: PlanDay[] = []
  let fatigue = { ...input.fatigue }
  const used = new Map<string, number>()

  const tired = Object.values(fatigue).filter((v) => v >= 60).length
  const skipToday = tired >= 4 && offsets[0] === 0
  if (skipToday) offsets.shift()

  for (let d = 0; d < 7; d++) {
    if (d > 0) fatigue = decay(fatigue, 24, input.halfLifeHours)
    const train = offsets.includes(d)
    if (!train) {
      days.push({ offset: d, rest: true, template: null, muscles: [], reason: d === 0 && skipToday ? 'recovery' : 'rest' })
      continue
    }
    if (pool.length === 0) {
      days.push({ offset: d, rest: true, template: null, muscles: [], reason: 'noTemplates' })
      continue
    }
    // fewer repeats of the same template are better, then the freshest muscles
    const best = pool
      .map((p) => ({ p, score: freshness(p.w, fatigue) - 6 * (used.get(p.t.id) ?? 0) }))
      .sort((a, b) => b.score - a.score || a.p.t.dayOrder - b.p.t.dayOrder)[0].p
    used.set(best.t.id, (used.get(best.t.id) ?? 0) + 1)
    const muscles = Object.entries(best.w).sort((a, b) => b[1] - a[1]).slice(0, 3).map(([m]) => m)
    for (const [m, w] of Object.entries(best.w)) fatigue[m] = Math.min(100, (fatigue[m] ?? 0) + 14 * Math.sqrt(w))
    days.push({ offset: d, rest: false, template: best.t, muscles, reason: 'freshMuscles' })
  }
  return days
}
