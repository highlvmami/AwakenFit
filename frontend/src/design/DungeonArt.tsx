import { useId } from 'react'
import { rankColor } from '../features/combat/logic'

/** Dungeon scene cards: a themed landscape (forest, cave, ruins, ice, fire, sky, swamp, void) lit in the dungeon class colour. */
export type Scene = 'forest' | 'cave' | 'mine' | 'village' | 'ruins' | 'ice' | 'fire' | 'sky' | 'swamp' | 'void' | 'hive' | 'sewer' | 'temple'

const RULES: Array<[RegExp, Scene]> = [
  [/forest|fairy|witch|glade/, 'forest'], [/mine|quarry/, 'mine'], [/cave/, 'cave'], [/village|fortress|keep|forge/, 'village'], [/ruins|crypt|labyrinth/, 'ruins'],
  [/glacier|ice|frost/, 'ice'], [/volcano|magma|lava/, 'fire'], [/aerie|storm|sky/, 'sky'], [/swamp/, 'swamp'], [/abyss|void|throne/, 'void'],
  [/hive|ant/, 'hive'], [/cellar|sewer/, 'sewer'], [/temple|troll/, 'temple'],
]
export function sceneOf(key: string): Scene {
  for (const [re, s] of RULES) if (re.test(key)) return s
  return 'cave'
}

const SKY: Record<Scene, [string, string]> = {
  forest: ['#0b2a22', '#031412'], cave: ['#1a1626', '#05030a'], mine: ['#241a12', '#070403'], village: ['#1c2540', '#070a14'], ruins: ['#241b33', '#07050e'], ice: ['#1d4358', '#06121c'],
  fire: ['#5a1a0b', '#1a0503'], sky: ['#26407a', '#0a1020'], swamp: ['#1f3320', '#060d07'], void: ['#2b0b46', '#05010c'], hive: ['#3b2a0b', '#0e0903'],
  sewer: ['#1b2d2c', '#060d0d'], temple: ['#2a2a38', '#08080e'],
}

export function DungeonArt({ gateKey, rank, width = 320, height = 120, className }: { gateKey: string; rank: string; width?: number; height?: number; className?: string }) {
  const uid = useId().replace(/:/g, '')
  const scene = sceneOf(gateKey)
  const c = rankColor(rank)
  const [top, bottom] = SKY[scene]
  const g = (n: string) => `${n}${uid}`
  const dark = '#02040a'
  return (
    <svg viewBox="0 0 320 120" width={width} height={height} className={className} preserveAspectRatio="xMidYMid slice" role="img" aria-hidden>
      <defs>
        <linearGradient id={g('s')} x1="0" y1="0" x2="0" y2="1"><stop offset="0" stopColor={top} /><stop offset="1" stopColor={bottom} /></linearGradient>
        <radialGradient id={g('l')} cx="50%" cy="60%" r="55%"><stop offset="0" stopColor={c} stopOpacity="0.55" /><stop offset="1" stopColor={c} stopOpacity="0" /></radialGradient>
        <linearGradient id={g('v')} x1="0" y1="0" x2="0" y2="1"><stop offset="0" stopColor="#000" stopOpacity="0" /><stop offset="1" stopColor="#000" stopOpacity="0.7" /></linearGradient>
      </defs>
      <rect width="320" height="120" fill={`url(#${g('s')})`} />
      {(scene === 'forest' || scene === 'swamp' || scene === 'sky' || scene === 'village' || scene === 'ice' || scene === 'ruins' || scene === 'temple') && (
        <g>
          <circle cx="250" cy="28" r="14" fill="#e2e8f0" opacity={scene === 'sky' ? 0.15 : 0.8} />
          <circle cx="255" cy="25" r="12" fill={top} opacity={scene === 'sky' ? 0 : 0.5} />
          {[[30, 14], [90, 30], [140, 10], [200, 22], [300, 14], [60, 44]].map(([x, y], i) => <circle key={i} cx={x} cy={y} r="0.9" fill="#fff" opacity="0.7" />)}
        </g>
      )}
      <ellipse cx="160" cy="84" rx="150" ry="52" fill={`url(#${g('l')})`} />
      <Scenery scene={scene} c={c} dark={dark} />
      <rect width="320" height="120" fill={`url(#${g('v')})`} />
      <rect x="1" y="1" width="318" height="118" fill="none" stroke={c} strokeOpacity="0.7" strokeWidth="2" rx="4" />
    </svg>
  )
}

