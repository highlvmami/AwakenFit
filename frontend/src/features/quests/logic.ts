import type { CalendarDay, Quest, Reward, WeekNumbers } from './types'

/** 0–100, capped; a finished quest is always 100. */
export function questPercent(q: Pick<Quest, 'progress' | 'target' | 'status'>): number {
  if (q.status === 'Completed') return 100
  if (q.target <= 0) return 0
  return Math.max(0, Math.min(100, Math.round((q.progress / q.target) * 100)))
}

const trim = (n: number) => (Number.isInteger(n) ? String(n) : n.toFixed(n < 10 ? 1 : 0))

/** "+45 XP · 30 Gold · STR +1" — the parts of a reward that are not zero. */
export function rewardParts(r: Reward | null | undefined, xpLabel = 'XP', pointsLabel = 'pts', goldLabel = 'gold', diamondsLabel = 'gems'): string[] {
  if (!r) return []
  const parts: string[] = []
  if (r.xp) parts.push(`+${r.xp} ${xpLabel}`)
  if (r.gold) parts.push(`${r.gold} ${goldLabel}`)
  if (r.diamonds) parts.push(`${r.diamonds} ${diamondsLabel}`)
  for (const [k, v] of Object.entries(r.stats ?? {})) if (v) parts.push(`${k} +${trim(v)}`)
  if (r.bonusPoints) parts.push(`+${r.bonusPoints} ${pointsLabel}`)
  return parts
}

/** Progress shown as "7 / 10" with sensible decimals for km and kg. */
export function progressText(progress: number, target: number): string {
  return `${trim(Math.min(progress, target))} / ${trim(target)}`
}

/** Percentage change vs. last week; null when there is nothing to compare. */
export function weekChange(now: number, before: number): number | null {
  if (before <= 0) return now > 0 ? null : 0
  return Math.round(((now - before) / before) * 100)
}

export function compareWeeks(a: WeekNumbers, b: WeekNumbers) {
  return {
    workouts: weekChange(a.workouts, b.workouts),
    minutes: weekChange(a.minutes, b.minutes),
    volumeKg: weekChange(a.volumeKg, b.volumeKg),
    distanceKm: weekChange(a.distanceKm, b.distanceKm),
    xp: weekChange(a.xp, b.xp),
  }
}

const iso = (d: Date) => `${d.getUTCFullYear()}-${String(d.getUTCMonth() + 1).padStart(2, '0')}-${String(d.getUTCDate()).padStart(2, '0')}`
const parse = (s: string) => new Date(`${s}T00:00:00Z`)

export interface CalendarCell { date: string; xp: number; workouts: number; minutes: number; level: number; rest: boolean; inRange: boolean }

/**
 * H7 — GitHub-style grid: columns are weeks (Monday first), rows are weekdays.
 * Intensity level 0–4 comes from the day's XP relative to the busiest day.
 */
export function calendarGrid(from: string, to: string, days: CalendarDay[], restDays: string[]): CalendarCell[][] {
  const byDay = new Map(days.map((d) => [d.date, d]))
  const rest = new Set(restDays)
  const max = Math.max(1, ...days.map((d) => d.xp))
  const start = parse(from)
  start.setUTCDate(start.getUTCDate() - ((start.getUTCDay() + 6) % 7))
  const end = parse(to)
  const weeks: CalendarCell[][] = []
  for (const d = new Date(start); d <= end;) {
    const week: CalendarCell[] = []
    for (let i = 0; i < 7; i++) {
      const key = iso(d)
      const day = byDay.get(key)
      const xp = day?.xp ?? 0
      week.push({
        date: key, xp, workouts: day?.workouts ?? 0, minutes: day?.minutes ?? 0, rest: rest.has(key), inRange: key >= from && key <= to,
        level: !day || day.workouts === 0 ? 0 : Math.min(4, 1 + Math.floor((xp / max) * 3.999)),
      })
      d.setUTCDate(d.getUTCDate() + 1)
    }
    weeks.push(week)
  }
  return weeks
}

/** Monday of the week that holds `day`, shifted by `offset` weeks (ISO dates). */
export function weekStart(day: string, offset = 0): string {
  const d = parse(day)
  d.setUTCDate(d.getUTCDate() - ((d.getUTCDay() + 6) % 7) + offset * 7)
  return iso(d)
}

/** Default deadline for a new goal: four weeks from today. */
export function defaultDeadline(today: string, days = 28): string {
  const d = parse(today)
  d.setUTCDate(d.getUTCDate() + days)
  return iso(d)
}

/** Days left until a deadline (0 on the day itself). */
export function daysLeft(today: string, deadline: string): number {
  return Math.round((parse(deadline).getTime() - parse(today).getTime()) / 86_400_000)
}
