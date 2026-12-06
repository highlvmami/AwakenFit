import { create } from 'zustand'
import { persist } from 'zustand/middleware'

/** G4 themes, G5 sound and M10 accessibility. Mirrors the server's UiPreferences record. */
export const THEMES = ['system', 'crimson', 'shadow', 'emerald'] as const
export const TEXT_SIZES = ['normal', 'large', 'xlarge'] as const
export const PALETTES = ['default', 'colorblind'] as const
export const MOTION_MODES = ['auto', 'reduced', 'full'] as const
export const GRAPHICS_MODES = ['auto', 'low', 'high'] as const

export interface UiPreferences {
  theme: (typeof THEMES)[number]
  textSize: (typeof TEXT_SIZES)[number]
  palette: (typeof PALETTES)[number]
  motion: (typeof MOTION_MODES)[number]
  soundOn: boolean
  effectsVolume: number
  musicOn: boolean
  musicVolume: number
  /** Stage 6 — 3D quality (light mode for weak devices). */
  graphics: (typeof GRAPHICS_MODES)[number]
}

export const DEFAULT_PREFERENCES: UiPreferences = {
  theme: 'system', textSize: 'normal', palette: 'default', motion: 'auto', soundOn: true, effectsVolume: 0.6, musicOn: false, musicVolume: 0.3, graphics: 'auto',
}

interface UiPrefsState {
  prefs: UiPreferences
  set: (p: Partial<UiPreferences>) => void
  replace: (p: UiPreferences) => void
}

/** Cached locally so the right theme paints before the server answers; the server copy wins once loaded. */
export const useUiPrefs = create<UiPrefsState>()(persist((set) => ({
  prefs: DEFAULT_PREFERENCES,
  set: (p) => set((s) => ({ prefs: { ...s.prefs, ...p } })),
  replace: (prefs) => set({ prefs: { ...DEFAULT_PREFERENCES, ...prefs } }),
}), { name: 'af.ui' }))

/** Writes the choices onto <html> as data attributes; CSS does the rest. */
export function applyPreferences(p: UiPreferences, root: HTMLElement = document.documentElement) {
  root.dataset.theme = p.theme
  root.dataset.textSize = p.textSize
  root.dataset.palette = p.palette
  root.dataset.motion = p.motion
}

/** True when animations should be skipped: the user's choice first, then the OS setting. */
export function prefersReducedMotion(p: UiPreferences = useUiPrefs.getState().prefs): boolean {
  if (p.motion === 'reduced') return true
  if (p.motion === 'full') return false
  return typeof window !== 'undefined' && !!window.matchMedia?.('(prefers-reduced-motion: reduce)').matches
}
