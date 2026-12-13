import { useId } from 'react'
import { Glyph } from '../system-ui/Glyph'

const TIERS = {
  Bronze: ['#fdba74', '#9a5b2a'], Silver: ['#f1f5f9', '#64748b'], Gold: ['#fde68a', '#b45309'], none: ['#475569', '#1e293b'], quest: ['#7dd3fc', '#0c4a6e'],
} as const
export type MedalTier = keyof typeof TIERS

/** A round medal with an icon inside; Bronze, Silver and Gold have their own metal, locked medals are dark. */
export function Medal({ icon, tier = 'none', size = 56, stars = 0, className }: { icon: string; tier?: MedalTier; size?: number; stars?: number; className?: string }) {
  const uid = useId().replace(/:/g, '')
  const [hi, lo] = TIERS[tier]
  const lit = tier !== 'none'
  return (
    <span className={`relative inline-flex shrink-0 items-center justify-center ${className ?? ''}`} style={{ width: size, height: size }}>
      <svg viewBox="0 0 100 100" width={size} height={size} className="absolute inset-0" aria-hidden>
        <defs>
          <linearGradient id={`m${uid}`} x1="0" y1="0" x2="1" y2="1"><stop offset="0" stopColor={hi} /><stop offset="1" stopColor={lo} /></linearGradient>
          <radialGradient id={`i${uid}`} cx="50%" cy="35%" r="70%"><stop offset="0" stopColor="#14213d" /><stop offset="1" stopColor="#050a16" /></radialGradient>
        </defs>
        {lit && <circle cx="50" cy="50" r="46" fill={hi} opacity="0.18" />}
        <path d="M50 4 L88 24 L88 66 L50 96 L12 66 L12 24 Z" fill={`url(#m${uid})`} stroke="#020617" strokeWidth="3" strokeLinejoin="round" />
        <path d="M50 14 L78 29 L78 62 L50 86 L22 62 L22 29 Z" fill={`url(#i${uid})`} stroke={hi} strokeOpacity={lit ? 0.7 : 0.25} strokeWidth="1.4" />
        {stars > 0 && [0, 1, 2].slice(0, stars).map((i) => <path key={i} d="M0 -4 L1.2 -1.2 L4 0 L1.2 1.2 L0 4 L-1.2 1.2 L-4 0 L-1.2 -1.2 Z" transform={`translate(${50 + (i - (stars - 1) / 2) * 11} 92)`} fill={hi} stroke="#020617" strokeWidth="0.6" />)}
      </svg>
      <span className={`relative text-lg ${lit ? 'text-slate-50' : 'text-slate-600'}`} style={{ fontSize: size * 0.4, filter: lit ? `drop-shadow(0 0 4px ${hi})` : undefined }}>
        <Glyph e={icon} />
      </span>
    </span>
  )
}
