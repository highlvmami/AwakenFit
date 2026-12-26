import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { LogoMark } from './Logo'

const KEY = 'af-intro-seen'

/** A short "System" boot screen the first time the app opens in a session. Tap to skip; skipped for reduced motion. */
export function Intro() {
  const { t } = useTranslation()
  const [phase, setPhase] = useState<'show' | 'out' | 'gone'>(() => {
    if (typeof window === 'undefined') return 'gone'
    if (sessionStorage.getItem(KEY) || window.matchMedia?.('(prefers-reduced-motion: reduce)').matches || document.documentElement.dataset.motion === 'reduced') return 'gone'
    return 'show'
  })
  const [line, setLine] = useState(0)
  useEffect(() => {
    if (phase !== 'show') return
    sessionStorage.setItem(KEY, '1')
    const timers = [setTimeout(() => setLine(1), 500), setTimeout(() => setLine(2), 1000), setTimeout(() => setLine(3), 1500), setTimeout(() => setPhase('out'), 2300)]
    return () => timers.forEach(clearTimeout)
  }, [phase])
  useEffect(() => {
    if (phase !== 'out') return
    const id = setTimeout(() => setPhase('gone'), 500)
    return () => clearTimeout(id)
  }, [phase])
  if (phase === 'gone') return null
  const lines = [t('intro.l1'), t('intro.l2'), t('intro.l3')]
  return (
    <div role="presentation" onClick={() => setPhase('out')}
      className={`fixed inset-0 z-[100] flex flex-col items-center justify-center gap-6 bg-slate-950 transition-opacity duration-500 ${phase === 'out' ? 'opacity-0' : 'opacity-100'}`}>
      <div className="relative">
        <div className="absolute inset-0 animate-ping rounded-full bg-sky-400/20" />
        <LogoMark size={120} className="relative drop-shadow-[0_0_24px_#38bdf8]" />
      </div>
      <p className="text-2xl font-extrabold tracking-[0.5em] text-sky-100 uppercase" lang="en">AwakenFit</p>
      <ul className="h-20 space-y-1 text-center font-mono text-xs text-sky-300/80">
        {lines.slice(0, line).map((l) => <li key={l}>[SİSTEM] {l}</li>)}
      </ul>
      <p className="absolute bottom-6 text-[10px] tracking-widest text-slate-600 uppercase">{t('intro.skip')}</p>
    </div>
  )
}
