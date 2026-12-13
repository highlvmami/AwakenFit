import { useId } from 'react'

/** The brand mark: a rising "A" blade inside a hex shield with an awakening spark. */
export function LogoMark({ size = 64, className }: { size?: number; className?: string }) {
  const uid = useId().replace(/:/g, '')
  return (
    <svg viewBox="0 0 100 100" width={size} height={size} className={className} role="img" aria-label="logo">
      <defs>
        <linearGradient id={`a${uid}`} x1="0" y1="0" x2="1" y2="1"><stop offset="0" stopColor="#e0f2fe" /><stop offset="0.5" stopColor="#38bdf8" /><stop offset="1" stopColor="#1d4ed8" /></linearGradient>
        <radialGradient id={`g${uid}`} cx="50%" cy="50%" r="50%"><stop offset="0" stopColor="#38bdf8" stopOpacity="0.55" /><stop offset="1" stopColor="#38bdf8" stopOpacity="0" /></radialGradient>
      </defs>
      <circle cx="50" cy="50" r="48" fill={`url(#g${uid})`} />
      <path d="M50 4 L90 26 L90 70 L50 96 L10 70 L10 26 Z" fill="#050b1a" stroke={`url(#a${uid})`} strokeWidth="4" strokeLinejoin="round" />
      <path d="M50 16 L82 33 L82 66 L50 86 L18 66 L18 33 Z" fill="none" stroke="#38bdf8" strokeOpacity="0.35" strokeWidth="1.2" />
      <path d="M50 20 L72 80 L60 80 L50 50 L40 80 L28 80 Z" fill={`url(#a${uid})`} stroke="#020617" strokeWidth="2" strokeLinejoin="round" />
      <path d="M39 64 L61 64" stroke="#050b1a" strokeWidth="5" />
      <circle cx="50" cy="31" r="3.4" fill="#fff" />
      <path d="M50 4 V14 M50 96 V90" stroke="#7dd3fc" strokeWidth="2" opacity="0.6" />
    </svg>
  )
}
