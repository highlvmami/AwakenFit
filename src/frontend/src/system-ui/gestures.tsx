import { useQueryClient } from '@tanstack/react-query'
import { useRef, useState, type ReactNode, type TouchEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { haptic } from '../features/progress/haptics'
import { PULL_TRIGGER, SWIPE_TRIGGER, pullDistance, swipeOffset } from './gestureLogic'

/** M9 — pull down at the top of a page to refetch everything on screen. Touch only; desktop users have the data refetch on focus. */
export function PullToRefresh({ children }: { children: ReactNode }) {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const start = useRef<number | null>(null)
  const [pull, setPull] = useState(0)
  const [busy, setBusy] = useState(false)

  const onStart = (e: TouchEvent) => {
    const target = e.target as HTMLElement
    start.current = window.scrollY <= 0 && !busy && !target.closest('[data-no-pull]') ? e.touches[0].clientY : null
  }
  const onMove = (e: TouchEvent) => {
    if (start.current == null) return
    setPull(pullDistance(e.touches[0].clientY - start.current))
  }
  const onEnd = async () => {
    if (start.current == null) return
    start.current = null
    if (pull < PULL_TRIGGER) { setPull(0); return }
    setBusy(true)
    setPull(PULL_TRIGGER)
    void haptic('tap')
    try {
      await qc.refetchQueries({ type: 'active' })
    } finally {
      setBusy(false)
      setPull(0)
    }
  }

  return (
    <div onTouchStart={onStart} onTouchMove={onMove} onTouchEnd={() => void onEnd()} onTouchCancel={() => { start.current = null; setPull(0) }}>
      <div className="flex justify-center overflow-hidden transition-[height] duration-200" style={{ height: pull }} aria-hidden={!busy}>
        {pull > 0 && (
          <span className={`mt-2 flex items-center gap-2 text-xs tracking-widest text-sky-300 uppercase ${busy ? '' : 'opacity-70'}`} role="status">
            <span className={`inline-block h-4 w-4 rounded-full border-2 border-sky-400/30 border-t-sky-300 ${busy ? 'animate-spin' : ''}`}
              style={busy ? undefined : { transform: `rotate(${pull * 3}deg)` }} />
            {busy ? t('gestures.refreshing') : pull >= PULL_TRIGGER ? t('gestures.release') : t('gestures.pull')}
          </span>
        )}
      </div>
      {children}
    </div>
  )
}

/** M9 — swipe a card left to reveal and trigger its action (e.g. delete). The same action stays available as a button. */
export function SwipeRow({ children, onSwipe, label, className = '' }: { children: ReactNode; onSwipe: () => void; label: string; className?: string }) {
  const start = useRef<{ x: number; y: number } | null>(null)
  const [dx, setDx] = useState(0)
  const onStart = (e: TouchEvent) => { start.current = { x: e.touches[0].clientX, y: e.touches[0].clientY } }
  const onMove = (e: TouchEvent) => {
    if (!start.current) return
    setDx(swipeOffset(e.touches[0].clientX - start.current.x, e.touches[0].clientY - start.current.y))
  }
  const onEnd = () => {
    start.current = null
    if (dx <= -SWIPE_TRIGGER) { void haptic('tap'); onSwipe() }
    setDx(0)
  }
  return (
    <li className={`relative overflow-hidden ${className}`} data-no-pull>
      <div className="absolute inset-0 flex items-center justify-end rounded-sm bg-red-500/25 pr-4 text-sm font-semibold tracking-widest text-red-200 uppercase" aria-hidden>
        {label}
      </div>
      <div className={`relative ${dx === 0 ? 'transition-transform duration-200' : ''}`} style={{ transform: `translateX(${dx}px)` }}
        onTouchStart={onStart} onTouchMove={onMove} onTouchEnd={onEnd} onTouchCancel={() => { start.current = null; setDx(0) }}>
        {children}
      </div>
    </li>
  )
}
