import { describe, expect, it } from 'vitest'
import type { CharacterAppearance } from '../character/types'
import { activeEffects, applyGear, canAfford, compact, countdown, discountPercent, effectAmount, groupInventory, groupOffers, offerBlock, rarityColor,
  remaining, revealStrength, tryOn } from './logic'
import type { Inventory, Item, Offer } from './types'

const item = (key: string, over: Partial<Item> = {}): Item => ({
  key, name: { tr: key, en: key }, description: { tr: '', en: null }, kind: 'Equipment', rarity: 'Common', icon: '🗡️', slot: 'weapon', stats: {}, bonuses: {},
  set: null, look: null, minLevel: 1, value: 100, sellable: true, effect: null, companion: null, stackable: false, ...over,
})

const offer = (over: Partial<Offer> = {}): Offer => ({
  key: 'o', item: item('x'), quantity: 1, price: { gold: 100, diamonds: 0 }, basePrice: { gold: 100, diamonds: 0 }, inRotation: false, dailyLimit: 0,
  boughtToday: 0, locked: false, minLevel: 1, category: 'gear', owned: false, ...over,
})

const look: CharacterAppearance = {
  body: { type: 'athletic', height: 1, width: 1, shoulders: 1, head: 1, legs: 1 }, skinColor: '#c68642', eyeColor: '#000', hairColor: '#000', beardColor: '#000',
  parts: { torso: 'torso-tank', legs: 'legs-shorts' }, colors: { torso: '#111111' }, marks: [], accessories: [],
}

describe('economy logic', () => {
  it('gives every rarity a colour and falls back to common', () => {
    expect(rarityColor('Mythic')).not.toBe(rarityColor('Common'))
    expect(rarityColor(undefined)).toBe(rarityColor('Common'))
  })

  it('shortens big wallet numbers', () => {
    expect(compact(950)).toBe('950')
    expect(compact(12_400)).toBe('12.4K')
    expect(compact(3_100_000)).toBe('3.1M')
  })

  it('checks prices against the wallet', () => {
    expect(canAfford({ gold: 100, diamonds: 1 }, { gold: 100, diamonds: 1 })).toBe(true)
    expect(canAfford({ gold: 100, diamonds: 0 }, { gold: 150, diamonds: 0 }, 2)).toBe(false)
  })

  it('explains why an offer cannot be bought, in priority order', () => {
    const wallet = { gold: 50, diamonds: 0 }
    expect(offerBlock(offer({ locked: true, owned: true }), wallet)).toBe('locked')
    expect(offerBlock(offer({ owned: true }), wallet)).toBe('owned')
    expect(offerBlock(offer({ dailyLimit: 1, boughtToday: 1 }), wallet)).toBe('limit')
    expect(offerBlock(offer(), wallet)).toBe('money')
    expect(offerBlock(offer(), { gold: 500, diamonds: 0 })).toBeNull()
  })

  it('computes the discount shown on rotation offers', () => {
    expect(discountPercent(offer({ price: { gold: 75, diamonds: 0 } }))).toBe(25)
    expect(discountPercent(offer())).toBe(0)
  })

  it('groups offers by category in shop order and skips empty ones', () => {
    const groups = groupOffers([offer({ key: 'a', category: 'chest' }), offer({ key: 'b', category: 'gear' })])
    expect(groups.map(([c]) => c)).toEqual(['gear', 'chest'])
  })

  it('groups the inventory by kind, rarest first', () => {
    const inv = {
      catalog: { a: item('a'), b: item('b', { rarity: 'Epic' }), p: item('p', { kind: 'Consumable', slot: null }) },
      items: ['a', 'b', 'p'].map((k) => ({ id: k, itemKey: k, quantity: 1, enhancement: 0 })),
    } as unknown as Inventory
    const groups = groupInventory(inv)
    expect(groups[0][0]).toBe('Equipment')
    expect(groups[0][1].map((e) => e.itemKey)).toEqual(['b', 'a'])
    expect(groups[1][0]).toBe('Consumable')
  })

  it('formats effect amounts by type', () => {
    expect(effectAmount('XpBoost', 1.25)).toBe(25)
    expect(effectAmount('FatigueRelief', 0.4)).toBe(40)
    expect(effectAmount('HpPotion', 100)).toBe(100)
  })

  it('counts down to the next rotation and remaining effect time', () => {
    const now = Date.parse('2026-12-06T10:00:00Z')
    expect(countdown('2026-12-06T11:02:03Z', now)).toBe('01:02:03')
    expect(countdown('2026-12-06T09:00:00Z', now)).toBe('00:00:00')
    expect(remaining('2026-12-06T12:30:00Z', now)).toEqual({ hours: 2, minutes: 30, done: false })
    expect(activeEffects([{ id: '1', itemKey: 'x', type: 'XpBoost', amount: 1.2, startsAt: '', endsAt: '2026-12-06T09:00:00Z' }], now)).toHaveLength(0)
  })

  it('puts worn gear over the appearance without touching the saved look', () => {
    const worn = applyGear(look, {
      torso: { part: 'torso-armor', color: '#ff0000', itemKey: 'gear-armor', cosmetic: false },
      weapon: { part: 'weapon-sword-iron', color: null, itemKey: 'gear-iron-sword', cosmetic: false },
    })
    expect(worn.parts.torso).toBe('torso-armor')
    expect(worn.colors.torso).toBe('#ff0000')
    expect((worn.parts as Record<string, string>).weapon).toBe('weapon-sword-iron')
    expect(look.parts.torso).toBe('torso-tank')
    expect(applyGear(look, null)).toBe(look)
  })

  it('drops the user colour when the gear brings none', () => {
    const worn = applyGear(look, { torso: { part: 'torso-armor', color: null, itemKey: 'a', cosmetic: false } })
    expect(worn.colors.torso).toBeUndefined()
  })

  it('tries one item on top of the current gear', () => {
    const gear = { weapon: { part: 'weapon-dagger', color: null, itemKey: 'd', cosmetic: false } }
    const tried = tryOn(look, gear, 'legs', { part: 'legs-greaves', color: null, itemKey: 'g', cosmetic: false })
    expect(tried.parts.legs).toBe('legs-greaves')
    expect((tried.parts as Record<string, string>).weapon).toBe('weapon-dagger')
  })

  it('makes rarer chest reveals stronger', () => {
    expect(revealStrength('Mythic').particles).toBeGreaterThan(revealStrength('Common').particles)
    expect(revealStrength('Legendary').shake).toBe(true)
    expect(revealStrength('Rare').shake).toBe(false)
  })
})
