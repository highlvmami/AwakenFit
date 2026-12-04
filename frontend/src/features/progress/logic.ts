import type { Progress, StatCode, StatEffect } from './types'

/** M7 — ease-out cubic between two numbers; t in 0..1. */
export function easeValue(from: number, to: number, t: number): number {
  const p = Math.min(1, Math.max(0, t))
  return from + (to - from) * (1 - (1 - p) ** 3)
}

/** H1 — radar polygon points for values (0..max) on a circle of `radius` around (cx, cy), first axis pointing up. */
export function radarPoints(values: number[], max: number, radius: number, cx: number, cy: number): [number, number][] {
  const n = values.length
  const safeMax = max > 0 ? max : 1
  return values.map((v, i) => {
    const angle = -Math.PI / 2 + (2 * Math.PI * i) / n
    const r = (Math.min(Math.max(v, 0), safeMax) / safeMax) * radius
    return [Math.round((cx + r * Math.cos(angle)) * 100) / 100, Math.round((cy + r * Math.sin(angle)) * 100) / 100]
  })
}

/** A "nice" axis maximum for the radar so small numbers still fill the chart. */
export function radarMax(...series: number[][]): number {
  const m = Math.max(5, ...series.flat())
  const step = m <= 10 ? 5 : m <= 50 ? 10 : m <= 200 ? 25 : 100
  return Math.ceil(m / step) * step
}

/** §4.4 allocation preview: linear sum of each pending point's effect (server sends the effect of one point per stat). */
export function previewAllocation(pending: Partial<Record<StatCode, number>>, effects: Record<string, StatEffect[]>): Record<string, number> {
  const out: Record<string, number> = {}
  for (const [stat, points] of Object.entries(pending)) {
    if (!points) continue
    for (const e of effects[stat] ?? []) out[e.key] = Math.round(((out[e.key] ?? 0) + e.delta * points) * 1000) / 1000
  }
  return out
}

export function pendingTotal(pending: Partial<Record<StatCode, number>>): number {
  return Object.values(pending).reduce<number>((a, b) => a + (b ?? 0), 0)
}

/** Percentage of the current level bar. */
export function levelPercent(p: Pick<Progress, 'xpIntoLevel' | 'xpForNext' | 'isMaxLevel'>): number {
  if (p.isMaxLevel || p.xpForNext <= 0) return 100
  return Math.min(100, Math.round((p.xpIntoLevel / p.xpForNext) * 1000) / 10)
}

/** Formats a derived value with its unit ("12.5%", "1.05x", "205"). */
export function formatDerived(value: number, unit: string): string {
  const v = Math.round(value * 100) / 100
  if (unit === '%') return `${v}%`
  if (unit === 'x') return `${v.toFixed(2)}x`
  if (unit === '/tur') return `${v}`
  return `${v}`
}

/** I8 — 0..1 heat for the muscle map: fatigue is already 0..100, weekly load is scaled to the busiest muscle. */
export function heat(values: Record<string, number>, mode: 'fatigue' | 'week'): Record<string, number> {
  const max = mode === 'fatigue' ? 100 : Math.max(1, ...Object.values(values))
  return Object.fromEntries(Object.entries(values).map(([k, v]) => [k, Math.min(1, Math.max(0, v / max))]))
}
