import { useId, type ReactNode } from 'react'
import type { Item, Rarity } from './types'
import { RARITY_COLORS } from './logic'

/**
 * Hand-drawn style item illustrations (dark fantasy, "Solo Leveling" feel): a rune medallion behind a lit, outlined
 * silhouette. Everything is vector, so the same drawings can be exported as SVG files (scripts/export-item-art).
 */

type Palette = { main: string; dark: string; accent: string; light: string }

const SET_PALETTES: Array<[RegExp, Palette]> = [
  [/trainee|wood/, { main: '#a8a29e', dark: '#44403c', accent: '#d6b48c', light: '#e7e5e4' }],
  [/knight|steel|iron/, { main: '#cbd5e1', dark: '#334155', accent: '#38bdf8', light: '#f8fafc' }],
  [/shadow|ghost|void|vampire/, { main: '#4c1d95', dark: '#0b0720', accent: '#c084fc', light: '#a78bfa' }],
  [/berserk|blood|venom/, { main: '#b91c1c', dark: '#2a0707', accent: '#fb923c', light: '#fca5a5' }],
  [/mithril|frost|sprint/, { main: '#67e8f9', dark: '#0e4a5c', accent: '#e0f2fe', light: '#ecfeff' }],
  [/dragon|sun|ember/, { main: '#dc2626', dark: '#450a0a', accent: '#fbbf24', light: '#fecaca' }],
  [/celestial|monarch|titan|gold|sage|luck/, { main: '#fcd34d', dark: '#78350f', accent: '#fff7ad', light: '#fffbeb' }],
]

function paletteFor(item: Pick<Item, 'key' | 'rarity'>): Palette {
  for (const [re, p] of SET_PALETTES) if (re.test(item.key)) return p
  const c = RARITY_COLORS[item.rarity]
  return { main: c, dark: '#0f172a', accent: c, light: '#f1f5f9' }
}

export type ArtKind =
  | 'sword' | 'greatsword' | 'dagger' | 'axe' | 'staff'
  | 'helm' | 'hood' | 'band' | 'plate' | 'cloak' | 'shirt' | 'gauntlet' | 'wraps' | 'greaves' | 'pants' | 'boots'
  | 'ring' | 'necklace' | 'potion' | 'tonic' | 'shield' | 'chest' | 'crystal' | 'pet' | 'unknown'

/** Works out what to draw from the item's slot, key and look. */
export function artKind(item: Pick<Item, 'key' | 'kind' | 'slot' | 'effect' | 'look'>): ArtKind {
  const k = `${item.key} ${item.look?.part ?? ''}`
  if (item.kind === 'Companion') return 'pet'
  if (item.kind === 'Chest') return 'chest'
  if (item.kind === 'Material') return 'crystal'
  if (item.kind === 'Consumable') {
    if (item.effect?.type === 'StreakShield') return 'shield'
    if (item.effect?.type === 'FatigueRelief') return 'tonic'
    return 'potion'
  }
  const slot = item.slot ?? ''
  if (slot === 'weapon' || /sword|blade|dagger|axe|staff|fang/.test(k)) {
    if (/dagger/.test(k)) return 'dagger'
    if (/axe/.test(k)) return 'axe'
    if (/staff/.test(k)) return 'staff'
    if (/great|monarch|sun|fang|celestial|shadow-blade/.test(k)) return 'greatsword'
    return 'sword'
  }
  if (slot === 'head') return /hood|cowl/.test(k) ? 'hood' : /band/.test(k) ? 'band' : 'helm'
  if (slot === 'torso') return /cloak|coat/.test(k) ? 'cloak' : /shirt|tee/.test(k) ? 'shirt' : 'plate'
  if (slot === 'hands') return /wrap|band|glove/.test(k) ? 'wraps' : 'gauntlet'
  if (slot === 'legs') return /jogger|pants/.test(k) ? 'pants' : 'greaves'
  if (slot === 'feet') return 'boots'
  if (slot === 'ring') return 'ring'
  if (slot === 'necklace') return 'necklace'
  if (/hood/.test(k)) return 'hood'
  return 'unknown'
}

