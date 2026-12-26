import { describe, expect, it } from 'vitest'
import { heroLook } from './RealisticCharacter'
import type { CharacterAppearance, Part, VisualState } from '../features/character/types'

const part = (key: string, slot: string, shape: string, color: string | null = null): Part => ({
  key, slot, name: { tr: key, en: key }, shape, params: {}, color, color2: null, isDefault: false, unlocked: true, unlock: null, sortOrder: 0,
} as unknown as Part)

const appearance = (parts: Record<string, string>): CharacterAppearance => ({
  body: { type: 'heavy', height: 1.05, width: 1, shoulders: 1, head: 1, legs: 1 }, skinColor: '#c9967a', eyeColor: '#000', hairColor: '#222', beardColor: '#222',
  parts, colors: {}, marks: [], accessories: [],
} as unknown as CharacterAppearance)
const visual = { muscle: 0.5, glow: 0.2, speed: 0, eyeGlow: 0.3, rank: 'D', auraColor: '#38bdf8', mood: 'Idle', sweat: false } as VisualState

describe('heroLook', () => {
  it('maps worn parts to the realistic rig', () => {
    const parts = [part('hair-bun', 'hair', 'bun'), part('torso-armor', 'torso', 'armor', '#475569'), part('legs-joggers', 'legs', 'joggers'), part('head-helmet', 'head', 'helmet'), part('w', 'weapon', 'axe')]
    const l = heroLook(appearance({ hair: 'hair-bun', torso: 'torso-armor', legs: 'legs-joggers', head: 'head-helmet', weapon: 'w' }), parts, visual)
    expect(l).toMatchObject({ hairStyle: 'bun', torso: 'armor', torsoColor: '#475569', legs: 'pants', head: 'helmet', weapon: 'axe', beard: false })
    expect(l.width).toBeGreaterThan(1.1)
  })
  it('falls back to a plain look', () => {
    const l = heroLook(appearance({}), [], visual)
    expect(l).toMatchObject({ torso: 'tank', legs: 'shorts', head: 'none', weapon: 'none', hands: 'none' })
  })
})
