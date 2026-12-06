import type { CharacterAppearance, ClothingSlot, Part, Slot, UnlockRule } from './types'
import { BODY_MAX, BODY_MIN, MAX_ACCESSORIES, MAX_MARKS } from './types'

/** Parts of one slot in display order. */
export function partsOf(parts: Part[], slot: Slot): Part[] {
  return parts.filter((p) => p.slot === slot && !p.itemOnly).sort((a, b) => a.sortOrder - b.sortOrder)
}

/** The parts an appearance wears, by slot (marks and accessories as lists). Unknown keys are skipped. */
export function resolveParts(a: CharacterAppearance, parts: Part[]) {
  const byKey = new Map(parts.map((p) => [p.key, p]))
  const single: Partial<Record<string, Part>> = {}
  for (const [slot, key] of Object.entries(a.parts)) {
    const p = key ? byKey.get(key) : undefined
    if (p && p.slot === slot) single[slot] = p
  }
  const list = (keys: string[], slot: Slot) => keys.map((k) => byKey.get(k)).filter((p): p is Part => !!p && p.slot === slot)
  return { single, marks: list(a.marks, 'mark'), accessories: list(a.accessories, 'accessory') }
}

/** Colour of a clothing slot: the user's choice, else the part's colour, else a neutral grey. */
export function slotColor(a: CharacterAppearance, slot: ClothingSlot, part: Part | undefined): string {
  return a.colors[slot] ?? part?.color ?? '#64748b'
}

/** Puts a part on (or takes an optional one off when `key` is null). Marks and accessories toggle, up to their limit. */
export function wear(a: CharacterAppearance, slot: Slot, key: string | null): CharacterAppearance {
  if (slot === 'mark' || slot === 'accessory') {
    const field = slot === 'mark' ? 'marks' : 'accessories'
    const max = slot === 'mark' ? MAX_MARKS : MAX_ACCESSORIES
    const current = a[field]
    if (!key) return { ...a, [field]: [] }
    if (current.includes(key)) return { ...a, [field]: current.filter((k) => k !== key) }
    if (current.length >= max) return a
    return { ...a, [field]: [...current, key] }
  }
  const parts = { ...a.parts }
  if (key) parts[slot] = key
  else delete parts[slot]
  return { ...a, parts }
}

export function isWorn(a: CharacterAppearance, slot: Slot, key: string): boolean {
  if (slot === 'mark') return a.marks.includes(key)
  if (slot === 'accessory') return a.accessories.includes(key)
  return a.parts[slot] === key
}

export const clampBody = (v: number) => Math.min(BODY_MAX, Math.max(BODY_MIN, Math.round(v * 100) / 100))

/** i18n key and values that explain how a locked part opens. */
export function unlockText(rule: UnlockRule | null): { key: string; values: Record<string, string | number> } | null {
  if (!rule || rule.kind === 'None') return null
  switch (rule.kind) {
    case 'Level': return { key: 'character.unlock.level', values: { level: rule.level } }
    case 'Achievement': return { key: 'character.unlock.achievement', values: { achievement: rule.achievement ?? '' } }
    case 'Rank': return { key: 'character.unlock.rank', values: { rank: rule.rank ?? '' } }
    case 'Prestige': return { key: 'character.unlock.prestige', values: { prestige: rule.prestige } }
    case 'Event': return { key: 'character.unlock.event', values: { event: rule.event ?? '' } }
  }
}

export type Quality = 'low' | 'high'

/** Light mode for weak devices: few cores, little memory or a small touch screen. */
export function detectQuality(pref: 'auto' | 'low' | 'high', env: { cores?: number; memory?: number; coarse?: boolean; width?: number }): Quality {
  if (pref !== 'auto') return pref
  if ((env.cores ?? 8) <= 4) return 'low'
  if ((env.memory ?? 8) <= 4) return 'low'
  if (env.coarse && (env.width ?? 1024) < 500 && (env.cores ?? 8) <= 6) return 'low'
  return 'high'
}

export function browserQualityEnv() {
  if (typeof window === 'undefined') return {}
  const nav = navigator as Navigator & { deviceMemory?: number }
  return {
    cores: nav.hardwareConcurrency, memory: nav.deviceMemory,
    coarse: !!window.matchMedia?.('(pointer: coarse)').matches, width: window.innerWidth,
  }
}

/** K6 — camera angles for the editor, showcase and photo mode. Position and look-at target in metres. */
export const CAMERA_PRESETS = {
  front: { position: [0, 1.25, 3.4], target: [0, 1, 0] },
  threeQuarter: { position: [2.2, 1.45, 2.6], target: [0, 1, 0] },
  side: { position: [3.4, 1.2, 0], target: [0, 1, 0] },
  low: { position: [0.9, 0.35, 2.4], target: [0, 1.15, 0] },
  portrait: { position: [0, 1.6, 1.25], target: [0, 1.55, 0] },
  /** Sidebar card: a little closer and turned, so the character fills a small box. */
  card: { position: [1.1, 1.35, 2.3], target: [0, 1.0, 0] },
} as const
export type CameraPreset = keyof typeof CAMERA_PRESETS