export function ItemArt({ item, size = 64, className, bare }: {
  item: Pick<Item, 'key' | 'kind' | 'slot' | 'effect' | 'look' | 'rarity' | 'companion'>; size?: number; className?: string; bare?: boolean
}) {
  const uid = useId().replace(/:/g, '')
  const kind = artKind(item)
  const pal = paletteFor(item)
  const rc = RARITY_COLORS[item.rarity]
  const rank = ['Common', 'Rare', 'Epic', 'Legendary', 'Mythic'].indexOf(item.rarity)
  const g = (n: string) => `${n}${uid}`
  return (
    <svg viewBox="0 0 100 100" width={size} height={size} className={className} aria-hidden role="img">
      <defs>
        <radialGradient id={g('bg')} cx="50%" cy="46%" r="62%">
          <stop offset="0" stopColor={rc} stopOpacity={0.38 + rank * 0.05} />
          <stop offset="1" stopColor="#030712" stopOpacity="0" />
        </radialGradient>
        <linearGradient id={g('m')} x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stopColor={pal.light} />
          <stop offset="0.35" stopColor={pal.main} />
          <stop offset="1" stopColor={pal.dark} />
        </linearGradient>
        <linearGradient id={g('d')} x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stopColor={pal.main} />
          <stop offset="1" stopColor={pal.dark} />
        </linearGradient>
        <radialGradient id={g('gem')} cx="35%" cy="30%" r="75%">
          <stop offset="0" stopColor="#fff" />
          <stop offset="0.3" stopColor={pal.accent} />
          <stop offset="1" stopColor={rc} />
        </radialGradient>
        <filter id={g('glow')} x="-30%" y="-30%" width="160%" height="160%"><feGaussianBlur stdDeviation="2.2" /></filter>
      </defs>
      {!bare && <Medallion rc={rc} rank={rank} bg={g('bg')} />}
      <g strokeLinejoin="round" strokeLinecap="round">
        <Art kind={kind} pal={pal} rc={rc} ids={{ m: g('m'), d: g('d'), gem: g('gem'), glow: g('glow') }} item={item} rank={rank} />
      </g>
      {rank >= 3 && <Sparkles rc={rc} rank={rank} />}
    </svg>
  )
}

function Medallion({ rc, rank, bg }: { rc: string; rank: number; bg: string }) {
  const rays = rank >= 3 ? 12 : 0
  return (
    <g>
      <rect x="2" y="2" width="96" height="96" rx="10" fill="#050b18" stroke={rc} strokeOpacity={0.55 + rank * 0.1} strokeWidth="1.6" />
      <rect x="2" y="2" width="96" height="96" rx="10" fill={`url(#${bg})`} />
      {Array.from({ length: rays }).map((_, i) => (
        <path key={i} d="M50 50 L47 6 L53 6 Z" fill={rc} opacity={0.16} transform={`rotate(${(360 / rays) * i} 50 50)`} />
      ))}
      <circle cx="50" cy="50" r="40" fill="none" stroke={rc} strokeOpacity="0.35" strokeWidth="0.9" strokeDasharray="2 3" />
      <circle cx="50" cy="50" r="34" fill="none" stroke={rc} strokeOpacity="0.22" strokeWidth="0.6" />
      <path d="M50 12 L84 70 L16 70 Z M50 88 L16 30 L84 30 Z" fill="none" stroke={rc} strokeOpacity="0.14" strokeWidth="0.7" />
      <ellipse cx="50" cy="86" rx="26" ry="3.2" fill="#000" opacity="0.5" />
    </g>
  )
}

function Sparkles({ rc, rank }: { rc: string; rank: number }) {
  const pts: Array<[number, number, number]> = [[17, 22, 2.2], [83, 28, 1.7], [78, 78, 2.4], [20, 74, 1.5], [50, 9, 1.6]]
  return (
    <g fill={rc}>
      {pts.slice(0, rank + 1).map(([x, y, r], i) => (
        <path key={i} d={`M${x} ${y - r * 2} L${x + r * 0.5} ${y - r * 0.5} L${x + r * 2} ${y} L${x + r * 0.5} ${y + r * 0.5} L${x} ${y + r * 2} L${x - r * 0.5} ${y + r * 0.5} L${x - r * 2} ${y} L${x - r * 0.5} ${y - r * 0.5} Z`} opacity="0.9" />
      ))}
    </g>
  )
}

type Ids = { m: string; d: string; gem: string; glow: string }
const OUT = '#020617'

