import { Glyph } from '../../system-ui/Glyph'
import { useMutation, useQuery } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../../lib/api'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { ErrorText } from '../admin/shared'
import { useDraftStore } from '../training/draft'
import { distanceLabel, toDisplayDistance } from '../training/units'
import { loc, type GpsPoint, type Localized, type WeatherSnapshot } from '../training/types'
import { useUserSettings } from '../training/catalog'
import { countReps, routeDistance, routePath, shouldKeep } from './logic'

export interface WeatherBonusSpec { key: string; name: Localized; icon: string; kind: string; threshold: number; bonusXp: number; stats: Record<string, number> }
export interface AdvancedInfo {
  cameraExercises: string[]; cameraVerifiedBonus: number; weatherBonuses: WeatherBonusSpec[]; weatherEnabled: boolean; movingSpeedKmh: number
  maxRoutePoints: number; maxProgressPhotosPerDay: number
}
export interface RouteInfo {
  workoutId: string; points: GpsPoint[]; distanceMeters: number; movingSeconds: number; maxSpeedKmh: number; elevationGainMeters: number
  avgPaceSecondsPerKm: number | null; avgSpeedKmh: number | null
}
export interface VoiceDraft {
  recognized: boolean; exerciseId: string | null; sportId: string | null; sets: number | null; reps: number | null; weightKg: number | null
  durationMinutes: number | null; distanceKm: number | null; normalized: string
}

export const advancedApi = {
  info: () => api<AdvancedInfo>('/api/training/advanced'),
  route: (workoutId: string) => api<RouteInfo>(`/api/workouts/${workoutId}/route`),
  voice: (text: string, language: string) => api<VoiceDraft>('/api/training/voice', { method: 'POST', body: { text, language } }),
}

export const useAdvancedInfo = () => useQuery({ queryKey: ['advanced-info'], queryFn: advancedApi.info, staleTime: 10 * 60_000 })

// ================================================================================================ B1 GPS + I11 weather

/** Records the route while a session runs (running, cycling, walking…) and fills in the distance. Works in the browser and the app. */
export function GpsRecorder() {
  const { t } = useTranslation()
  const { draft, update } = useDraftStore()
  const { settings } = useUserSettings()
  const info = useAdvancedInfo()
  const [watching, setWatching] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const watchId = useRef<number | null>(null)
  const max = info.data?.maxRoutePoints ?? 20000

  useEffect(() => () => { if (watchId.current != null) navigator.geolocation.clearWatch(watchId.current) }, [])
  if (!draft || typeof navigator === 'undefined' || !('geolocation' in navigator)) return null
  const points = draft.route ?? []

  const start = () => {
    setError(null)
    if (points.length === 0) update((d) => ({ ...d, startedAt: new Date().toISOString() }))
    watchId.current = navigator.geolocation.watchPosition((pos) => {
      const p: GpsPoint = { lat: pos.coords.latitude, lng: pos.coords.longitude, t: pos.timestamp, alt: pos.coords.altitude, acc: pos.coords.accuracy }
      update((d) => {
        const route = d.route ?? []
        if (route.length >= max || !shouldKeep(route[route.length - 1], p)) return d
        const next = [...route, p]
        const minutes = Math.max(1, Math.round((p.t - next[0].t) / 60000))
        return { ...d, route: next, distanceMeters: Math.round(routeDistance(next)), durationMinutes: minutes }
      })
    }, (e) => { setError(e.message); setWatching(false) }, { enableHighAccuracy: true, maximumAge: 2000, timeout: 20000 })
    setWatching(true)
  }
  const stop = () => {
    if (watchId.current != null) navigator.geolocation.clearWatch(watchId.current)
    watchId.current = null
    setWatching(false)
  }
  const distance = routeDistance(points)

  return (
    <section className="system-card flex flex-col gap-2 text-sm">
      <div className="flex flex-wrap items-center gap-2">
        <span className="font-semibold text-sky-200"><Glyph e="📍" /> {t('advanced.gps.title')}</span>
        {watching
          ? <button type="button" className="system-button bg-red-600/80 px-3 py-1" onClick={stop}>■ {t('advanced.gps.stop')}</button>
          : <button type="button" className="system-button px-3 py-1" onClick={start}>▶ {points.length ? t('advanced.gps.resume') : t('advanced.gps.start')}</button>}
        {points.length > 0 && !watching && (
          <button type="button" className="system-button-ghost px-2 py-1 text-xs" onClick={() => update((d) => ({ ...d, route: [] }))}>{t('advanced.gps.clear')}</button>
        )}
      </div>
      {points.length > 1 && (
        <>
          <p>{t('advanced.gps.live', { distance: toDisplayDistance(distance, settings.distanceUnit), unit: distanceLabel(settings.distanceUnit), points: points.length })}</p>
          <RouteSvg points={points} />
        </>
      )}
      <p className="text-xs text-slate-400">{t('advanced.gps.help')}</p>
      {error && <p role="alert" className="text-xs text-red-300">{t('advanced.gps.error', { message: error })}</p>}
    </section>
  )
}

