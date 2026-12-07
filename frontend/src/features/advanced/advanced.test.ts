import { describe, expect, it } from 'vitest'
import { countReps, haversine, routeDistance, routePath, shouldKeep } from './logic'

describe('advanced training helpers (Stage 11)', () => {
  it('measures distances on the globe', () => {
    // One degree of latitude is about 111.2 km.
    expect(haversine({ lat: 41, lng: 29 }, { lat: 42, lng: 29 })).toBeGreaterThan(111_000)
    expect(haversine({ lat: 41, lng: 29 }, { lat: 42, lng: 29 })).toBeLessThan(111_400)
  })

  it('skips inaccurate fixes when summing a route', () => {
    const pts = [{ lat: 41, lng: 29, t: 0 }, { lat: 41.001, lng: 29, t: 1000, acc: 500 }, { lat: 41.002, lng: 29, t: 2000, acc: 5 }]
    expect(Math.round(routeDistance(pts))).toBe(Math.round(haversine(pts[0], pts[2])))
  })

  it('thins fixes by distance or time', () => {
    const a = { lat: 41, lng: 29, t: 0 }
    expect(shouldKeep(undefined, a)).toBe(true)
    expect(shouldKeep(a, { lat: 41.000001, lng: 29, t: 1000 })).toBe(false)
    expect(shouldKeep(a, { lat: 41.000001, lng: 29, t: 6000 })).toBe(true)
    expect(shouldKeep(a, { lat: 41.0001, lng: 29, t: 1000 })).toBe(true)
  })

  it('counts repetitions from a motion signal', () => {
    // 10 reps at 1 rep / 2 s, 15 fps: each rep has a down and an up burst.
    const fps = 15
    const signal: number[] = []
    for (let i = 0; i < 20 * fps; i++) signal.push(Math.abs(Math.sin((i / fps) * Math.PI)) * 10 + (i % 3) * 0.1)
    expect(countReps(signal, fps)).toBe(10)
    expect(countReps(new Array(100).fill(1), fps)).toBe(0)
  })

  it('draws a route path inside the box', () => {
    const d = routePath([{ lat: 41, lng: 29 }, { lat: 41.01, lng: 29.01 }], 100, 100)
    expect(d.startsWith('M')).toBe(true)
    expect(d).toContain('L')
    expect(routePath([{ lat: 41, lng: 29 }], 100, 100)).toBe('')
  })
})
