import { describe, expect, it } from 'vitest'
import en from './en.json'
import tr from './tr.json'

function keys(obj: object, prefix = ''): string[] {
  return Object.entries(obj).flatMap(([k, v]) =>
    typeof v === 'object' && v !== null ? keys(v, `${prefix}${k}.`) : [`${prefix}${k}`])
}

describe('i18n (G4)', () => {
  it('Turkish and English define exactly the same keys', () => {
    expect(keys(en).sort()).toEqual(keys(tr).sort())
  })

  it('never claims end-to-end encryption (spec §9)', () => {
    for (const text of [JSON.stringify(tr), JSON.stringify(en)]) {
      expect(text).not.toMatch(/uçtan uca şifreli(?!.*değil)/i)
      expect(text.toLowerCase()).not.toContain('end-to-end encrypted')
    }
  })
})
