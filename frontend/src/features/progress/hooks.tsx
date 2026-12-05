import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useExerciseMap, useSports } from '../training/catalog'
import { loc } from '../training/types'
import { easeValue } from './logic'
import { progressApi } from './progressApi'

export const PROGRESS_KEY = ['progress'] as const

export function useProgress() {
  return useQuery({ queryKey: PROGRESS_KEY, queryFn: progressApi.progress, staleTime: 15_000 })
}

/** Call after anything that can change XP or stats (saved / synced / deleted workout). */
export function useInvalidateProgress() {
  const qc = useQueryClient()
  return () => {
    void qc.invalidateQueries({ queryKey: PROGRESS_KEY })
    void qc.invalidateQueries({ queryKey: ['profile'] })
    void qc.invalidateQueries({ queryKey: ['body'] })
    void qc.invalidateQueries({ queryKey: ['records'] })
    void qc.invalidateQueries({ queryKey: ['motivation'] })
  }
}

const reducedMotion = () => typeof window !== 'undefined' && window.matchMedia?.('(prefers-reduced-motion: reduce)').matches

/** M7 — animates a number from its previous value to the new one. */
export function useCountUp(target: number, durationMs = 700): number {
  const [shown, setShown] = useState(target)
  const from = useRef(target)
  useEffect(() => {
    const start = from.current
    if (start === target || reducedMotion()) {
      from.current = target
      setShown(target)
      return
    }
    let frame = 0
    const t0 = performance.now()
    const tick = (now: number) => {
      const t = (now - t0) / durationMs
      setShown(easeValue(start, target, t))
      if (t < 1) frame = requestAnimationFrame(tick)
      else from.current = target
    }
    frame = requestAnimationFrame(tick)
    return () => {
      cancelAnimationFrame(frame)
      from.current = target
    }
  }, [target, durationMs])
  return shown
}

export function CountUp({ value, decimals = 0, suffix = '' }: { value: number; decimals?: number; suffix?: string }) {
  const v = useCountUp(value)
  return <>{v.toFixed(decimals)}{suffix}</>
}

/** Localized name of a reward/record source: an exercise, a sport, the warm-up routine or an admin edit. */
export function useSourceName() {
  const { t, i18n } = useTranslation()
  const { map } = useExerciseMap()
  const sports = useSports()
  return (kind: string, id: string | null) => {
    if (kind === 'routine') return t('progress.sources.routine')
    if (kind === 'admin') return t('progress.sources.admin')
    if (kind === 'sport') {
      const s = sports.data?.find((x) => x.id === id)
      return s ? `${s.icon} ${loc(s.name, i18n.language)}` : t('progress.sources.unknown')
    }
    const e = id ? map.get(id) : undefined
    return e ? loc(e.name, i18n.language) : t('progress.sources.unknown')
  }
}