/** K6 — export sizes: a 4:5 post, a 9:16 story (same frame as the H9 share card) and a square. */
export const PHOTO_SIZES = {
  post: [1080, 1350],
  story: [1080, 1920],
  square: [1080, 1080],
} as const
export type PhotoSize = keyof typeof PHOTO_SIZES

/**
 * Joint angles in radians for each pose shape. Shoulder and elbow are [forward, outward]; negative forward raises a limb
 * to the front. Hip is forward swing, spread is sideways, knee bends back, spine leans forward, drop lowers the body (m).
 */
export interface PoseAngles {
  shoulderL: [number, number]; shoulderR: [number, number]; elbowL: [number, number]; elbowR: [number, number]
  hipL: number; hipR: number; kneeL: number; kneeR: number; spine: number; drop: number; spreadL: number; spreadR: number
}

const P = (o: Partial<PoseAngles>): PoseAngles => ({
  shoulderL: [0, 0.12], shoulderR: [0, 0.12], elbowL: [0.1, 0], elbowR: [0.1, 0], hipL: 0, hipR: 0, kneeL: 0, kneeR: 0, spine: 0, drop: 0,
  spreadL: 0.04, spreadR: 0.04, ...o,
})

/** Right-side values are mirrored by the renderer, so poses are written for both sides with the same sign. */
export const POSES: Record<string, PoseAngles> = {
  stand: P({}),
  hero: P({ shoulderL: [0, 0.55], shoulderR: [0, 0.55], elbowL: [0, -1.9], elbowR: [0, -1.9], spreadL: 0.16, spreadR: 0.16 }),
  fight: P({ shoulderL: [-1.1, 0.35], shoulderR: [-0.9, 0.3], elbowL: [1.9, 0], elbowR: [2.1, 0], hipL: -0.35, hipR: 0.3, kneeL: 0.3, kneeR: 0.4, spine: 0.1, drop: 0.04 }),
  flex: P({ shoulderL: [0, 1.5], shoulderR: [0, 1.5], elbowL: [0, 1.9], elbowR: [0, 1.9], spreadL: 0.12, spreadR: 0.12 }),
  meditate: P({ shoulderL: [-0.3, 0.25], shoulderR: [-0.3, 0.25], elbowL: [1.1, 0], elbowR: [1.1, 0], hipL: -1.45, hipR: -1.45, kneeL: 2.5, kneeR: 2.5, spreadL: 0.7, spreadR: 0.7, drop: 0.55 }),
  victory: P({ shoulderL: [0, 2.7], shoulderR: [-3.0, 0.2], elbowL: [0.2, 0], elbowR: [0.3, 0], spreadL: 0.1, spreadR: 0.1 }),
  /** K1 moods. */
  cheer: P({ shoulderL: [0, 2.6], shoulderR: [0, 2.6], elbowL: [0.4, 0], elbowR: [0.4, 0] }),
  tired: P({ shoulderL: [0.1, 0.05], shoulderR: [0.1, 0.05], elbowL: [0.05, 0], elbowR: [0.05, 0], spine: 0.35, kneeL: 0.15, kneeR: 0.15, drop: 0.03 }),
}

export function poseFor(shape: string | undefined, mood: 'Idle' | 'Tired' | 'Celebrate'): PoseAngles {
  const base = shape && POSES[shape] ? shape : 'stand'
  if (base === 'stand' && mood === 'Celebrate') return POSES.cheer
  if (base === 'stand' && mood === 'Tired') return POSES.tired
  return POSES[base]
}

/** Face shape per expression: mouth curve (+smile), brow tilt (+angry) and eye openness. */
export const EXPRESSIONS: Record<string, { mouth: number; brow: number; eyes: number }> = {
  neutral: { mouth: 0, brow: 0, eyes: 1 },
  smile: { mouth: 1, brow: -0.1, eyes: 0.85 },
  focused: { mouth: -0.2, brow: 0.35, eyes: 0.7 },
  angry: { mouth: -0.8, brow: 0.8, eyes: 0.8 },
  smirk: { mouth: 0.5, brow: 0.15, eyes: 0.8 },
}

/** CSS background for a K7 profile background part. */
export function backgroundCss(part: Part | undefined): string {
  const a = part?.color ?? '#0b1a33'
  const b = part?.color2 ?? '#38bdf8'
  return `radial-gradient(ellipse at 50% 20%, ${b}33, transparent 60%), linear-gradient(180deg, ${a}, #020617)`
}
