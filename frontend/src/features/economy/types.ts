import type { Localized } from '../training/types'

/** Mirrors AwakenFit.Domain.Economy / Application.Economy (stage 7). */
export const RARITIES = ['Common', 'Rare', 'Epic', 'Legendary', 'Mythic'] as const
export const ITEM_KINDS = ['Equipment', 'Cosmetic', 'Consumable', 'Material', 'Chest', 'Companion'] as const
export const EQUIP_SLOTS = ['weapon', 'head', 'torso', 'hands', 'legs', 'feet', 'ring', 'necklace'] as const
export const EFFECT_TYPES = ['XpBoost', 'StreakShield', 'FatigueRelief', 'HpPotion', 'MpPotion'] as const
export const OFFER_CATEGORIES = ['gear', 'cosmetic', 'potion', 'material', 'chest', 'companion'] as const
export const BONUS_KEYS = ['maxHp', 'maxMp', 'physicalDamage', 'skillDamage', 'defense', 'hitRate', 'dodgeRate', 'critChance', 'critDamage',
  'attackSpeed', 'damageReduction', 'hpRegen', 'mpRegen', 'debuffResist', 'lootChance', 'marketDiscount'] as const

export type Rarity = (typeof RARITIES)[number]
export type ItemKind = (typeof ITEM_KINDS)[number]
export type EquipSlot = (typeof EQUIP_SLOTS)[number]
export type EffectType = (typeof EFFECT_TYPES)[number]
export type OfferCategory = (typeof OFFER_CATEGORIES)[number]

export interface ConsumableEffect { type: EffectType; amount: number; hours: number; isTimed?: boolean }
export interface CompanionSpec { shape: string; color: string; stat: string; perLevel: number; maxBonus: number; bonuses?: Record<string, number> }
export interface ItemLook { part: string; color: string | null }

export interface Item {
  key: string; name: Localized; description: Localized; kind: ItemKind; rarity: Rarity; icon: string; slot: string | null
  stats: Record<string, number>; bonuses: Record<string, number>; set: string | null; look: ItemLook | null; minLevel: number
  value: number; sellable: boolean; effect: ConsumableEffect | null; companion: CompanionSpec | null; stackable: boolean
}

export interface EnhanceCost { target: number; chance: number; gold: number; stones: number; stonesOwned: number }

export interface InventoryEntry {
  id: string; itemKey: string; quantity: number; enhancement: number; equippedSlot: string | null; cosmeticSlot: string | null
  isCompanion: boolean; companionLevel: number | null; stats: Record<string, number>; bonuses: Record<string, number>
  nextEnhance: EnhanceCost | null; sellPrice: number; acquiredAt: string
}

export interface ActiveEffect { id: string; itemKey: string; type: EffectType; amount: number; startsAt: string; endsAt: string }
export interface SetBonus { pieces: number; stats: Record<string, number>; bonuses: Record<string, number> }
export interface GearSet { key: string; name: Localized; pieces: string[]; tiers: SetBonus[]; equipped: number; activeTiers: number[] }
export interface Loadout { equipped: Record<string, string>; cosmetics: Record<string, string>; companion: string | null; showGear: boolean }

/** How a worn item changes one slot of the 3D character. */
export interface LookOverride { part: string; color: string | null; itemKey: string; cosmetic: boolean }
export interface CompanionLook { itemKey: string; shape: string; color: string; level: number; stat: string; bonus: number }

export interface Inventory {
  gold: number; diamonds: number; level: number; items: InventoryEntry[]; catalog: Record<string, Item>; loadout: Loadout
  sets: GearSet[]; effects: ActiveEffect[]; maxEffects: number; companion: CompanionLook | null; looks: Record<string, LookOverride>
}

export interface Price { gold: number; diamonds: number }
export interface Offer {
  key: string; item: Item; quantity: number; price: Price; basePrice: Price; inRotation: boolean; dailyLimit: number
  boughtToday: number; locked: boolean; minLevel: number; category: OfferCategory; owned: boolean; minRank?: string
}
export interface Market {
  day: string; resetsAt: string; gold: number; diamonds: number; level: number; chaDiscount: number; rotationDiscount: number
  rotation: Offer[]; offers: Offer[]
}

export interface DropOdds { itemKey: string; name: Localized; icon: string; rarity: Rarity; percent: number; min: number; max: number }
export interface ChestOdds {
  itemKey: string; rolls: number; goldMin: number; goldMax: number; diamondsMin: number; diamondsMax: number; lootChance: number; odds: DropOdds[]
}
export interface Drop { itemKey: string; quantity: number; rarity: Rarity }
export interface ChestResult { chestKey: string; gold: number; diamonds: number; items: Drop[]; best: Rarity; inventory: Inventory }
export interface EnhanceResult { success: boolean; level: number; chance: number; gold: number; stones: number; inventory: Inventory }

export interface StatLine { key: string; before: number; after: number }
export interface Preview { itemKey: string; slot: string | null; stats: StatLine[]; derived: StatLine[]; look: LookOverride | null }

export interface EconomyBalance {
  priceMultiplier: number; sellRatio: number; rotationSize: number; rotationDiscount: number; maxActiveEffects: number
  enhanceRates: number[]; enhanceStones: number[]; enhanceGoldBase: number; rarityFactors: number[]; enhanceStatPerLevel: number
  stoneItem: string; luckRarityFactor: number
}

export interface EconomyDay { day: string; goldEarned: number; goldSpent: number; diamondsEarned: number; diamondsSpent: number }
export interface TopItem { ref: string; count: number; gold: number; diamonds: number }
export interface EconomyDashboard {
  goldInCirculation: number; diamondsInCirculation: number; holders: number; averageGold: number; medianGold: number
  days: EconomyDay[]; topItems: TopItem[]; weeklyGoldInflation: number; priceMultiplier: number; spentByReason: Record<string, number>
}
