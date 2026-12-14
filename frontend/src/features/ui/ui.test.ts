import { describe, expect, it, vi } from 'vitest'
import { applyPreferences, DEFAULT_PREFERENCES, prefersReducedMotion, THEMES } from '../../system-ui/prefs'
import { CHORD_SECONDS, EFFECTS, MELODY_SCALE, MUSIC_CHORDS, playSound } from '../../system-ui/sound'
import { pullDistance, PULL_TRIGGER, swipeOffset, SWIPE_TRIGGER } from '../../system-ui/gestureLogic'
import { onboardingStep, ONBOARDING_STEPS } from './onboardingLogic'
import { THEME_SWATCH } from './AppearancePage'

describe('onboarding gate (G6)', () => {
  const fresh = { onboardingEnabled: true, onboardingCompletedAt: null, healthNoticeAcceptedAt: null }

  it('starts at the awakening for a new hunter', () => {
    expect(onboardingStep(fresh)).toBe('awaken')
    expect(ONBOARDING_STEPS[0]).toBe('awaken')
  })

  it('still asks for the health notice when the admin turned onboarding off', () => {
    expect(onboardingStep({ ...fresh, onboardingEnabled: false })).toBe('health')
    expect(onboardingStep({ ...fresh, onboardingCompletedAt: '2026-12-05' })).toBe('health')
  })

  it('shows nothing once both are done, unless replayed', () => {
    const done = { ...fresh, onboardingCompletedAt: '2026-12-05', healthNoticeAcceptedAt: '2026-12-05' }
    expect(onboardingStep(done)).toBeNull()
    expect(onboardingStep(done, true)).toBe('awaken')
  })
})

describe('gestures (M9)', () => {
  it('pull follows the finger with resistance and a cap', () => {
    expect(pullDistance(-20)).toBe(0)
    expect(pullDistance(40)).toBeLessThan(40)
    expect(pullDistance(10_000)).toBeCloseTo(120)
    expect(pullDistance(200)).toBeGreaterThan(PULL_TRIGGER)
  })

  it('swipe goes left only and ignores vertical scrolls', () => {
    expect(swipeOffset(50, 0)).toBe(0)
    expect(swipeOffset(-60, 10)).toBe(-60)
    expect(swipeOffset(-60, 80)).toBe(0)
    expect(swipeOffset(-500, 0)).toBe(-120)
    expect(Math.abs(swipeOffset(-500, 0))).toBeGreaterThan(SWIPE_TRIGGER)
  })
})

describe('appearance (G4, M10)', () => {
  it('writes the choices onto the root element', () => {
    const el = document.createElement('div')
    applyPreferences({ ...DEFAULT_PREFERENCES, theme: 'crimson', textSize: 'xlarge', palette: 'colorblind', motion: 'reduced' }, el)
    expect(el.dataset).toMatchObject({ theme: 'crimson', textSize: 'xlarge', palette: 'colorblind', motion: 'reduced' })
  })

  it('reduced motion: user choice first, then the OS setting', () => {
    expect(prefersReducedMotion({ ...DEFAULT_PREFERENCES, motion: 'reduced' })).toBe(true)
    expect(prefersReducedMotion({ ...DEFAULT_PREFERENCES, motion: 'full' })).toBe(false)
    vi.stubGlobal('matchMedia', () => ({ matches: true }))
    expect(prefersReducedMotion({ ...DEFAULT_PREFERENCES, motion: 'auto' })).toBe(true)
    vi.unstubAllGlobals()
  })

  it('every theme has a swatch', () => {
    for (const th of THEMES) expect(THEME_SWATCH[th]).toHaveLength(2)
  })
})

describe('sound (G5)', () => {
  it('every effect has audible, ordered notes', () => {
    for (const notes of Object.values(EFFECTS)) {
      expect(notes.length).toBeGreaterThan(0)
      for (const [freq, start, length] of notes) {
        expect(freq).toBeGreaterThan(20)
        expect(start).toBeGreaterThanOrEqual(0)
        expect(length).toBeGreaterThan(0)
      }
    }
    expect(MUSIC_CHORDS.every((c) => c.length === 3)).toBe(true)
  })

  it('has combat effects and a faster fight tempo than the calm music', () => {
    for (const k of ['slash', 'magic', 'heal', 'block', 'gate', 'equip', 'tick'] as const) expect(EFFECTS[k].length).toBeGreaterThan(0)
    expect(CHORD_SECONDS.battle).toBeLessThan(CHORD_SECONDS.calm)
    expect(MELODY_SCALE.length).toBeGreaterThan(4)
  })

  it('does not throw where Web Audio is missing', () => {
    expect(() => playSound('levelUp')).not.toThrow()
  })
})
