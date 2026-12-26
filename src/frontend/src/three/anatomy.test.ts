import { describe, expect, it } from 'vitest'
import { shade } from './Anatomy'

describe('anatomy shading', () => {
  it('darkens and lightens a skin tone without leaving the colour range', () => {
    const skin = '#c68e6a'
    const lum = (hex: string) => parseInt(hex.slice(1, 3), 16) + parseInt(hex.slice(3, 5), 16) + parseInt(hex.slice(5, 7), 16)
    expect(lum(shade(skin, -0.2))).toBeLessThan(lum(skin))
    expect(lum(shade(skin, 0.1))).toBeGreaterThan(lum(skin))
    expect(shade('#ffffff', 0.5)).toBe('#ffffff')
    expect(shade('#000000', -0.5)).toBe('#000000')
  })
})
