import type { CharacterAppearance } from '../character/types'
import type { ActiveEffect, Inventory, InventoryEntry, Item, ItemKind, LookOverride, Offer, OfferCategory, Price, Rarity } from './types'
import { ITEM_KINDS, OFFER_CATEGORIES, RARITIES } from './types'

/** J9 — one colour per rarity, used for borders, glows, chest light and particles. */
export const RARITY_COLORS: Record<Rarity, string> = {
  Common: '#94a3b8',
  Rare: '#38bdf8',
  Epic: '#a855f7',
  Legendary: '#f59e0b',
  Mythic: '#ef4444',
}

export const rarityIndex = (r: Rarity) => RARITIES.indexOf(r)
export const rarityColor = (r: Rarity | undefined) => RARITY_COLORS[r ?? 'Common'] ?? RARITY_COLORS.Common

/** Short number for the wallet: 950, 12.4K, 3.1M. */
export function compact(n: number): string {
  const abs = Math.abs(n)
  if (abs < 10_000) return String(Math.round(n))
  if (abs < 1_000_000) return `${(n / 1000).toFixed(abs < 100_000 ? 1 : 0)}K`
  return `${(n / 1_000_000).toFixed(1)}M`
}

export function canAfford(price: Price, wallet: { gold: number; diamonds: number }, count = 1) {
  return price.gold * count <= wallet.gold && price.diamonds * count <= wallet.diamonds
}

/** Why an offer cannot be bought right now, or null when it can. */
export function offerBlock(o: Offer, wallet: { gold: number; diamonds: number }): 'locked' | 'owned' | 'limit' | 'money' | null {
  if (o.locked) return 'locked'
  if (o.owned) return 'owned'
  if (o.dailyLimit > 0 && o.boughtToday >= o.dailyLimit) return 'limit'
  if (!canAfford(o.price, wallet)) return 'money'
  return null
}

export function discountPercent(o: Offer): number {
  const base = o.basePrice.gold + o.basePrice.diamonds * 100
  const now = o.price.gold + o.price.diamonds * 100
  return base > 0 ? Math.max(0, Math.round((1 - now / base) * 100)) : 0
}

export function groupOffers(offers: Offer[]): [OfferCategory, Offer[]][] {
  return OFFER_CATEGORIES.map((c) => [c, offers.filter((o) => o.category === c)] as [OfferCategory, Offer[]]).filter(([, l]) => l.length > 0)
}

/** Inventory entries grouped by item kind, best rarity first inside each group. */
export function groupInventory(inv: Inventory): [ItemKind, InventoryEntry[]][] {
  const kind = (e: InventoryEntry) => inv.catalog[e.itemKey]?.kind ?? 'Material'
  const rank = (e: InventoryEntry) => rarityIndex(inv.catalog[e.itemKey]?.rarity ?? 'Common')
  return ITEM_KINDS.map((k) => [k, inv.items.filter((e) => kind(e) === k).sort((a, b) => rank(b) - rank(a) || b.enhancement - a.enhancement)] as [ItemKind, InventoryEntry[]])
    .filter(([, l]) => l.length > 0)
}

export function isWorn(e: InventoryEntry) {
  return !!e.equippedSlot || !!e.cosmeticSlot || e.isCompanion
}

export function itemName(item: Item | undefined, e?: InventoryEntry) {
  return (lang: string) => {
    if (!item) return e?.itemKey ?? ''
    const base = lang.startsWith('en') ? item.name.en || item.name.tr : item.name.tr
    return e && e.enhancement > 0 ? `${base} +${e.enhancement}` : base
  }
}

/** Remaining time of a timed effect, as "2s 15dk"-style parts. */
export function remaining(endsAt: string, now = Date.now()): { hours: number; minutes: number; done: boolean } {
  const ms = Math.max(0, new Date(endsAt).getTime() - now)
  const minutes = Math.ceil(ms / 60_000)
  return { hours: Math.floor(minutes / 60), minutes: minutes % 60, done: ms <= 0 }
}

export function activeEffects(effects: ActiveEffect[], now = Date.now()) {
  return effects.filter((e) => new Date(e.endsAt).getTime() > now)
}

/** Countdown to the next market rotation as hh:mm:ss. */
export function countdown(resetsAt: string, now = Date.now()): string {
  const s = Math.max(0, Math.floor((new Date(resetsAt).getTime() - now) / 1000))
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${pad(Math.floor(s / 3600))}:${pad(Math.floor((s % 3600) / 60))}:${pad(s % 60)}`
}

/** Bonus values: percentages keep one decimal, flat values are whole. */
export function bonusText(value: number) {
  const v = Math.abs(value) < 10 && value % 1 !== 0 ? value.toFixed(1) : String(Math.round(value))
  return value > 0 ? `+${v}` : v
}

/**
 * C1/C4 — puts worn gear on the character: each override replaces the part of its slot and, when it has one, the colour.
 * Weapon and necklace are gear-only slots; the model draws them from the same `parts` map.
 */
export function applyGear(a: CharacterAppearance, gear: Record<string, LookOverride> | null | undefined): CharacterAppearance {
  if (!gear || Object.keys(gear).length === 0) return a
  const parts: Record<string, string> = { ...a.parts }
  const colors: Record<string, string> = { ...a.colors }
  for (const [slot, o] of Object.entries(gear)) {
    parts[slot] = o.part
    if (o.color) colors[slot] = o.color
    else delete colors[slot]
  }
  return { ...a, parts: parts as CharacterAppearance['parts'], colors: colors as CharacterAppearance['colors'] }
}

/** K4 — the appearance with one more item tried on (preview's look override), keeping the rest of the gear. */
export function tryOn(a: CharacterAppearance, gear: Record<string, LookOverride> | null | undefined, slot: string | null, look: LookOverride | null) {
  const worn = applyGear(a, gear)
  return slot && look ? applyGear(worn, { [slot]: look }) : worn
}

/** Sound and haptic strength of the chest reveal, by the best drop's rarity. */
export function revealStrength(r: Rarity) {
  const i = rarityIndex(r)
  return { particles: 12 + i * 14, pulse: [30, 60, 120, 200, 320][i] ?? 30, shake: i >= 3 }
}

/** Number shown in an effect's text: XP boost is a multiplier (1.25 → 25 %), fatigue relief a share (0.4 → 40 %), potions are flat. */
export function effectAmount(type: string, amount: number): number {
  if (type === 'XpBoost') return Math.round((amount - 1) * 100)
  if (type === 'FatigueRelief') return Math.round(amount * 100)
  return Math.round(amount)
}
