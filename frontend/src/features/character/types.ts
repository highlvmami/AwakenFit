import type { Localized } from '../training/types'

/** Mirrors AwakenFit.Domain.Character (stage 6). */
export const SINGLE_SLOTS = ['hair', 'beard', 'eyes', 'brows', 'nose', 'mouth', 'head', 'torso', 'hands', 'legs', 'feet', 'pose', 'expression', 'background', 'frame'] as const
export const MULTI_SLOTS = ['mark', 'accessory'] as const
export const OPTIONAL_SLOTS: readonly string[] = ['hair', 'beard', 'head', 'hands', 'frame']
export const CLOTHING_SLOTS = ['head', 'torso', 'hands', 'legs', 'feet'] as const
export const BODY_TYPES = ['slim', 'athletic', 'heavy'] as const
export const BODY_KEYS = ['height', 'width', 'shoulders', 'head', 'legs'] as const
export const BODY_MIN = 0.85
export const BODY_MAX = 1.15
export const MAX_MARKS = 3
export const MAX_ACCESSORIES = 3
export const RANKS = ['E', 'D', 'C', 'B', 'A', 'S'] as const

export type SingleSlot = (typeof SINGLE_SLOTS)[number]
export type Slot = SingleSlot | (typeof MULTI_SLOTS)[number]
export type ClothingSlot = (typeof CLOTHING_SLOTS)[number]

export interface BodyShape { type: (typeof BODY_TYPES)[number]; height: number; width: number; shoulders: number; head: number; legs: number }

export interface CharacterAppearance {
  body: BodyShape
  skinColor: string
  eyeColor: string
  hairColor: string
  beardColor: string
  parts: Partial<Record<SingleSlot, string>>
  colors: Partial<Record<ClothingSlot, string>>
  marks: string[]
  accessories: string[]
}

export type UnlockKind = 'None' | 'Level' | 'Achievement' | 'Rank' | 'Prestige' | 'Event'
export interface UnlockRule { kind: UnlockKind; level: number; achievement: string | null; rank: string | null; prestige: number; event: string | null }

export interface Part {
  key: string; slot: Slot; name: Localized; shape: string; params: Record<string, number>
  color: string | null; color2: string | null; isDefault: boolean; unlocked: boolean; unlock: UnlockRule | null; sortOrder: number
}

export type Mood = 'Idle' | 'Tired' | 'Celebrate'
export interface VisualState { muscle: number; glow: number; speed: number; eyeGlow: number; rank: string; auraColor: string; mood: Mood; sweat: boolean }

export interface SavedLook { slot: number; name: string; appearance: CharacterAppearance; savedAt: string }

export interface Character { appearance: CharacterAppearance; looks: SavedLook[]; lookSlots: number; visual: VisualState; parts: Part[] }

export interface Showcase { userId: string; userName: string; level: number; appearance: CharacterAppearance; visual: VisualState; parts: Part[] }

export interface CharacterVisualSettings {
  muscleFullAt: number; glowFullAt: number; speedFrom: number; speedFullAt: number; eyeGlowFullAt: number
  tiredFatigue: number; sweatHours: number; celebrateHours: number; rankLevels: number[]; rankColors: string[]; lookSlots: number
}