function Art({ kind, pal, rc, ids, item, rank }: { kind: ArtKind; pal: Palette; rc: string; ids: Ids; item: { key: string; companion: Item['companion'] }; rank: number }): ReactNode {
  const m = `url(#${ids.m})`
  const d = `url(#${ids.d})`
  const gem = `url(#${ids.gem})`
  const st = { stroke: OUT, strokeWidth: 1.6 }
  const edge = { stroke: pal.light, strokeWidth: 0.7, opacity: 0.8, fill: 'none' }
  const rune = rank >= 2

  switch (kind) {
    case 'sword':
    case 'greatsword': {
      const big = kind === 'greatsword'
      const w = big ? 7.5 : 5
      return (
        <g transform="rotate(38 50 50)">
          {rank >= 3 && <path d={`M50 ${big ? 4 : 10} L${50 + w} 62 L${50 - w} 62 Z`} fill={rc} opacity="0.55" filter={`url(#${ids.glow})`} />}
          <path d={`M50 ${big ? 3 : 9} L${50 + w} ${big ? 14 : 17} L${50 + w} 62 L50 66 L${50 - w} 62 L${50 - w} ${big ? 14 : 17} Z`} fill={m} {...st} />
          <path d={`M50 ${big ? 7 : 13} L50 63`} {...edge} />
          <path d={`M${50 + w * 0.45} ${big ? 18 : 22} L${50 + w * 0.45} 58`} stroke={pal.dark} strokeWidth="0.8" opacity="0.7" />
          {rune && [26, 36, 46].map((y) => <path key={y} d={`M47.5 ${y} L52.5 ${y}`} stroke={pal.accent} strokeWidth="1" />)}
          <path d={`M${big ? 33 : 36} 64 Q50 ${big ? 58 : 60} ${big ? 67 : 64} 64 L${big ? 64 : 62} 69 Q50 66 ${big ? 36 : 38} 69 Z`} fill={d} {...st} />
          <circle cx="50" cy="65.5" r="2.4" fill={gem} stroke={OUT} strokeWidth="0.8" />
          <rect x="47" y="69" width="6" height="15" rx="2" fill="#1c1917" {...st} />
          {[72, 76, 80].map((y) => <path key={y} d={`M47 ${y} L53 ${y + 1.5}`} stroke={pal.accent} strokeWidth="0.8" />)}
          <circle cx="50" cy="87" r="3.4" fill={d} {...st} />
        </g>
      )
    }
    case 'dagger':
      return (
        <g transform="rotate(32 50 50)">
          {rank >= 3 && <path d="M50 18 Q60 42 50 62 Q40 42 50 18" fill={rc} opacity="0.5" filter={`url(#${ids.glow})`} />}
          <path d="M50 16 Q61 38 56.5 60 L50 64 L43.5 60 Q39 38 50 16 Z" fill={m} {...st} />
          <path d="M50 20 L50 60" {...edge} />
          <path d="M38 62 Q50 57 62 62 L60 67 Q50 64 40 67 Z" fill={d} {...st} />
          <rect x="47" y="67" width="6" height="14" rx="2.4" fill="#1c1917" {...st} />
          <path d="M47 71 L53 72.5 M47 75 L53 76.5" stroke={pal.accent} strokeWidth="0.8" />
          <circle cx="50" cy="84" r="3" fill={gem} stroke={OUT} strokeWidth="0.8" />
        </g>
      )
    case 'axe':
      return (
        <g transform="rotate(30 50 50)">
          <rect x="47.4" y="12" width="5.2" height="76" rx="2.4" fill="#57300f" {...st} />
          {[34, 44, 54, 64].map((y) => <path key={y} d={`M47.4 ${y} L52.6 ${y + 2}`} stroke="#92400e" strokeWidth="1" />)}
          {rank >= 3 && <path d="M52 16 Q82 18 80 42 Q70 38 52 40 Z" fill={rc} opacity="0.5" filter={`url(#${ids.glow})`} />}
          <path d="M52 15 Q84 14 82 44 Q74 36 52 40 Z" fill={m} {...st} />
          <path d="M48 15 Q16 14 18 44 Q26 36 48 40 Z" fill={m} {...st} />
          <path d="M55 20 Q75 20 76 36" {...edge} /><path d="M45 20 Q25 20 24 36" {...edge} />
          <rect x="44" y="12" width="12" height="30" rx="3" fill={d} {...st} />
          <circle cx="50" cy="27" r="3.4" fill={gem} stroke={OUT} strokeWidth="0.8" />
          <circle cx="50" cy="89" r="3" fill={d} {...st} />
        </g>
      )
    case 'staff':
      return (
        <g transform="rotate(26 50 50)">
          <rect x="47.3" y="26" width="5.4" height="64" rx="2.6" fill="#44250d" {...st} />
          {[40, 54, 68].map((y) => <rect key={y} x="46.4" y={y} width="7.2" height="3.2" rx="1" fill={d} stroke={OUT} strokeWidth="0.8" />)}
          <path d="M50 30 Q36 24 38 12 Q41 20 50 22 Q59 20 62 12 Q64 24 50 30 Z" fill={m} {...st} />
          <circle cx="50" cy="16" r="9" fill={rc} opacity="0.55" filter={`url(#${ids.glow})`} />
          <circle cx="50" cy="16" r="6.4" fill={gem} stroke={OUT} strokeWidth="1.2" />
          <circle cx="47.6" cy="13.6" r="1.6" fill="#fff" opacity="0.9" />
        </g>
      )
    case 'helm':
      return (
        <g>
          {rank >= 2 && <path d="M50 12 Q44 2 50 0 Q56 2 50 12" fill="none" />}
          <path d="M50 12 L54 26 L46 26 Z" fill={rc} {...st} strokeWidth="1" />
          <path d="M24 56 Q22 24 50 20 Q78 24 76 56 L72 74 L60 70 L60 58 L40 58 L40 70 L28 74 Z" fill={m} {...st} />
          <path d="M30 52 Q31 31 50 27" {...edge} />
          <path d="M33 50 L67 50 L66 58 L34 58 Z" fill="#020617" stroke={OUT} strokeWidth="1" />
          <path d="M50 28 L50 70" stroke={pal.dark} strokeWidth="1.1" />
          <path d="M41 51 L48 51 M52 51 L59 51" stroke={pal.accent} strokeWidth="1.7" />
          <path d="M22 54 L30 54 L28 74 L24 66 Z M78 54 L70 54 L72 74 L76 66 Z" fill={d} {...st} strokeWidth="1.2" />
          {rank >= 1 && <circle cx="50" cy="35" r="3" fill={gem} stroke={OUT} strokeWidth="0.8" />}
        </g>
      )
    case 'hood':
      return (
        <g>
          <path d="M50 10 Q80 14 82 52 L84 82 Q70 76 66 62 L34 62 Q30 76 16 82 L18 52 Q20 14 50 10 Z" fill={d} {...st} />
          <path d="M50 18 Q70 20 71 48 Q71 62 50 66 Q29 62 29 48 Q30 20 50 18 Z" fill="#02030a" stroke={OUT} strokeWidth="1.2" />
          <path d="M38 46 L46 48 L44 51 Z M62 46 L54 48 L56 51 Z" fill={rc} />
          <circle cx="42" cy="48" r="4.6" fill={rc} opacity="0.5" filter={`url(#${ids.glow})`} /><circle cx="58" cy="48" r="4.6" fill={rc} opacity="0.5" filter={`url(#${ids.glow})`} />
          <path d="M26 24 Q30 14 50 12 M74 24 Q70 14 50 12" {...edge} />
          <path d="M22 72 Q30 66 34 62 M78 72 Q70 66 66 62" stroke={pal.accent} strokeWidth="0.9" fill="none" />
        </g>
      )
    case 'band':
      return (
        <g>
          <path d="M16 38 Q50 24 84 38 L84 54 Q50 40 16 54 Z" fill={m} {...st} />
          <path d="M20 44 Q50 31 80 44" stroke={pal.accent} strokeWidth="1" fill="none" strokeDasharray="3 2" />
          <path d="M84 42 L96 52 L88 56 L92 68 L82 58 Z" fill={d} {...st} strokeWidth="1.2" />
          <path d="M82 44 L92 38 L90 48 Z" fill={d} {...st} strokeWidth="1.2" />
          <circle cx="50" cy="38.6" r="4" fill={gem} stroke={OUT} strokeWidth="1" />
        </g>
      )
    case 'plate':
      return (
        <g>
          <path d="M14 34 Q14 22 28 20 L36 26 L22 46 L12 44 Z" fill={d} {...st} /><path d="M86 34 Q86 22 72 20 L64 26 L78 46 L88 44 Z" fill={d} {...st} />
          <path d="M30 20 Q50 30 70 20 L76 30 L74 56 Q72 74 66 82 L34 82 Q28 74 26 56 L24 30 Z" fill={m} {...st} />
          <path d="M34 26 Q50 33 66 26" {...edge} />
          <path d="M50 30 L50 80" stroke={pal.dark} strokeWidth="1.2" />
          <path d="M32 58 Q50 66 68 58 M34 70 Q50 77 66 70" stroke={pal.dark} strokeWidth="1.1" fill="none" />
          <path d="M50 36 L58 44 L50 58 L42 44 Z" fill={gem} stroke={OUT} strokeWidth="1.1" />
          {rune && <path d="M30 40 L30 50 M70 40 L70 50" stroke={pal.accent} strokeWidth="1.6" />}
          <path d="M34 82 L38 90 L62 90 L66 82" fill={d} {...st} strokeWidth="1.2" />
        </g>
      )
    case 'cloak':
      return (
        <g>
          <path d="M34 14 Q50 22 66 14 L82 40 L90 88 Q70 80 62 90 Q50 82 38 90 Q30 80 10 88 L18 40 Z" fill={m} {...st} />
          <path d="M34 14 Q50 30 66 14 L62 26 Q50 36 38 26 Z" fill={d} {...st} strokeWidth="1.2" />
          <path d="M38 34 L34 86 M50 38 L50 86 M62 34 L66 86" stroke={pal.dark} strokeWidth="1" opacity="0.7" fill="none" />
          <path d="M20 46 Q32 54 36 70 M80 46 Q68 54 64 70" {...edge} />
          <circle cx="50" cy="26" r="4" fill={gem} stroke={OUT} strokeWidth="1" />
          <path d="M12 86 Q30 78 38 88 M88 86 Q70 78 62 88" stroke={pal.accent} strokeWidth="1" fill="none" />
        </g>
      )
    case 'shirt':
      return (
        <g>
          <path d="M34 18 Q50 28 66 18 L90 32 L80 50 L72 45 L72 84 L28 84 L28 45 L20 50 L10 32 Z" fill={m} {...st} />
          <path d="M34 18 Q50 32 66 18" stroke={OUT} strokeWidth="1.4" fill="none" />
          <path d="M34 20 Q50 34 66 20" {...edge} />
          <path d="M28 70 L72 70" stroke={pal.accent} strokeWidth="1.4" strokeDasharray="3 2" />
          <path d="M50 44 L56 52 L50 62 L44 52 Z" fill={gem} stroke={OUT} strokeWidth="0.9" />
        </g>
      )
    case 'gauntlet':
      return (
        <g>
          <path d="M30 58 L28 82 L66 82 L66 58 Z" fill={d} {...st} />
          {[0, 1, 2].map((i) => <path key={i} d={`M32 ${64 + i * 6} L64 ${64 + i * 6}`} stroke={pal.light} strokeWidth="0.7" opacity="0.6" />)}
          <path d="M26 56 L26 34 Q26 24 34 24 L36 18 Q40 14 44 18 L46 14 Q51 10 54 15 L56 14 Q61 12 62 18 L64 22 Q70 22 70 30 L70 56 Q60 62 48 62 Q36 62 26 56 Z" fill={m} {...st} />
          <path d="M36 34 L36 52 M46 30 L46 52 M56 32 L56 52" stroke={pal.dark} strokeWidth="1.4" />
          <path d="M28 40 Q16 42 20 52 Q24 58 30 54" fill={m} {...st} />
          <path d="M34 26 Q48 22 64 28" {...edge} />
          <circle cx="48" cy="56" r="3.4" fill={gem} stroke={OUT} strokeWidth="0.9" />
        </g>
      )
    case 'wraps':
      return (
        <g>
          <path d="M30 80 L30 40 Q30 28 40 26 L44 20 Q48 16 52 20 L54 18 Q60 16 62 22 L66 26 Q72 28 72 38 L70 80 Q50 88 30 80 Z" fill={m} {...st} />
          {[34, 44, 54, 64, 74].map((y, i) => <path key={y} d={`M${i % 2 ? 31 : 30} ${y} L${i % 2 ? 70 : 71} ${y - 5}`} stroke={pal.dark} strokeWidth="2.2" opacity="0.65" />)}
          <path d="M32 42 Q20 44 24 56 Q28 62 34 58" fill={m} {...st} />
          <path d="M36 32 Q50 27 66 34" {...edge} />
          <path d="M70 76 Q82 80 84 90 Q76 86 66 86" fill={d} {...st} strokeWidth="1.2" />
        </g>
      )
    case 'greaves':
    case 'pants': {
      const plated = kind === 'greaves'
      return (
        <g>
          <path d="M24 12 L76 12 L78 28 L66 88 L52 88 L50 40 L48 88 L34 88 L22 28 Z" fill={plated ? m : d} {...st} />
          <path d="M24 16 L76 16" stroke={pal.accent} strokeWidth="1.6" />
          {plated && <>
            <path d="M28 40 Q36 34 44 40 L42 52 Q36 56 30 52 Z" fill={d} {...st} strokeWidth="1.2" />
            <path d="M72 40 Q64 34 56 40 L58 52 Q64 56 70 52 Z" fill={d} {...st} strokeWidth="1.2" />
            <circle cx="36" cy="46" r="2.2" fill={gem} /><circle cx="64" cy="46" r="2.2" fill={gem} />
            <path d="M32 70 L46 70 M54 70 L68 70" stroke={pal.dark} strokeWidth="1.2" />
          </>}
          {!plated && <path d="M24 30 L36 30 M64 30 L76 30 M30 60 L40 60 M60 60 L70 60" stroke={pal.accent} strokeWidth="1.4" />}
          <path d="M30 20 L28 34 M70 20 L72 34" {...edge} />
        </g>
      )
    }
    case 'boots':
      return (
        <g>
          <path d="M30 14 L56 14 L58 56 Q74 58 86 70 Q90 80 82 84 L28 84 Q22 82 24 72 Z" fill={m} {...st} />
          <path d="M28 24 L58 24" stroke={pal.dark} strokeWidth="2" /><path d="M28 34 L58 34" stroke={pal.accent} strokeWidth="1.2" strokeDasharray="3 2" />
          <path d="M24 78 L86 78 L84 86 L24 86 Z" fill="#111827" {...st} strokeWidth="1.2" />
          <path d="M34 20 L34 56" {...edge} />
          <path d="M62 62 L78 66" stroke={pal.light} strokeWidth="1.2" opacity="0.8" />
          {rank >= 2 && <path d="M18 56 L30 62 L20 66 Z M10 52 L24 58 L12 62 Z" fill={rc} opacity="0.7" />}
        </g>
      )
    case 'ring':
      return (
        <g>
          <ellipse cx="50" cy="60" rx="24" ry="25" fill="none" stroke={OUT} strokeWidth="9" />
          <ellipse cx="50" cy="60" rx="24" ry="25" fill="none" stroke={m} strokeWidth="6.4" />
          <path d="M30 50 Q34 36 46 34" stroke={pal.light} strokeWidth="1.2" fill="none" opacity="0.8" />
          <path d="M34 22 L50 12 L66 22 L62 38 L38 38 Z" fill={d} {...st} />
          <path d="M40 24 L50 17 L60 24 L57 34 L43 34 Z" fill={gem} stroke={OUT} strokeWidth="1" />
          <path d="M50 17 L50 34 M40 24 L60 24" stroke="#fff" strokeWidth="0.6" opacity="0.7" />
          <circle cx="50" cy="26" r="9" fill={rc} opacity="0.4" filter={`url(#${ids.glow})`} />
        </g>
      )
    case 'necklace':
      return (
        <g>
          <path d="M18 14 Q20 62 50 66 Q80 62 82 14" fill="none" stroke={OUT} strokeWidth="5" />
          <path d="M18 14 Q20 62 50 66 Q80 62 82 14" fill="none" stroke={m} strokeWidth="2.8" strokeDasharray="4 1.6" />
          <path d="M50 64 L42 72 L50 90 L58 72 Z" fill={d} {...st} />
          <path d="M50 68 L45 73 L50 84 L55 73 Z" fill={gem} stroke={OUT} strokeWidth="0.9" />
          <circle cx="50" cy="76" r="9" fill={rc} opacity="0.35" filter={`url(#${ids.glow})`} />
        </g>
      )
    case 'potion':
    case 'tonic': {
      const t = (item as { key: string }).key
      const liquid = /mp|mana/.test(t) ? '#3b82f6' : /hp|health/.test(t) ? '#ef4444' : /xp/.test(t) ? '#a855f7' : '#22c55e'
      if (kind === 'tonic') {
        return (
          <g>
            <path d="M24 44 L76 44 Q76 76 50 80 Q24 76 24 44 Z" fill="#0b1626" {...st} />
            <path d="M26 52 L74 52 Q72 74 50 77 Q28 74 26 52 Z" fill={liquid} opacity="0.85" />
            <ellipse cx="50" cy="44" rx="26" ry="5" fill="#16314f" {...st} strokeWidth="1.2" /><ellipse cx="50" cy="45" rx="22" ry="3.4" fill={liquid} />
            <path d="M76 52 Q92 52 88 66 Q84 74 72 70" fill="none" stroke={OUT} strokeWidth="4" /><path d="M76 52 Q90 52 86 65 Q83 72 73 69" fill="none" stroke={pal.main} strokeWidth="2" />
            <path d="M40 34 Q36 24 42 18 M52 34 Q48 22 54 14" stroke="#a7f3d0" strokeWidth="1.6" fill="none" opacity="0.7" />
            <rect x="34" y="80" width="32" height="5" rx="2.4" fill="#111827" {...st} strokeWidth="1.2" />
          </g>
        )
      }
      const big = /large|huge/.test(t)
      return (
        <g>
          <circle cx="50" cy="62" r={big ? 30 : 26} fill={liquid} opacity="0.32" filter={`url(#${ids.glow})`} />
          <path d="M42 14 L58 14 L58 32 Q82 40 82 64 Q82 86 50 86 Q18 86 18 64 Q18 40 42 32 Z" fill="#0b1626" {...st} />
          <path d="M22 62 Q22 50 50 50 Q78 50 78 62 Q78 82 50 83 Q22 82 22 62 Z" fill={liquid} />
          <path d="M22 62 Q36 56 50 62 Q64 68 78 62 Q78 56 50 50 Q22 50 22 62" fill="#fff" opacity="0.25" />
          <circle cx="38" cy="70" r="2.4" fill="#fff" opacity="0.5" /><circle cx="60" cy="74" r="1.6" fill="#fff" opacity="0.5" /><circle cx="52" cy="62" r="1.2" fill="#fff" opacity="0.5" />
          <path d="M26 56 Q22 66 28 76" stroke="#fff" strokeWidth="2" fill="none" opacity="0.5" />
          <rect x="40" y="8" width="20" height="10" rx="3" fill="#7c4a1d" {...st} strokeWidth="1.3" /><path d="M42 12 L58 12" stroke="#b9763a" strokeWidth="1" />
          <path d="M40 22 L60 22 L60 28 L40 28 Z" fill={d} {...st} strokeWidth="1" />
          {big && <path d="M50 66 L54 72 L50 78 L46 72 Z" fill="#fff" opacity="0.6" />}
        </g>
      )
    }
    case 'shield':
      return (
        <g>
          <path d="M50 8 L84 20 L82 52 Q78 76 50 92 Q22 76 18 52 L16 20 Z" fill={m} {...st} />
          <path d="M50 16 L76 25 L74 50 Q70 68 50 80 Q30 68 26 50 L24 25 Z" fill={d} stroke={OUT} strokeWidth="1.2" />
          <path d="M50 28 L64 34 L62 50 Q58 60 50 66 Q42 60 38 50 L36 34 Z" fill={gem} stroke={OUT} strokeWidth="1" />
          <path d="M50 28 L50 66 M37 42 L63 42" stroke="#fff" strokeWidth="0.7" opacity="0.6" />
        </g>
      )
    case 'chest': {
      const gold = /golden/.test(item.key)
      const iron = /iron/.test(item.key)
      const wood = gold ? '#5b3a12' : iron ? '#2b3445' : '#6b4423'
      const band = gold ? '#fbbf24' : iron ? '#94a3b8' : '#a8742f'
      return (
        <g>
          {gold && <ellipse cx="50" cy="54" rx="40" ry="26" fill={rc} opacity="0.4" filter={`url(#${ids.glow})`} />}
          <path d="M14 52 L14 80 Q50 90 86 80 L86 52 Z" fill={wood} {...st} />
          <path d="M14 52 Q14 22 50 20 Q86 22 86 52 Z" fill={wood} {...st} />
          <path d="M14 52 L86 52" stroke={OUT} strokeWidth="1.6" />
          {[24, 76].map((x) => <path key={x} d={`M${x} 26 L${x} 83`} stroke={band} strokeWidth="5" opacity="0.95" />)}
          <path d="M14 52 Q14 22 50 20 Q86 22 86 52" fill="none" stroke={band} strokeWidth="2.2" />
          <path d="M14 80 Q50 90 86 80" fill="none" stroke={band} strokeWidth="2.2" />
          <rect x="43" y="46" width="14" height="16" rx="3" fill={band} {...st} strokeWidth="1.3" /><circle cx="50" cy="53" r="2.4" fill="#0b1220" /><path d="M50 55 L50 59" stroke="#0b1220" strokeWidth="1.6" />
          {gold && <path d="M22 40 L24 34 L26 40 L32 42 L26 44 L24 50 L22 44 L16 42 Z" fill="#fff7ad" opacity="0.85" />}
        </g>
      )
    }
    case 'crystal':
      return (
        <g>
          <circle cx="50" cy="52" r="26" fill={rc} opacity="0.35" filter={`url(#${ids.glow})`} />
          <path d="M50 8 L70 36 L62 82 L38 82 L30 36 Z" fill={m} {...st} />
          <path d="M50 8 L50 82 M30 36 L70 36 M50 8 L62 82 M50 8 L38 82" stroke={pal.light} strokeWidth="0.7" opacity="0.7" fill="none" />
          <path d="M74 50 L84 64 L78 86 L66 86 L62 64 Z" fill={d} {...st} strokeWidth="1.2" opacity="0.95" />
          <path d="M26 56 L18 66 L22 84 L34 84 L38 66 Z" fill={d} {...st} strokeWidth="1.2" opacity="0.9" />
        </g>
      )
    case 'pet':
      return <Pet shape={item.companion?.shape ?? 'wolf'} color={item.companion?.color ?? pal.main} rc={rc} />
    default:
      return (
        <g>
          <rect x="24" y="30" width="52" height="46" rx="6" fill={m} {...st} />
          <path d="M24 44 L76 44" stroke={OUT} strokeWidth="1.4" />
          <circle cx="50" cy="56" r="5" fill={gem} stroke={OUT} strokeWidth="1" />
        </g>
      )
  }
}

