import { useId } from 'react'

/** Illustrations for empty, lost and failed states: a rune gate that is quiet, sealed or cracked. */
export function EmptyArt({ variant = 'empty', size = 96 }: { variant?: 'empty' | 'lost' | 'error'; size?: number }) {
  const uid = useId().replace(/:/g, '')
  const color = variant === 'error' ? '#f87171' : variant === 'lost' ? '#fbbf24' : '#38bdf8'
  return (
    <svg viewBox="0 0 120 120" width={size} height={size} role="img" aria-hidden>
      <defs>
        <radialGradient id={`g${uid}`} cx="50%" cy="50%" r="50%"><stop offset="0" stopColor={color} stopOpacity="0.4" /><stop offset="1" stopColor={color} stopOpacity="0" /></radialGradient>
      </defs>
      <circle cx="60" cy="60" r="56" fill={`url(#g${uid})`} />
      <path d="M60 8 L104 33 L104 87 L60 112 L16 87 L16 33 Z" fill="#050b1a" stroke={color} strokeWidth="3" strokeLinejoin="round" opacity="0.95" />
      <path d="M60 22 L92 40 L92 80 L60 98 L28 80 L28 40 Z" fill="none" stroke={color} strokeOpacity="0.35" strokeWidth="1.5" />
      <g stroke={color} strokeWidth="3" strokeLinecap="round" strokeLinejoin="round" fill="none">
        {variant === 'empty' && <><circle cx="60" cy="60" r="12" /><path d="M60 40 V48 M60 72 V80 M40 60 H48 M72 60 H80" opacity="0.7" /></>}
        {variant === 'lost' && <><path d="M48 50 Q48 38 60 38 Q72 38 72 49 Q72 56 62 60 Q60 62 60 68" /><circle cx="60" cy="80" r="1.6" fill={color} /></>}
        {variant === 'error' && <><path d="M60 40 V64" /><circle cx="60" cy="77" r="1.8" fill={color} /><path d="M104 33 L90 52 L100 60 L86 78" stroke="#050b1a" strokeWidth="4" /><path d="M104 33 L90 52 L100 60 L86 78" strokeWidth="1.5" opacity="0.8" /></>}
      </g>
    </svg>
  )
}