/** I11 — outdoor workouts without a route can still get the weather bonus by sharing a location once. */
export function WeatherLocationButton() {
  const { t } = useTranslation()
  const { draft, update } = useDraftStore()
  const info = useAdvancedInfo()
  const [busy, setBusy] = useState(false)
  if (!draft || !info.data?.weatherEnabled || (draft.route?.length ?? 0) > 1 || !('geolocation' in navigator)) return null
  const share = () => {
    setBusy(true)
    navigator.geolocation.getCurrentPosition(
      (pos) => { update((d) => ({ ...d, weatherAt: { lat: pos.coords.latitude, lng: pos.coords.longitude } })); setBusy(false) },
      () => setBusy(false), { maximumAge: 10 * 60_000, timeout: 15000 })
  }
  return draft.weatherAt
    ? <p className="text-xs text-emerald-300"><Glyph e="🌦" /> {t('advanced.weather.shared')} <button type="button" className="underline" onClick={() => update((d) => ({ ...d, weatherAt: null }))}>{t('advanced.weather.unshare')}</button></p>
    : <button type="button" className="text-left text-xs text-sky-300 underline" disabled={busy} onClick={share}><Glyph e="🌦" /> {t('advanced.weather.share')}</button>
}

export function RouteSvg({ points, height = 160 }: { points: { lat: number; lng: number }[]; height?: number }) {
  const { t } = useTranslation()
  const width = 320
  const d = routePath(points, width, height)
  if (!d) return null
  return (
    <svg viewBox={`0 0 ${width} ${height}`} className="w-full rounded-sm border border-slate-700 bg-slate-900/60" role="img" aria-label={t('advanced.gps.map')}>
      <path d={d} fill="none" stroke="var(--glow, #38bdf8)" strokeWidth={3} strokeLinejoin="round" strokeLinecap="round" />
    </svg>
  )
}

/** Workout detail: the stored route with its numbers (only the owner can load it). */
export function WorkoutRoute({ workoutId }: { workoutId: string }) {
  const { t } = useTranslation()
  const { settings } = useUserSettings()
  const route = useQuery({ queryKey: ['route', workoutId], queryFn: () => advancedApi.route(workoutId) })
  const r = route.data
  if (!r) return null
  const pace = r.avgPaceSecondsPerKm ? `${Math.floor(r.avgPaceSecondsPerKm / 60)}:${String(Math.round(r.avgPaceSecondsPerKm % 60)).padStart(2, '0')}/km` : '—'
  return (
    <section className="system-card">
      <h2 className="mb-2 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('advanced.gps.route')}</h2>
      <RouteSvg points={r.points} height={200} />
      <dl className="mt-2 grid grid-cols-2 gap-1 text-sm sm:grid-cols-4">
        <dt className="text-slate-400">{t('training.distance')}</dt><dd>{toDisplayDistance(r.distanceMeters, settings.distanceUnit)} {distanceLabel(settings.distanceUnit)}</dd>
        <dt className="text-slate-400">{t('advanced.gps.moving')}</dt><dd>{Math.round(r.movingSeconds / 60)} min</dd>
        <dt className="text-slate-400">{t('advanced.gps.pace')}</dt><dd>{pace}</dd>
        <dt className="text-slate-400">{t('advanced.gps.maxSpeed')}</dt><dd>{r.maxSpeedKmh.toFixed(1)} km/h</dd>
        <dt className="text-slate-400">{t('advanced.gps.climb')}</dt><dd>{Math.round(r.elevationGainMeters)} m</dd>
      </dl>
    </section>
  )
}

