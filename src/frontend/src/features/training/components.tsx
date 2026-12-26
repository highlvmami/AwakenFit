import { useEffect, useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { create } from 'zustand'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { useUserSettings } from './catalog'
import { estimateOneRepMax } from './oneRepMax'
import { calculatePlates } from './plates'
import { remainingSeconds, signalRestDone, useRestTimer } from './restTimer'
import type { SessionPoint, SportCategory, WeightUnit } from './types'
import { formatDuration, fromDisplayWeight, toDisplayWeight, weightLabel } from './units'

/** Number input that keeps the raw text while typing and reports a number (or null). */
export function NumberField({ value, onChange, step = 1, min = 0, label, className = '', placeholder }: {
  value: number | null; onChange: (v: number | null) => void; step?: number; min?: number; label: string; className?: string; placeholder?: string
}) {
  const [text, setText] = useState(value == null ? '' : String(value))
  useEffect(() => {
    setText((t) => (Number(t.replace(',', '.')) === value ? t : value == null ? '' : String(value)))
  }, [value])
  return (
    <input aria-label={label} inputMode="decimal" className={`system-input px-2 py-1.5 text-center ${className}`} value={text} placeholder={placeholder}
      onChange={(e) => {
        const t = e.target.value.replace(/[^0-9.,]/g, '')
        setText(t)
        const n = Number(t.replace(',', '.'))
        onChange(t === '' || Number.isNaN(n) ? null : Math.max(min, n))
      }}
      step={step} />
  )
}

/** Weight input in the user's unit, stored as kg (I10). */
export function WeightField({ kg, unit, onChange, label }: { kg: number | null; unit: WeightUnit; onChange: (kg: number | null) => void; label: string }) {
  return <NumberField label={label} value={toDisplayWeight(kg, unit)} step={unit === 'Kg' ? 0.5 : 1} onChange={(v) => onChange(fromDisplayWeight(v, unit))} placeholder={weightLabel(unit)} />
}

/** I7 — 1-10 effort picker. */
export function RpePicker({ value, onChange, label }: { value: number | null; onChange: (v: number | null) => void; label: string }) {
  return (
    <select aria-label={label} className="system-input px-1 py-1.5" value={value ?? ''} onChange={(e) => onChange(e.target.value ? Number(e.target.value) : null)}>
      <option value="">RPE</option>
      {Array.from({ length: 10 }, (_, i) => i + 1).map((n) => <option key={n} value={n}>{n}</option>)}
    </select>
  )
}

/** I1 — floating countdown shown while resting. */
export function RestTimerBar() {
  const { t } = useTranslation()
  const { endsAt, durationSeconds, label, add, stop } = useRestTimer()
  const { settings } = useUserSettings()
  const [now, setNow] = useState(Date.now())
  const left = remainingSeconds(endsAt, now)

  useEffect(() => {
    if (endsAt == null) return
    const id = window.setInterval(() => setNow(Date.now()), 250)
    return () => window.clearInterval(id)
  }, [endsAt])

  useEffect(() => {
    if (endsAt != null && left === 0) {
      signalRestDone({ sound: settings.restSound, vibration: settings.restVibration })
      stop()
    }
  }, [endsAt, left, settings.restSound, settings.restVibration, stop])

  if (endsAt == null) return null
  const pct = durationSeconds > 0 ? (left / durationSeconds) * 100 : 0
  return (
    <div role="timer" aria-live="off" className="fixed inset-x-0 bottom-0 z-40 border-t border-sky-400/40 bg-[#071226]/95 px-4 py-3 backdrop-blur">
      <div className="mx-auto flex max-w-3xl items-center gap-3">
        <div className="min-w-0 flex-1">
          <p className="truncate text-xs tracking-widest text-sky-300 uppercase">{t('training.rest.title')}{label ? ` · ${label}` : ''}</p>
          <div className="mt-1 h-1.5 overflow-hidden rounded bg-slate-800"><div className="h-full bg-sky-400 transition-[width]" style={{ width: `${pct}%` }} /></div>
        </div>
        <span className="w-16 text-center font-mono text-2xl text-sky-100">{formatDuration(left)}</span>
        <button type="button" className="system-button-ghost px-2 py-1 text-sm" onClick={() => add(-15)}>−15</button>
        <button type="button" className="system-button-ghost px-2 py-1 text-sm" onClick={() => add(15)}>+15</button>
        <button type="button" className="system-button px-3 py-1 text-sm" onClick={stop}>{t('training.rest.skip')}</button>
      </div>
    </div>
  )
}

/** I3 — plates per side for a target weight. */
export function PlateCalculator({ initialKg, onClose }: { initialKg?: number | null; onClose: () => void }) {
  const { t } = useTranslation()
  const { settings } = useUserSettings()
  const unit = settings.weightUnit
  const [target, setTarget] = useState<number | null>(initialKg ?? 60)
  const result = useMemo(() => calculatePlates(target ?? 0, settings.barWeightKg, settings.availablePlatesKg), [target, settings])
  const show = (kg: number) => `${toDisplayWeight(kg, unit)} ${weightLabel(unit)}`
  return (
    <SystemWindow modal title={t('training.plates.title')} onClose={onClose}
      actions={<button type="button" className="system-button" onClick={onClose}>{t('common.close')}</button>}>
      <label className="block text-sm">{t('training.plates.target')}
        <WeightField kg={target} unit={unit} onChange={setTarget} label={t('training.plates.target')} />
      </label>
      <p className="text-xs text-slate-400">{t('training.plates.bar', { weight: show(settings.barWeightKg) })}</p>
      <div className="flex min-h-16 flex-wrap items-center justify-center gap-1 py-2" aria-label={t('training.plates.perSide')}>
        {result.perSide.length === 0 && <span className="text-slate-500">{t('training.plates.none')}</span>}
        {result.perSide.map((p, i) => (
          <span key={i} className="flex items-center justify-center rounded-sm border border-sky-300/60 bg-sky-400/15 px-1 font-mono text-sm text-sky-100"
            style={{ height: `${28 + Math.min(p, 25) * 2}px`, minWidth: '2.2rem' }}>{toDisplayWeight(p, unit)}</span>
        ))}
      </div>
      <p className="text-center text-sm">{t('training.plates.perSide')}: {result.perSide.map((p) => toDisplayWeight(p, unit)).join(' + ') || '—'}</p>
      {result.remainder > 0 && <p className="text-center text-sm text-amber-300">{t('training.plates.remainder', { weight: show(result.achieved), diff: show(result.remainder) })}</p>}
    </SystemWindow>
  )
}

/** I4 — e1RM over time as a small SVG line chart (no chart library needed). */
export function E1rmChart({ points, unit }: { points: SessionPoint[]; unit: WeightUnit }) {
  const { t, i18n } = useTranslation()
  const data = points.filter((p) => p.bestE1rm > 0)
  if (data.length < 2) return <p className="text-sm text-slate-500">{t('training.history.needMore')}</p>
  const W = 320, H = 140, P = 28
  const values = data.map((p) => toDisplayWeight(p.bestE1rm, unit) ?? 0)
  const min = Math.min(...values), max = Math.max(...values)
  const span = max - min || 1
  const x = (i: number) => P + (i * (W - 2 * P)) / (data.length - 1)
  const y = (v: number) => H - P - ((v - min) / span) * (H - 2 * P)
  const path = values.map((v, i) => `${i ? 'L' : 'M'}${x(i).toFixed(1)},${y(v).toFixed(1)}`).join(' ')
  const fmt = (d: string) => new Date(d).toLocaleDateString(i18n.language, { day: 'numeric', month: 'short' })
  return (
    <svg viewBox={`0 0 ${W} ${H}`} className="w-full" role="img" aria-label={t('training.history.chartLabel', { best: Math.max(...values), unit: weightLabel(unit) })}>
      <line x1={P} y1={H - P} x2={W - P} y2={H - P} stroke="#334155" />
      <text x={4} y={y(max) + 4} className="fill-slate-400 text-[10px]">{max}</text>
      <text x={4} y={y(min) + 4} className="fill-slate-400 text-[10px]">{min}</text>
      <path d={path} fill="none" strokeWidth={2} style={{ stroke: 'var(--glow)', filter: 'drop-shadow(0 0 4px var(--glow))' }} />
      {values.map((v, i) => <circle key={i} cx={x(i)} cy={y(v)} r={3} className="fill-sky-200"><title>{`${fmt(data[i].date)}: ${v}`}</title></circle>)}
      <text x={P} y={H - 8} className="fill-slate-500 text-[10px]">{fmt(data[0].date)}</text>
      <text x={W - P} y={H - 8} textAnchor="end" className="fill-slate-500 text-[10px]">{fmt(data[data.length - 1].date)}</text>
    </svg>
  )
}

export function E1rmBadge({ weightKg, reps, unit }: { weightKg: number | null; reps: number | null; unit: WeightUnit }) {
  const v = estimateOneRepMax(weightKg ?? 0, reps ?? 0)
  if (!v) return null
  return <span className="text-[11px] text-slate-500">1RM≈{toDisplayWeight(v, unit)}</span>
}

/** B8 — warm-up / cool-down routine for the sport's category. */
export function RoutineWindow({ kind, category, onDone, onSkip }: { kind: 'warmup' | 'cooldown'; category: SportCategory; onDone: () => void; onSkip: () => void }) {
  const { t } = useTranslation()
  const steps = t(`training.${kind}.steps.${category}`).split('\n')
  return (
    <SystemWindow modal variant={kind === 'warmup' ? 'warning' : 'success'} title={t(`training.${kind}.title`)} onClose={onSkip}
      actions={<>
        <button type="button" className="system-button" onClick={onDone}>{t(`training.${kind}.done`)}</button>
        <button type="button" className="system-button-ghost" onClick={onSkip}>{t('training.skip')}</button>
      </>}>
      <p className="text-center text-sm text-slate-300">{t(`training.${kind}.intro`)}</p>
      <ol className="list-decimal space-y-1 pl-6 text-sm">{steps.map((s) => <li key={s}>{s}</li>)}</ol>
      <p className="text-center text-xs text-slate-500">{t('training.routineBonus')}</p>
    </SystemWindow>
  )
}

/** M6 — 10-second undo toast. */
interface UndoState { item: { id: number; label: string; undo: () => Promise<void> } | null; show: (label: string, undo: () => Promise<void>) => void; clear: () => void }
let undoId = 0
export const useUndoStore = create<UndoState>((set) => ({
  item: null,
  show: (label, undo) => set({ item: { id: ++undoId, label, undo } }),
  clear: () => set({ item: null }),
}))

export function UndoToast() {
  const { t } = useTranslation()
  const { item, clear } = useUndoStore()
  const [busy, setBusy] = useState(false)
  useEffect(() => {
    if (!item) return
    const timer = window.setTimeout(clear, 10_000)
    return () => window.clearTimeout(timer)
  }, [item, clear])
  if (!item) return null
  return (
    <div role="status" className="animate-system-toast fixed bottom-20 left-1/2 z-50 flex -translate-x-1/2 items-center gap-4 rounded-sm border border-sky-400/50 bg-[#0b1730] px-4 py-2 shadow-[0_0_24px_color-mix(in_srgb,var(--glow)_27%,transparent)]">
      <span className="text-sm">{item.label}</span>
      <button type="button" className="system-button px-3 py-1 text-sm" disabled={busy}
        onClick={async () => { setBusy(true); try { await item.undo() } finally { setBusy(false); clear() } }}>{t('training.undo')}</button>
    </div>
  )
}

/** Proof photos need the bearer token, so they are fetched and shown through an object URL. */
export function AuthImage({ path, alt, className }: { path: string; alt: string; className?: string }) {
  const [url, setUrl] = useState<string | null>(null)
  useEffect(() => {
    let current: string | null = null
    let alive = true
    void import('../../lib/api').then(({ apiBlob }) => apiBlob(path)).then((blob) => {
      if (!alive) return
      current = URL.createObjectURL(blob)
      setUrl(current)
    }).catch(() => undefined)
    return () => { alive = false; if (current) URL.revokeObjectURL(current) }
  }, [path])
  return url ? <img src={url} alt={alt} className={className} /> : null
}