function Pet({ shape, color, rc }: { shape: string; color: string; rc: string }) {
  const body = color
  const eye = '#fde68a'
  const ol = { stroke: OUT, strokeWidth: 1.6 }
  switch (shape) {
    case 'slime':
      return (
        <g>
          <path d="M16 78 Q12 52 34 40 Q50 28 66 40 Q88 52 84 78 Q50 90 16 78 Z" fill={body} {...ol} opacity="0.95" />
          <path d="M26 50 Q34 40 46 38" stroke="#fff" strokeWidth="3" fill="none" opacity="0.55" />
          <circle cx="38" cy="62" r="4.4" fill="#fff" stroke={OUT} strokeWidth="1" /><circle cx="62" cy="62" r="4.4" fill="#fff" stroke={OUT} strokeWidth="1" />
          <circle cx="39" cy="63" r="2.2" fill="#020617" /><circle cx="63" cy="63" r="2.2" fill="#020617" />
          <path d="M44 72 Q50 77 56 72" stroke={OUT} strokeWidth="1.6" fill="none" />
          <circle cx="70" cy="48" r="3" fill="#fff" opacity="0.45" />
        </g>
      )
    case 'owl':
      return (
        <g>
          <path d="M10 44 Q16 70 34 76 L34 44 Z M90 44 Q84 70 66 76 L66 44 Z" fill={body} {...ol} />
          <path d="M26 34 L30 14 L42 26 Q50 24 58 26 L70 14 L74 34 Q80 52 74 70 Q64 88 50 88 Q36 88 26 70 Q20 52 26 34 Z" fill={body} {...ol} />
          <path d="M36 64 Q50 84 64 64 Q50 72 36 64 Z" fill="#fff" opacity="0.4" />
          <circle cx="40" cy="44" r="10" fill="#f8fafc" stroke={OUT} strokeWidth="1.4" /><circle cx="60" cy="44" r="10" fill="#f8fafc" stroke={OUT} strokeWidth="1.4" />
          <circle cx="41" cy="45" r="5.4" fill={rc} /><circle cx="59" cy="45" r="5.4" fill={rc} />
          <circle cx="41" cy="45" r="2.4" fill="#020617" /><circle cx="59" cy="45" r="2.4" fill="#020617" />
          <path d="M46 52 L54 52 L50 60 Z" fill="#f59e0b" stroke={OUT} strokeWidth="1" />
          <path d="M40 88 L38 94 M46 88 L46 94 M54 88 L54 94 M60 88 L62 94" stroke="#f59e0b" strokeWidth="1.8" />
        </g>
      )
    case 'drake':
    case 'phoenix': {
      const fire = shape === 'phoenix'
      return (
        <g>
          <path d="M50 52 L6 22 Q14 52 30 66 Z M50 52 L94 22 Q86 52 70 66 Z" fill={fire ? '#f97316' : '#7f1d1d'} {...ol} />
          <path d="M14 30 L36 58 M30 34 L44 56 M86 30 L64 58 M70 34 L56 56" stroke={OUT} strokeWidth="1" opacity="0.7" />
          <path d="M38 58 Q36 78 50 88 Q64 78 62 58 Q64 40 50 36 Q36 40 38 58 Z" fill={body} {...ol} />
          <path d="M40 22 L44 34 M60 22 L56 34" stroke="#e2e8f0" strokeWidth="3" />
          <path d="M38 46 Q50 28 62 46 Q60 56 50 56 Q40 56 38 46 Z" fill={body} {...ol} />
          <path d="M44 42 L48 44 M56 42 L52 44" stroke={eye} strokeWidth="2.4" />
          <path d="M44 51 L56 51" stroke={OUT} strokeWidth="1.4" />
          {fire && <path d="M50 88 Q40 96 36 99 Q48 94 50 98 Q52 94 64 99 Q60 96 50 88" fill="#fbbf24" />}
          <circle cx="50" cy="66" r="9" fill={rc} opacity="0.3" filter="blur(2px)" />
        </g>
      )
    }
    case 'cat':
    case 'wolf':
    case 'fox':
    case 'bear': {
      const bear = shape === 'bear'
      const ear = bear ? 'round' : 'point'
      return (
        <g>
          {shape === 'fox' || shape === 'wolf'
            ? <path d="M70 70 Q96 66 92 40 Q86 56 70 58 Z" fill={body} {...ol} />
            : shape === 'cat' ? <path d="M70 76 Q94 74 90 50 Q84 64 70 66 Z" fill={body} {...ol} /> : null}
          <path d="M26 92 Q22 62 50 58 Q78 62 74 92 Z" fill={body} {...ol} />
          {ear === 'point'
            ? <path d="M22 44 L22 14 L40 28 Q50 26 60 28 L78 14 L78 44 Q80 62 50 64 Q20 62 22 44 Z" fill={body} {...ol} />
            : <><circle cx="26" cy="26" r="11" fill={body} {...ol} /><circle cx="74" cy="26" r="11" fill={body} {...ol} /><circle cx="50" cy="46" r="26" fill={body} {...ol} /></>}
          {ear === 'point' && <path d="M26 24 L26 36 L34 30 Z M74 24 L74 36 L66 30 Z" fill="#fda4af" opacity="0.8" />}
          <path d="M34 54 Q50 70 66 54 Q58 62 50 62 Q42 62 34 54 Z" fill="#f8fafc" opacity={bear ? 0.5 : 0.7} />
          <ellipse cx="38" cy="44" rx="4" ry={shape === 'cat' ? 5 : 3.6} fill={shape === 'wolf' ? '#38bdf8' : '#a3e635'} stroke={OUT} strokeWidth="1" />
          <ellipse cx="62" cy="44" rx="4" ry={shape === 'cat' ? 5 : 3.6} fill={shape === 'wolf' ? '#38bdf8' : '#a3e635'} stroke={OUT} strokeWidth="1" />
          <path d="M46 54 L54 54 L50 59 Z" fill="#020617" />
          <path d="M50 59 L50 62 M44 64 Q50 67 56 64" stroke={OUT} strokeWidth="1.3" fill="none" />
          {shape === 'wolf' && <path d="M30 56 L34 66 M70 56 L66 66" stroke="#fff" strokeWidth="1.6" opacity="0.7" />}
        </g>
      )
    }
    default:
      return (
        <g>
          <ellipse cx="50" cy="66" rx="20" ry="18" fill={body} {...ol} />
          {[[26, 40], [42, 30], [58, 30], [74, 40]].map(([x, y]) => <ellipse key={x} cx={x} cy={y} rx="7" ry="9" fill={body} {...ol} />)}
        </g>
      )
  }
}

export const RARITY_LABEL_COLORS: Record<Rarity, string> = RARITY_COLORS