const weatherIcon = (w: WeatherSnapshot) => w.code >= 95 ? '⛈️' : w.code >= 71 && w.code <= 77 ? '❄️' : w.precipitationMm > 0.2 ? '🌧️' : w.code <= 1 ? '☀️' : '⛅'

export function WeatherBadge({ weather, bonusKey }: { weather: WeatherSnapshot | null | undefined; bonusKey: string | null | undefined }) {
  const { t, i18n } = useTranslation()
  const info = useAdvancedInfo()
  if (!weather) return null
  const bonus = info.data?.weatherBonuses.find((b) => b.key === bonusKey)
  return (
    <p className="mt-2 text-sm">
      {weatherIcon(weather)} {t('advanced.weather.summary', { temp: Math.round(weather.temperatureC), rain: weather.precipitationMm.toFixed(1), wind: Math.round(weather.windKmh) })}
      {bonus && <span className="ml-2 text-amber-200"><Glyph e={bonus.icon} /> {loc(bonus.name, i18n.language)} (+{bonus.bonusXp} XP)</span>}
    </p>
  )
}

// ================================================================================================ M8 voice commands

interface SpeechRecognitionLike {
  lang: string; interimResults: boolean; maxAlternatives: number; start: () => void; stop: () => void
  onresult: ((e: { results: { 0: { transcript: string } }[] }) => void) | null; onerror: ((e: { error: string }) => void) | null; onend: (() => void) | null
}

function speechRecognition(): (new () => SpeechRecognitionLike) | null {
  const w = window as unknown as { SpeechRecognition?: new () => SpeechRecognitionLike; webkitSpeechRecognition?: new () => SpeechRecognitionLike }
  return w.SpeechRecognition ?? w.webkitSpeechRecognition ?? null
}

/**
 * M8 — "Sistem, şınav kaydet, 20 tekrar". The browser turns speech into text; the server understands it; nothing is saved
 * until the user confirms. A text box works too (and is the fallback when the browser has no speech recognition).
 */
export function VoiceCommand({ onApply, placeholder }: { onApply: (d: VoiceDraft) => void; placeholder?: string }) {
  const { t, i18n } = useTranslation()
  const [text, setText] = useState('')
  const [listening, setListening] = useState(false)
  const parse = useMutation({ mutationFn: (s: string) => advancedApi.voice(s, i18n.language) })
  const Recognition = speechRecognition()

  const listen = () => {
    if (!Recognition) return
    const r = new Recognition()
    r.lang = i18n.language === 'en' ? 'en-US' : 'tr-TR'
    r.interimResults = false
    r.maxAlternatives = 1
    r.onresult = (e) => { const said = e.results[0][0].transcript; setText(said); parse.mutate(said) }
    r.onerror = () => setListening(false)
    r.onend = () => setListening(false)
    setListening(true)
    r.start()
  }

  const d = parse.data
  return (
    <section className="system-card flex flex-col gap-2 text-sm">
      <form className="flex gap-2" onSubmit={(e) => { e.preventDefault(); if (text.trim()) parse.mutate(text.trim()) }}>
        {Recognition && (
          <button type="button" className={`system-button px-3 ${listening ? 'animate-pulse bg-red-600/80' : ''}`} onClick={listen} aria-label={t('advanced.voice.listen')}><Glyph e="🎙" /></button>
        )}
        <input className="system-input flex-1" value={text} placeholder={placeholder ?? t('advanced.voice.placeholder')} onChange={(e) => setText(e.target.value)} aria-label={t('advanced.voice.title')} />
        <button type="submit" className="system-button-ghost px-3" disabled={parse.isPending}>{t('advanced.voice.understand')}</button>
      </form>
      <ErrorText error={parse.error} />
      {d && (d.recognized ? (
        <div className="flex flex-wrap items-center gap-2 rounded-sm border border-sky-500/40 p-2">
          <span className="flex-1">{t('advanced.voice.heard', { text: d.normalized })}
            {' — '}{[d.sets && `${d.sets} ${t('advanced.voice.sets')}`, d.reps && `${d.reps} ${t('advanced.voice.reps')}`, d.weightKg && `${d.weightKg} kg`,
              d.distanceKm && `${d.distanceKm} km`, d.durationMinutes && `${d.durationMinutes} min`].filter(Boolean).join(' · ')}</span>
          <button type="button" className="system-button px-2 py-1 text-xs" onClick={() => { onApply(d); parse.reset(); setText('') }}>{t('advanced.voice.add')}</button>
        </div>
      ) : <p className="text-amber-300">{t('advanced.voice.notUnderstood')}</p>)}
    </section>
  )
}

