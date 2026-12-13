import { useId } from 'react'
import { rankColor } from '../features/combat/logic'

const ORDER = ['F', 'E', 'D', 'C', 'B', 'A', 'S']

/**
 * Hunter rank emblem: a hexagon shield whose ornaments grow with the rank (plain plate at E, wings from C,
 * flames and a crown at A, rays and a spiked crown at S). Drawn as vector so it scales from a list row to a banner.
 */
export function RankEmblem({ rank, size = 48, className }: { rank: string; size?: number; className?: string }) {
  const uid = useId().replace(/:/g, '')
  const c = rankColor(rank)
  const lvl = Math.max(0, ORDER.indexOf(rank))
  const g = (n: string) => `${n}${uid}`
  return (
    <svg viewBox="0 0 100 100" width={size} height={size} className={className} role="img" aria-label={rank}>
      <defs>
        <linearGradient id={g('f')} x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stopColor="#0f1d36" /><stop offset="1" stopColor="#030712" />
        </linearGradient>
        <linearGradient id={g('r')} x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stopColor="#fff" stopOpacity="0.9" /><stop offset="0.35" stopColor={c} /><stop offset="1" stopColor={c} stopOpacity="0.55" />
        </linearGradient>
        <filter id={g('b')} x="-40%" y="-40%" width="180%" height="180%"><feGaussianBlur stdDeviation="3" /></filter>
      </defs>
      {lvl >= 6 && Array.from({ length: 12 }).map((_, i) => (
        <path key={i} d="M50 50 L47.5 2 L52.5 2 Z" fill={c} opacity="0.28" transform={`rotate(${i * 30} 50 50)`} />
      ))}
      <circle cx="50" cy="52" r="38" fill={c} opacity={0.12 + lvl * 0.04} filter={`url(#${g('b')})`} />
      {lvl >= 3 && (
        <g fill={`url(#${g('r')})`} stroke="#020617" strokeWidth="1.4" strokeLinejoin="round">
          {[-1, 1].map((s) => (
            <g key={s} transform={s === -1 ? 'translate(100 0) scale(-1 1)' : undefined}>
              <path d={`M22 44 Q${8 - lvl} ${40 - lvl * 1.5} ${4} ${24 - lvl} Q${14} ${30} ${12} ${34} Q${8} ${38} ${14} ${46} Z`} />
              {lvl >= 4 && <path d={`M20 56 Q${8} ${54} ${6} ${44} Q${14} ${50} ${24} ${50} Z`} />}
              {lvl >= 5 && <path d={`M22 66 Q${10} ${66} ${8} ${56} Q${16} ${60} ${26} ${58} Z`} />}
            </g>
          ))}
        </g>
      )}
      <path d="M50 8 L84 27 L84 65 L50 92 L16 65 L16 27 Z" fill={`url(#${g('f')})`} stroke="#020617" strokeWidth="3" strokeLinejoin="round" />
      <path d="M50 8 L84 27 L84 65 L50 92 L16 65 L16 27 Z" fill="none" stroke={`url(#${g('r')})`} strokeWidth="4" strokeLinejoin="round" />
      <path d="M50 17 L76 32 L76 61 L50 82 L24 61 L24 32 Z" fill="none" stroke={c} strokeOpacity="0.45" strokeWidth="1.2" />
      {lvl >= 2 && [[16, 27], [84, 27], [84, 65], [16, 65]].map(([x, y]) => <circle key={`${x}${y}`} cx={x} cy={y} r="2.6" fill={c} stroke="#020617" strokeWidth="1" />)}
      {lvl >= 4 && (
        <g fill={c} opacity="0.9">
          <path d="M50 92 L44 98 L50 96 L56 98 Z" />
          <path d="M26 66 L30 74 L34 68 Z M74 66 L70 74 L66 68 Z" opacity="0.7" />
        </g>
      )}
      {lvl >= 5 && (
        <path d={lvl >= 6 ? 'M30 14 L36 4 L43 12 L50 0 L57 12 L64 4 L70 14 L64 18 L36 18 Z' : 'M36 14 L40 6 L46 12 L50 4 L54 12 L60 6 L64 14 L58 17 L42 17 Z'}
          fill={`url(#${g('r')})`} stroke="#020617" strokeWidth="1.4" strokeLinejoin="round" />
      )}
      <text x="50" y="62" textAnchor="middle" fontSize={rank.length > 1 ? 30 : 40} fontWeight="900" fontFamily="Orbitron, 'Segoe UI', system-ui, sans-serif"
        fill={c} stroke="#020617" strokeWidth="3" paintOrder="stroke" style={{ filter: `drop-shadow(0 0 4px ${c})` }}>{rank}</text>
    </svg>
  )
}
