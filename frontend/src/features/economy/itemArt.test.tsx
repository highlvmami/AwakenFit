import { describe, expect, it } from 'vitest'
import { renderToStaticMarkup } from 'react-dom/server'
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs'
import { ItemArt, artKind } from './ItemArt'

const base = { kind: 'Equipment', slot: null, effect: null, look: null, rarity: 'Rare', companion: null } as never

describe('ItemArt', () => {
  it('picks a drawing from slot and key', () => {
    expect(artKind({ ...(base as object), key: 'gear-iron-sword', slot: 'weapon' } as never)).toBe('sword')
    expect(artKind({ ...(base as object), key: 'knight-helm', slot: 'head' } as never)).toBe('helm')
    expect(artKind({ ...(base as object), key: 'shadow-hood', slot: 'head' } as never)).toBe('hood')
    expect(artKind({ ...(base as object), key: 'ring-power', slot: 'ring' } as never)).toBe('ring')
    expect(artKind({ ...(base as object), key: 'chest-iron', kind: 'Chest' } as never)).toBe('chest')
  })
  it('renders svg', () => {
    expect(renderToStaticMarkup(<ItemArt item={{ ...(base as object), key: 'knight-plate', slot: 'torso' } as never} />)).toContain('<svg')
  })
  // Exports every drawing: ART_CATALOG=catalog.json ART_OUT=dir npx vitest run itemArt
  it.runIf(process.env.ART_OUT && process.env.ART_CATALOG)('exports svg files', () => {
    const items = JSON.parse(readFileSync(process.env.ART_CATALOG!, 'utf8')) as Array<{ key: string }>
    mkdirSync(process.env.ART_OUT!, { recursive: true })
    for (const it of items) {
      const svg = renderToStaticMarkup(<ItemArt item={it as never} size={512} />).replace('<svg ', '<svg xmlns="http://www.w3.org/2000/svg" ')
      writeFileSync(`${process.env.ART_OUT}/${it.key}.svg`, svg)
    }
    expect(items.length).toBeGreaterThan(0)
  })
})