// ================================================================================================ B2 camera rep counter

/**
 * B2 — counts reps with the camera, on the device (frames never leave the phone). It measures how much the picture changes
 * frame to frame; each up-and-down movement is one rep. The user checks the number before it is used.
 */
export function CameraRepCounter({ onDone, onClose }: { onDone: (reps: number) => void; onClose: () => void }) {
  const { t } = useTranslation()
  const video = useRef<HTMLVideoElement>(null)
  const canvas = useRef<HTMLCanvasElement>(null)
  const signal = useRef<number[]>([])
  const [running, setRunning] = useState(false)
  const [reps, setReps] = useState(0)
  const [error, setError] = useState<string | null>(null)
  const runningRef = useRef(false)
  useEffect(() => { runningRef.current = running }, [running])
  const fps = 15

  useEffect(() => {
    let stream: MediaStream | null = null
    let timer: number | undefined
    let prev: Uint8ClampedArray | null = null
    navigator.mediaDevices?.getUserMedia({ video: { facingMode: 'user', width: 320, height: 240 }, audio: false })
      .then((s) => {
        stream = s
        if (video.current) { video.current.srcObject = s; void video.current.play() }
        timer = window.setInterval(() => {
          const v = video.current, c = canvas.current
          if (!v || !c || v.readyState < 2) return
          const ctx = c.getContext('2d', { willReadFrequently: true })
          if (!ctx) return
          ctx.drawImage(v, 0, 0, 64, 48)
          const frame = ctx.getImageData(0, 0, 64, 48).data
          if (prev) {
            let diff = 0
            for (let i = 0; i < frame.length; i += 4) diff += Math.abs(frame[i] - prev[i]) + Math.abs(frame[i + 1] - prev[i + 1])
            if (runningRef.current) {
              signal.current.push(diff / (64 * 48))
              setReps(countReps(signal.current, fps))
            }
          }
          prev = frame
        }, 1000 / fps)
      })
      .catch((e: Error) => setError(e.message))
    return () => { if (timer) clearInterval(timer); stream?.getTracks().forEach((tr) => tr.stop()) }
  }, [])

  return (
    <SystemWindow modal title={t('advanced.camera.title')} onClose={onClose}>
      <div className="flex flex-col items-center gap-3 text-sm">
        <video ref={video} muted playsInline className="w-full max-w-sm -scale-x-100 rounded-sm border border-slate-700" />
        <canvas ref={canvas} width={64} height={48} className="hidden" />
        <p className="font-mono text-5xl text-sky-100" aria-live="polite">{reps}</p>
        <p className="text-center text-xs text-slate-400">{t('advanced.camera.help')}</p>
        {error && <p role="alert" className="text-red-300">{t('advanced.camera.error', { message: error })}</p>}
        <div className="flex gap-2">
          {!running
            ? <button type="button" className="system-button" disabled={!!error} onClick={() => { signal.current = []; setReps(0); setRunning(true) }}>▶ {t('advanced.camera.start')}</button>
            : <button type="button" className="system-button bg-red-600/80" onClick={() => setRunning(false)}>■ {t('advanced.camera.stop')}</button>}
          <button type="button" className="system-button-ghost" disabled={running || reps === 0} onClick={() => onDone(reps)}>{t('advanced.camera.use', { reps })}</button>
        </div>
      </div>
    </SystemWindow>
  )
}