function Trees({ y, c, n, h, dark }: { y: number; c: string; n: number; h: number; dark: string }) {
  return (
    <g fill={dark}>
      {Array.from({ length: n }).map((_, i) => {
        const x = (i + 0.5) * (320 / n), w = 18 + ((i * 7) % 9)
        return <path key={i} d={`M${x} ${y - h - (i % 3) * 8} L${x + w / 2} ${y - h * 0.4} L${x + w / 4} ${y - h * 0.4} L${x + w * 0.7} ${y} L${x - w * 0.7} ${y} L${x - w / 4} ${y - h * 0.4} L${x - w / 2} ${y - h * 0.4} Z`} stroke={c} strokeOpacity="0.12" />
      })}
    </g>
  )
}

function Scenery({ scene, c, dark }: { scene: Scene; c: string; dark: string }) {
  switch (scene) {
    case 'forest':
      return (<g><Trees y={118} c={c} n={9} h={70} dark="#041110" /><Trees y={124} c={c} n={6} h={92} dark={dark} /><path d="M120 120 Q160 92 200 120 Z" fill={c} opacity="0.25" /></g>)
    case 'swamp':
      return (<g><rect y="86" width="320" height="34" fill="#0a1a10" /><path d="M0 92 Q80 86 160 92 T320 90" stroke={c} strokeOpacity="0.5" fill="none" />{[40, 120, 210, 280].map((x) => <g key={x}><path d={`M${x} 90 L${x} 40 M${x} 60 L${x + 14} 48 M${x} 52 L${x - 12} 42`} stroke={dark} strokeWidth="5" /></g>)}{[[70, 80], [180, 78], [250, 82]].map(([x, y]) => <circle key={x} cx={x} cy={y} r="2" fill={c} opacity="0.8" />)}</g>)
    case 'cave':
      return (<g><path d="M0 0 H320 V30 L290 14 L262 40 L230 12 L200 36 L170 10 L140 38 L110 14 L80 40 L50 12 L20 36 L0 20 Z" fill={dark} />{[[30, 40], [95, 46], [185, 44], [270, 48]].map(([x, y], i) => <path key={i} d={`M${x} ${y - 14} L${x + 7} ${y + 18} L${x - 7} ${y + 18} Z`} fill={dark} />)}<path d="M0 120 V96 Q60 84 120 100 Q200 112 260 92 Q300 84 320 96 V120 Z" fill={dark} /><path d="M120 120 L150 80 L176 120 Z" fill={c} opacity="0.4" /><path d="M146 96 L150 80 L158 96 Z" fill="#fff" opacity="0.6" /></g>)
    case 'mine':
      return (<g><path d="M0 0 H320 V26 L280 12 L240 30 L190 10 L140 30 L90 12 L40 30 L0 14 Z" fill={dark} />{[70, 160, 250].map((x) => <g key={x}><rect x={x - 26} y="30" width="6" height="90" fill="#3b2713" /><rect x={x + 20} y="30" width="6" height="90" fill="#3b2713" /><rect x={x - 30} y="26" width="60" height="8" fill="#4a3219" /></g>)}<path d="M0 120 V100 Q80 92 160 102 Q240 108 320 98 V120 Z" fill={dark} />{[[40, 96], [120, 100], [210, 98], [280, 96]].map(([x, y], i) => <path key={i} d={`M${x} ${y} L${x + 5} ${y - 16} L${x + 10} ${y} Z`} fill={c} opacity="0.7" />)}<rect x="196" y="86" width="26" height="12" fill="#2b1d0e" /><circle cx="204" cy="100" r="3" fill={dark} /><circle cx="216" cy="100" r="3" fill={dark} /><circle cx="160" cy="46" r="3" fill="#fbbf24" /><circle cx="160" cy="46" r="10" fill="#fbbf24" opacity="0.18" /></g>)
    case 'sewer':
      return (<g><rect y="0" width="320" height="26" fill={dark} />{[40, 120, 200, 280].map((x) => <path key={x} d={`M${x - 8} 26 V50 H${x + 8} V26`} fill="none" stroke="#0e1a1a" strokeWidth="6" />)}<rect y="92" width="320" height="28" fill="#0a1514" /><path d="M0 100 Q80 94 160 100 T320 98" stroke={c} strokeOpacity="0.6" fill="none" /><circle cx="160" cy="60" r="22" fill="none" stroke={dark} strokeWidth="9" /><circle cx="160" cy="60" r="12" fill="#02100f" /></g>)
    case 'village':
      return (<g>{[[30, 70, 40], [90, 60, 50], [200, 64, 46], [262, 72, 42]].map(([x, y, w], i) => <g key={i}><rect x={x - w / 2} y={y} width={w} height={120 - y} fill={dark} /><path d={`M${x - w / 2 - 4} ${y} L${x} ${y - 22} L${x + w / 2 + 4} ${y} Z`} fill={dark} /><rect x={x - 4} y={y + 14} width="8" height="10" fill={c} opacity="0.8" /></g>)}<rect x="138" y="40" width="44" height="80" fill={dark} /><path d="M132 40 L160 14 L188 40 Z" fill={dark} /><path d="M150 120 V92 Q160 80 170 92 V120 Z" fill={c} opacity="0.7" /></g>)
    case 'ruins':
      return (<g>{[40, 100, 220, 280].map((x, i) => <g key={x}><rect x={x - 9} y={40 + (i % 2) * 18} width="18" height={80 - (i % 2) * 18} fill={dark} /><rect x={x - 13} y={36 + (i % 2) * 18} width="26" height="8" fill={dark} /></g>)}<path d="M130 120 V70 Q160 40 190 70 V120 Z" fill={dark} /><path d="M142 120 V76 Q160 58 178 76 V120 Z" fill={c} opacity="0.5" /><path d="M0 108 Q80 100 160 108 T320 106 V120 H0 Z" fill={dark} /></g>)
    case 'temple':
      return (<g><path d="M60 120 V50 L160 12 L260 50 V120 Z" fill={dark} />{[80, 120, 200, 240].map((x) => <rect key={x} x={x - 6} y="52" width="12" height="68" fill="#0b0c14" stroke={c} strokeOpacity="0.2" />)}<path d="M138 120 V80 Q160 60 182 80 V120 Z" fill={c} opacity="0.65" /><path d="M160 22 V44" stroke={c} strokeWidth="2" /></g>)
    case 'ice':
      return (<g>{[[20, 70], [70, 50], [130, 74], [210, 46], [270, 66]].map(([x, h], i) => <path key={i} d={`M${x - 22} 120 L${x - 6} ${120 - h} L${x} ${120 - h + 14} L${x + 8} ${120 - h - 6} L${x + 24} 120 Z`} fill="#0a2230" stroke={c} strokeOpacity="0.5" />)}<path d="M0 112 Q80 104 160 112 T320 110 V120 H0 Z" fill="#dff1fb" opacity="0.18" />{[[40, 30], [150, 20], [250, 36]].map(([x, y]) => <path key={x} d={`M${x} ${y - 5} V${y + 5} M${x - 5} ${y} H${x + 5}`} stroke="#fff" opacity="0.8" />)}</g>)
    case 'fire':
      return (<g><path d="M0 120 V80 L60 40 L100 70 L160 10 L220 70 L260 44 L320 84 V120 Z" fill={dark} /><path d="M146 22 L160 10 L176 30 L168 60 L156 44 Z" fill={c} opacity="0.9" /><path d="M0 112 Q60 100 120 112 T240 110 T320 108 V120 H0 Z" fill="#c2410c" opacity="0.8" />{[[60, 20], [120, 30], [210, 18], [280, 28]].map(([x, y], i) => <circle key={i} cx={x} cy={y} r="1.6" fill="#fdba74" />)}</g>)
    case 'sky':
      return (<g><path d="M0 100 Q60 76 120 96 T240 92 T320 100 V120 H0 Z" fill="#0b1124" />{[[40, 70, 70], [150, 54, 90], [250, 78, 60]].map(([x, y, w], i) => <ellipse key={i} cx={x} cy={y} rx={w / 2} ry="9" fill="#cbd5f5" opacity="0.18" />)}<path d="M120 100 L140 40 L160 100 Z M160 100 L190 24 L206 100 Z" fill={dark} /><path d="M184 30 L196 8 L200 32" stroke={c} strokeWidth="2" fill="none" /></g>)
    case 'void':
      return (<g>{[16, 30, 44, 58].map((r, i) => <ellipse key={r} cx="160" cy="60" rx={r * 2.8} ry={r} fill="none" stroke={c} strokeOpacity={0.5 - i * 0.1} />)}<circle cx="160" cy="60" r="16" fill="#000" stroke={c} strokeWidth="2" />{[[30, 20], [80, 90], [250, 30], [290, 80], [200, 100]].map(([x, y], i) => <path key={i} d={`M${x} ${y - 4} L${x + 1.2} ${y - 1} L${x + 4} ${y} L${x + 1.2} ${y + 1} L${x} ${y + 4} L${x - 1.2} ${y + 1} L${x - 4} ${y} L${x - 1.2} ${y - 1} Z`} fill={c} />)}<path d="M0 112 Q80 100 160 112 T320 108 V120 H0 Z" fill={dark} /></g>)
    case 'hive':
      return (<g>{[[40, 40], [100, 70], [170, 36], [230, 66], [290, 40], [160, 90]].map(([x, y], i) => <path key={i} d={`M${x} ${y - 20} L${x + 17} ${y - 10} L${x + 17} ${y + 10} L${x} ${y + 20} L${x - 17} ${y + 10} L${x - 17} ${y - 10} Z`} fill="#1a1204" stroke={c} strokeOpacity="0.55" />)}<path d="M0 112 Q80 102 160 112 T320 108 V120 H0 Z" fill={dark} /></g>)
  }
}
