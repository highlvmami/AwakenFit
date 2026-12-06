import { describe, expect, it } from 'vitest'
import en from '../../i18n/en.json'
import tr from '../../i18n/tr.json'
import {
  clampBody, detectQuality, isWorn, partsOf, PHOTO_SIZES, POSES, poseFor, resolveParts, slotColor, unlockText, wear,
} from './logic'
import type { CharacterAppearance, Part } from './types'

type Dict = Record<string, Record<string, Record<string, string>>>

const part = (key: string, slot: Part['slot'], o: Partial<Part> = {}): Part => ({
  key, slot, name: { tr: key, en: key }, shape: key, params: {}, color: null, color2: null,
  isDefault: false, unlocked: true, unlock: null, sortOrder: 0, ...o,
})

const base = (): CharacterAppearance => ({
  body: { type: 'athletic', height: 1, width: 1, shoulders: 1, head: 1, legs: 1 },
  skinColor: '#c68642', eyeColor: '#3b2f2f', hairColor: '#111111', beardColor: '#111111',
  parts: { hair: 'hair-short', torso: 'torso-tshirt' }, colors: {}, marks: [], accessories: [],
})

describe('character wear', () => {
  it('swaps single slots and removes optional ones', () => {
    const a = wear(base(), 'hair', 'hair-long')
    expect(a.parts.hair).toBe('hair-long')
    expect(wear(a, 'hair', null).parts.hair).toBeUndefined()
  })

  it('toggles marks and stops at the limit of three', () => {
    let a = base()
    for (const k of ['m1', 'm2', 'm3', 'm4']) a = wear(a, 'mark', k)
    expect(a.marks).toEqual(['m1', 'm2', 'm3'])
    a = wear(a, 'mark', 'm2')
    expect(a.marks).toEqual(['m1', 'm3'])
    expect(isWorn(a, 'mark', 'm1')).toBe(true)
    expect(wear(a, 'mark', null).marks).toEqual([])
  })

  it('does not mutate the original appearance', () => {
    const a = base()
    wear(a, 'accessory', 'acc-1')
    wear(a, 'hair', 'hair-long')
    expect(a.accessories).toEqual([])
    expect(a.parts.hair).toBe('hair-short')
  })
})

describe('character parts', () => {
  const parts = [
    part('hair-short', 'hair', { sortOrder: 2 }), part('hair-long', 'hair', { sortOrder: 1 }),
    part('torso-tshirt', 'torso', { color: '#1e293b' }), part('m1', 'mark'),
  ]

  it('lists a slot in sort order', () => {
    expect(partsOf(parts, 'hair').map((p) => p.key)).toEqual(['hair-long', 'hair-short'])
  })

  it('resolves worn parts and skips unknown or wrong-slot keys', () => {
    const a = { ...base(), parts: { hair: 'hair-short', torso: 'hair-long', legs: 'gone' }, marks: ['m1', 'nope'] }
    const r = resolveParts(a, parts)
    expect(r.single.hair?.key).toBe('hair-short')
    expect(r.single.torso).toBeUndefined()
    expect(r.single.legs).toBeUndefined()
    expect(r.marks.map((p) => p.key)).toEqual(['m1'])
  })

  it('picks the clothing colour: user choice, then part, then grey', () => {
    const torso = parts[2]
    expect(slotColor({ ...base(), colors: { torso: '#ff0000' } }, 'torso', torso)).toBe('#ff0000')
    expect(slotColor(base(), 'torso', torso)).toBe('#1e293b')
    expect(slotColor(base(), 'legs', undefined)).toBe('#64748b')
  })
})

describe('character helpers', () => {
  it('clamps body sliders to the allowed range', () => {
    expect(clampBody(2)).toBe(1.15)
    expect(clampBody(0.1)).toBe(0.85)
    expect(clampBody(1.004)).toBe(1)
  })

  it('explains unlock rules with keys present in both languages', () => {
    expect(unlockText(null)).toBeNull()
    const kinds = [
      { kind: 'Level', level: 5 }, { kind: 'Achievement', achievement: 'iron-eater' }, { kind: 'Rank', rank: 'C' },
      { kind: 'Prestige', prestige: 1 }, { kind: 'Event', event: 'winter' },
    ] as const
    for (const k of kinds) {
      const t = unlockText({ level: 0, achievement: null, rank: null, prestige: 0, event: null, ...k })!
      const [, group, leaf] = t.key.split('.')
      expect((en as unknown as Dict).character[group][leaf]).toBeTruthy()
      expect((tr as unknown as Dict).character[group][leaf]).toBeTruthy()
    }
    expect(unlockText({ kind: 'Level', level: 5, achievement: null, rank: null, prestige: 0, event: null })?.values.level).toBe(5)
  })

  it('uses the light mode on weak devices only when the preference is auto', () => {
    expect(detectQuality('high', { cores: 2 })).toBe('high')
    expect(detectQuality('low', { cores: 16 })).toBe('low')
    expect(detectQuality('auto', { cores: 4 })).toBe('low')
    expect(detectQuality('auto', { cores: 8, memory: 2 })).toBe('low')
    expect(detectQuality('auto', { cores: 6, memory: 8, coarse: true, width: 390 })).toBe('low')
    expect(detectQuality('auto', { cores: 8, memory: 8, coarse: true, width: 390 })).toBe('high')
    expect(detectQuality('auto', {})).toBe('high')
  })

  it('switches the standing pose to the K1 mood animations', () => {
    expect(poseFor('stand', 'Celebrate')).toBe(POSES.cheer)
    expect(poseFor(undefined, 'Tired')).toBe(POSES.tired)
    expect(poseFor('flex', 'Tired')).toBe(POSES.flex)
    expect(poseFor('unknown', 'Idle')).toBe(POSES.stand)
  })

  it('exports photos in post, story and square shapes', () => {
    expect(PHOTO_SIZES.post[1] / PHOTO_SIZES.post[0]).toBeCloseTo(1.25)
    expect(PHOTO_SIZES.story[1] / PHOTO_SIZES.story[0]).toBeCloseTo(16 / 9)
    expect(PHOTO_SIZES.square[0]).toBe(PHOTO_SIZES.square[1])
  })
})
