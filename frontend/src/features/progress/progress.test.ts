import { describe, expect, it } from 'vitest'
import { easeValue, formatDerived, heat, levelPercent, pendingTotal, previewAllocation, radarMax, radarPoints } from './logic'

describe('easeValue (M7)', () => {
  it('starts at from, ends at to and clamps t', () => {
    expect(easeValue(0, 100, 0)).toBe(0)
    expect(easeValue(0, 100, 1)).toBe(100)
    expect(easeValue(0, 100, 2)).toBe(100)
    expect(easeValue(0, 100, -1)).toBe(0)
  })
  it('eases out (past halfway at t = 0.5)', () => {
    expect(easeValue(0, 100, 0.5)).toBeCloseTo(87.5)
  })
})

describe('radar (H1)', () => {
  it('puts the first axis straight up and scales by max', () => {
    const pts = radarPoints([10, 0, 0, 0], 10, 50, 100, 100)
    expect(pts[0]).toEqual([100, 50])
    expect(pts[1]).toEqual([100, 100])
  })
  it('clamps values above max and below zero', () => {
    const [p] = radarPoints([999, 0, 0], 10, 50, 0, 0)
    expect(p[1]).toBe(-50)
    expect(radarPoints([-5, 0, 0], 10, 50, 0, 0)[0]).toEqual([0, 0])
  })
  it('picks a nice axis maximum', () => {
    expect(radarMax([1, 2])).toBe(5)
    expect(radarMax([7])).toBe(10)
    expect(radarMax([33], [12])).toBe(40)
    expect(radarMax([180])).toBe(200)
    expect(radarMax([420])).toBe(500)
  })
})

describe('allocation preview (§4.4)', () => {
  const effects = { STR: [{ key: 'physicalDamage', delta: 2 }, { key: 'maxHp', delta: 5 }], END: [{ key: 'maxHp', delta: 10 }] }
  it('sums the effect of each pending point', () => {
    expect(previewAllocation({ STR: 3, END: 1 }, effects)).toEqual({ physicalDamage: 6, maxHp: 25 })
  })
  it('ignores zero entries and counts the total', () => {
    expect(previewAllocation({ STR: 0 }, effects)).toEqual({})
    expect(pendingTotal({ STR: 2, AGI: 3, END: 0 })).toBe(5)
  })
})

describe('levelPercent / formatDerived / heat', () => {
  it('computes the level bar', () => {
    expect(levelPercent({ xpIntoLevel: 50, xpForNext: 200, isMaxLevel: false })).toBe(25)
    expect(levelPercent({ xpIntoLevel: 0, xpForNext: 0, isMaxLevel: true })).toBe(100)
  })
  it('formats units', () => {
    expect(formatDerived(12.345, '%')).toBe('12.35%')
    expect(formatDerived(1.05, 'x')).toBe('1.05x')
    expect(formatDerived(205, '')).toBe('205')
  })
  it('maps fatigue on 0..100 and weekly load relative to the busiest muscle', () => {
    expect(heat({ chest: 50, quads: 150 }, 'fatigue')).toEqual({ chest: 0.5, quads: 1 })
    expect(heat({ chest: 20, quads: 40 }, 'week')).toEqual({ chest: 0.5, quads: 1 })
  })
})
