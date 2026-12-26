import type { DistanceUnit, WeightUnit } from './types'

/** I10 — the server stores metric only; conversion happens at the edges of the UI. */
export const KG_PER_LB = 0.45359237
export const M_PER_MI = 1609.344

/** Rounds to `decimals` places without binary floating-point noise. */
const round = (v: number, decimals: number) => Math.round(v * 10 ** decimals) / 10 ** decimals

export function toDisplayWeight(kg: number | null | undefined, unit: WeightUnit): number | null {
  if (kg == null) return null
  return unit === 'Kg' ? round(kg, 2) : round(kg / KG_PER_LB, 1)
}

export function fromDisplayWeight(value: number | null | undefined, unit: WeightUnit): number | null {
  if (value == null || Number.isNaN(value)) return null
  return unit === 'Kg' ? value : Math.round(value * KG_PER_LB * 100) / 100
}

export function toDisplayDistance(meters: number | null | undefined, unit: DistanceUnit): number | null {
  if (meters == null) return null
  return Math.round((unit === 'Km' ? meters / 1000 : meters / M_PER_MI) * 100) / 100
}

export function fromDisplayDistance(value: number | null | undefined, unit: DistanceUnit): number | null {
  if (value == null || Number.isNaN(value)) return null
  return Math.round(unit === 'Km' ? value * 1000 : value * M_PER_MI)
}

export const weightLabel = (unit: WeightUnit) => (unit === 'Kg' ? 'kg' : 'lb')
export const distanceLabel = (unit: DistanceUnit) => (unit === 'Km' ? 'km' : 'mi')

/** "1:05:09" / "4:30" */
export function formatDuration(totalSeconds: number): string {
  const s = Math.max(0, Math.round(totalSeconds))
  const h = Math.floor(s / 3600)
  const m = Math.floor((s % 3600) / 60)
  const sec = s % 60
  const pad = (n: number) => String(n).padStart(2, '0')
  return h > 0 ? `${h}:${pad(m)}:${pad(sec)}` : `${m}:${pad(sec)}`
}

/** Pace per km/mi as "m:ss", or null. */
export function pace(seconds: number, meters: number | null, unit: DistanceUnit): string | null {
  const d = toDisplayDistance(meters, unit)
  if (!d || d <= 0 || seconds <= 0) return null
  return formatDuration(seconds / d)
}
