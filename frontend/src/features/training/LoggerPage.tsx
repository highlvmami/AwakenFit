import { Glyph } from '../../system-ui/Glyph'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useMemo, useRef, useState } from 'react'
import { setTrainingPresence } from '../social/realtime'
import { useTranslation } from 'react-i18next'
import { Link, Navigate, useNavigate } from 'react-router-dom'
import { translateError } from '../../lib/apiError'
import { notify } from '../../system-ui/notificationStore'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { useExerciseMap, useSports, useUserSettings } from './catalog'
import { E1rmBadge, NumberField, PlateCalculator, RestTimerBar, RoutineWindow, RpePicker, WeightField } from './components'
import { emptySet, newExercise, SESSION_FIELDS, setsLogged, toSaveWorkout, useDraftStore, type DraftExercise, type DraftSet } from './draft'
import { compressImage } from './photo'
import { restFor, useRestTimer } from './restTimer'
import { submitWorkout } from './sync'
import { announceReward } from '../progress/LevelUp'
import { useInvalidateProgress, useSourceName } from '../progress/hooks'
import { trainingApi } from './trainingApi'
import { loc, type Exercise, type GroupType, type Intensity, type Sport, type WeightUnit } from './types'
import { distanceLabel, formatDuration, fromDisplayDistance, pace, toDisplayDistance, toDisplayWeight, weightLabel } from './units'
import { SkeletonList } from '../../system-ui/states'
import { CameraRepCounter, GpsRecorder, useAdvancedInfo, VoiceCommand, WeatherLocationButton, type VoiceDraft } from '../advanced/AdvancedTraining'

const WARMUP_DISMISSED = 'af-warmup-dismissed'

export function LoggerPage() {
  const { t, i18n } = useTranslation()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const { draft, set, update } = useDraftStore()
  const sports = useSports()
  const { map: exercises, data: allExercises } = useExerciseMap()
  const { settings } = useUserSettings()
  const startRest = useRestTimer((s) => s.start)
  const lang = i18n.language

  const sport = sports.data?.find((s) => s.id === draft?.sportId)
  const [showWarmup, setShowWarmup] = useState(() => !!draft && !draft.warmupDone && sessionStorage.getItem(WARMUP_DISMISSED) !== draft.clientId)
  const [showCooldown, setShowCooldown] = useState(false)
  const [picker, setPicker] = useState(false)
  const [plateKg, setPlateKg] = useState<number | null | undefined>(undefined)
  const [photo, setPhoto] = useState<Blob | null>(null)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [now, setNow] = useState(Date.now())
  const finished = useRef(false)
  const invalidateProgress = useInvalidateProgress()
  const sourceName = useSourceName()

  useEffect(() => {
    const id = window.setInterval(() => setNow(Date.now()), 1000)
    return () => window.clearInterval(id)
  }, [])
  const photoUrl = useMemo(() => (photo ? URL.createObjectURL(photo) : null), [photo])
  useEffect(() => () => { if (photoUrl) URL.revokeObjectURL(photoUrl) }, [photoUrl])
  // L8 — friends see "training now" while the logger is open.
  useEffect(() => { setTrainingPresence(true); return () => setTrainingPresence(false) }, [])

  if (!draft) return finished.current ? null : <Navigate to="/train" replace />
  if (!sport) return <SkeletonList rows={3} />

  const isSession = sport.loggingMode === 'Session'

  /** M8 — a confirmed voice command fills the session or adds the exercise with its sets. */
  const applyVoice = (v: VoiceDraft) => {
    if (isSession || !v.exerciseId) {
      update((d) => ({ ...d, durationMinutes: v.durationMinutes ?? d.durationMinutes, distanceMeters: v.distanceKm != null ? Math.round(v.distanceKm * 1000) : d.distanceMeters }))
      return
    }
    const ex = newExercise(v.exerciseId, null, Math.max(1, v.sets ?? 1))
    ex.sets = ex.sets.map((x) => ({ ...x, reps: v.reps ?? x.reps, weightKg: v.weightKg ?? x.weightKg,
      durationSeconds: v.durationMinutes != null ? v.durationMinutes * 60 : x.durationSeconds }))
    update((d) => ({ ...d, exercises: [...d.exercises, ex] }))
  }
  const updateExercise = (uid: string, fn: (e: DraftExercise) => DraftExercise) =>
    update((d) => ({ ...d, exercises: d.exercises.map((e) => (e.uid === uid ? fn(e) : e)) }))
  const updateSet = (exUid: string, setUid: string, patch: Partial<DraftSet>) =>
    updateExercise(exUid, (e) => ({ ...e, sets: e.sets.map((s) => (s.uid === setUid ? { ...s, ...patch } : s)) }))
  const move = (index: number, dir: -1 | 1) => update((d) => {
    const list = [...d.exercises]
    const target = index + dir
    if (target < 0 || target >= list.length) return d
    ;[list[index], list[target]] = [list[target], list[index]]
    return { ...d, exercises: list }
  })

  const completeSet = (ex: DraftExercise, s: DraftSet) => {
    updateSet(ex.uid, s.uid, { done: !s.done })
    if (s.done) return
    const def = exercises.get(ex.exerciseId)
    // In a superset/circuit, rest only after the last exercise of the group.
    const index = draft.exercises.findIndex((e) => e.uid === ex.uid)
    if (ex.linkNext !== 'None' && index < draft.exercises.length - 1) return
    const rest = ex.restSeconds ?? restFor(ex.exerciseId, def?.defaultRestSeconds, settings.restOverrides, settings.defaultRestSeconds)
    if (rest > 0) startRest(rest, def ? loc(def.name, lang) : null)
  }

  const finish = async () => {
    setError(null)
    if (!isSession && setsLogged(draft) === 0) return setError(t('training.errors.noSets'))
    if (isSession && (!draft.durationMinutes || !draft.intensity)) return setError(t('training.errors.sessionFields'))
    if (sport.requiresPhoto && !photo) return setError(t('errors.PHOTO_REQUIRED'))
    if (!draft.cooldownDone && !showCooldown && sessionStorage.getItem(`af-cooldown-${draft.clientId}`) == null) {
      setShowCooldown(true)
      return
    }
    setSaving(true)
    try {
      const result = await submitWorkout(toSaveWorkout(draft, sport.loggingMode), photo)
      finished.current = true
      set(null)
      useRestTimer.getState().stop()
      void queryClient.invalidateQueries({ queryKey: ['workouts'] })
      void queryClient.invalidateQueries({ queryKey: ['quick-start'] })
      invalidateProgress()
      if (result.status === 'saved') {
        if (result.workout.reward) announceReward(result.workout.reward, t, sourceName)
        else notify({ title: t('training.savedTitle'), message: result.workout.reviewStatus === 'PendingReview' ? t('training.pendingReview') : t('training.savedBody'), variant: result.workout.reviewStatus === 'PendingReview' ? 'warning' : 'success' })
        navigate(`/history/${result.workout.id}`)
      } else {
        notify({ title: t('training.queuedTitle'), message: t('training.queuedBody'), variant: 'warning' })
        navigate('/history')
      }
    } catch (e) {
      setError(translateError(e))
    } finally {
      setSaving(false)
    }
  }

  const elapsed = Math.max(0, Math.round((now - new Date(draft.startedAt).getTime()) / 1000))

  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-4 pb-28">
      <header className="system-card flex flex-wrap items-center justify-between gap-3">
        <div>
          <p className="text-xs tracking-[0.2em] text-sky-300 uppercase">{t('training.logging')}</p>
          <h1 className="text-xl font-bold"><Glyph e={sport.icon} /> {loc(sport.name, lang)}</h1>
        </div>
        {!isSession && (
          <div className="text-right">
            <p className="font-mono text-2xl text-sky-100" aria-label={t('training.elapsed')}>{formatDuration(elapsed)}</p>
            <p className="text-xs text-slate-400">{t('training.setsLogged', { count: setsLogged(draft) })}</p>
          </div>
        )}
      </header>

      <div className="flex flex-wrap gap-4 text-sm">
        <label className="flex items-center gap-2"><input type="checkbox" checked={draft.warmupDone} onChange={(e) => update((d) => ({ ...d, warmupDone: e.target.checked }))} />{t('training.warmupDone')}</label>
        <button type="button" className="text-sky-300 underline" onClick={() => setShowWarmup(true)}>{t('training.showWarmup')}</button>
        {!isSession && <button type="button" className="text-sky-300 underline" onClick={() => setPlateKg(null)}>{t('training.plates.title')}</button>}
      </div>

      <VoiceCommand onApply={(v: VoiceDraft) => applyVoice(v)} placeholder={isSession ? t(sport.tracksDistance ? 'advanced.voice.placeholderDistance' : 'advanced.voice.placeholderSession') : undefined} />

      {isSession ? (
        <>
          <SessionForm sport={sport} />
          {sport.tracksDistance && <GpsRecorder />}
          <WeatherLocationButton />
        </>
      ) : (
        <>
          {draft.exercises.length === 0 && <p className="py-6 text-center text-slate-500">{t('training.noExercises')}</p>}
          {draft.exercises.map((ex, i) => (
            <ExerciseCard key={ex.uid} ex={ex} index={i} last={i === draft.exercises.length - 1} def={exercises.get(ex.exerciseId)} unit={settings.weightUnit}
              onChange={(fn) => updateExercise(ex.uid, fn)} onSet={(sid, patch) => updateSet(ex.uid, sid, patch)} onComplete={(s) => completeSet(ex, s)}
              onMove={(dir) => move(i, dir)} onRemove={() => update((d) => ({ ...d, exercises: d.exercises.filter((e) => e.uid !== ex.uid) }))}
              onPlates={(kg) => setPlateKg(kg)} />
          ))}
          <button type="button" className="system-button self-center" onClick={() => setPicker(true)}>＋ {t('training.addExercise')}</button>
        </>
      )}

      <label className="block text-sm">{t('training.notes')}
        <textarea className="system-input min-h-20" maxLength={1000} value={draft.notes} onChange={(e) => update((d) => ({ ...d, notes: e.target.value }))} placeholder={t('training.notesPlaceholder')} />
      </label>

      {sport.requiresPhoto && (
        <section className="system-card space-y-2">
          <h2 className="text-sm tracking-[0.2em] text-amber-300 uppercase"><Glyph e="📷" /> {t('training.photo.title')}</h2>
          <p className="text-xs text-slate-400">{t('training.photo.hint')}</p>
          <input type="file" accept="image/*" capture="environment" aria-label={t('training.photo.pick')}
            onChange={async (e) => { const f = e.target.files?.[0]; if (f) setPhoto(await compressImage(f)) }} />
          {photoUrl && <img src={photoUrl} alt={t('training.photo.preview')} className="max-h-60 rounded-sm border border-sky-400/30" />}
        </section>
      )}

      {error && <p role="alert" className="text-center text-sm text-red-300">{error}</p>}
      <div className="flex flex-wrap justify-center gap-3">
        <button type="button" className="system-button" disabled={saving} onClick={finish}>{saving ? t('common.loading') : t('training.finish')}</button>
        <button type="button" className="system-button-ghost" onClick={() => { if (window.confirm(t('training.discardConfirm'))) { set(null); navigate('/train') } }}>{t('training.discard')}</button>
      </div>

      {picker && (
        <ExercisePicker exercises={(allExercises ?? []).filter((e) => e.sportId === sport.id)} onClose={() => setPicker(false)}
          onPick={(e) => { update((d) => ({ ...d, exercises: [...d.exercises, newExercise(e.id, null, 3)] })); setPicker(false) }} />
      )}
      {plateKg !== undefined && <PlateCalculator initialKg={plateKg} onClose={() => setPlateKg(undefined)} />}
      {showWarmup && (
        <RoutineWindow kind="warmup" category={sport.category}
          onDone={() => { update((d) => ({ ...d, warmupDone: true })); setShowWarmup(false) }}
          onSkip={() => { sessionStorage.setItem(WARMUP_DISMISSED, draft.clientId); setShowWarmup(false) }} />
      )}
      {showCooldown && (
        <RoutineWindow kind="cooldown" category={sport.category}
          onDone={() => { update((d) => ({ ...d, cooldownDone: true })); setShowCooldown(false); setTimeout(() => void document.getElementById('af-finish-hint')?.focus(), 0) }}
          onSkip={() => { sessionStorage.setItem(`af-cooldown-${draft.clientId}`, '0'); setShowCooldown(false) }} />
      )}
      <span id="af-finish-hint" tabIndex={-1} className="sr-only">{t('training.finishHint')}</span>
      <RestTimerBar />
    </div>
  )
}

function SessionForm({ sport }: { sport: Sport }) {
  const { t } = useTranslation()
  const { draft, update } = useDraftStore()
  const { settings } = useUserSettings()
  if (!draft) return null
  const p = pace((draft.durationMinutes ?? 0) * 60, draft.distanceMeters, settings.distanceUnit)
  const intensities: Intensity[] = ['Easy', 'Moderate', 'Hard']
  return (
    <section className="system-card grid gap-3 sm:grid-cols-2">
      <label className="block text-sm">{t('training.session.date')}
        <input type="datetime-local" className="system-input" value={toLocalInput(draft.startedAt)} max={toLocalInput(new Date().toISOString())}
          onChange={(e) => e.target.value && update((d) => ({ ...d, startedAt: new Date(e.target.value).toISOString() }))} />
      </label>
      <label className="block text-sm">{t('training.session.duration')}
        <NumberField label={t('training.session.duration')} value={draft.durationMinutes} onChange={(v) => update((d) => ({ ...d, durationMinutes: v }))} />
      </label>
      <fieldset className="text-sm sm:col-span-2">
        <legend>{t('training.session.intensity')}</legend>
        <div className="mt-1 flex gap-2">
          {intensities.map((i) => (
            <button key={i} type="button" aria-pressed={draft.intensity === i} onClick={() => update((d) => ({ ...d, intensity: i }))}
              className={draft.intensity === i ? 'system-button flex-1' : 'system-button-ghost flex-1'}>{t(`training.intensity.${i}`)}</button>
          ))}
        </div>
      </fieldset>
      {sport.tracksDistance && (
        <label className="block text-sm">{t('training.session.distance', { unit: distanceLabel(settings.distanceUnit) })}
          <NumberField label={t('training.session.distance', { unit: distanceLabel(settings.distanceUnit) })} step={0.1}
            value={toDisplayDistance(draft.distanceMeters, settings.distanceUnit)} onChange={(v) => update((d) => ({ ...d, distanceMeters: fromDisplayDistance(v, settings.distanceUnit) }))} />
        </label>
      )}
      {(SESSION_FIELDS[sport.category] ?? []).map((k) => (
        <label key={k} className="block text-sm">{t(`training.session.fields.${k}`)}
          <NumberField label={t(`training.session.fields.${k}`)} value={draft.stats?.[k] ?? null}
            onChange={(v) => update((d) => ({ ...d, stats: { ...d.stats, [k]: v } }))} />
        </label>
      ))}
      {p && <p className="text-sm text-sky-200 sm:col-span-2">{t('training.session.pace', { pace: p, unit: distanceLabel(settings.distanceUnit) })}</p>}
    </section>
  )
}

function toLocalInput(iso: string) {
  const d = new Date(iso)
  return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16)
}

function ExerciseCard({ ex, index, last, def, unit, onChange, onSet, onComplete, onMove, onRemove, onPlates }: {
  ex: DraftExercise; index: number; last: boolean; def: Exercise | undefined; unit: WeightUnit
  onChange: (fn: (e: DraftExercise) => DraftExercise) => void; onSet: (setUid: string, patch: Partial<DraftSet>) => void
  onComplete: (s: DraftSet) => void; onMove: (dir: -1 | 1) => void; onRemove: () => void; onPlates: (kg: number | null) => void
}) {
  const { t, i18n } = useTranslation()
  const history = useQuery({ queryKey: ['exercise-history', ex.exerciseId], queryFn: () => trainingApi.exerciseHistory(ex.exerciseId), staleTime: 60_000, retry: false })
  const advanced = useAdvancedInfo()
  const [camera, setCamera] = useState(false)
  const canCount = !!def && (advanced.data?.cameraExercises ?? []).includes(def.key)
  // B2 — the counted reps go into the first open set (or a new one) and are sent for verification.
  const applyCamera = (reps: number) => {
    setCamera(false)
    onChange((e) => {
      const open = e.sets.findIndex((x) => !x.done && x.reps == null)
      const sets = open >= 0 ? e.sets.map((x, i) => (i === open ? { ...x, reps } : x)) : [...e.sets, { ...emptySet(e.sets[e.sets.length - 1]), reps }]
      return { ...e, sets, cameraReps: (e.cameraReps ?? 0) + reps }
    })
  }
  const tracking = def?.tracking ?? 'WeightReps'
  const lastSets = history.data?.lastSets.filter((s) => !s.isWarmup) ?? []
  const groupColors: Record<GroupType, string> = { None: '', Superset: 'border-l-4 border-l-fuchsia-400', Circuit: 'border-l-4 border-l-amber-400' }

  return (
    <article className={`system-card space-y-2 ${groupColors[ex.linkNext]}`}>
      <div className="flex items-start justify-between gap-2">
        <div className="min-w-0">
          <h3 className="font-bold text-sky-100">{index + 1}. {def ? <Link to={`/library/${def.id}`} className="hover:underline">{loc(def.name, i18n.language)}</Link> : '…'}</h3>
          {lastSets.length > 0 && (
            <p className="text-xs text-slate-400">{t('training.lastTime')}: {lastSets.map((s) => tracking === 'Duration' ? formatDuration(s.durationSeconds ?? 0)
              : `${s.reps}×${s.weightKg ? `${toDisplayWeight(s.weightKg, unit)}${weightLabel(unit)}` : 'BW'}`).join(', ')}</p>
          )}
          {history.data?.lastNote && <p className="text-xs text-amber-200/80"><Glyph e="📝" /> {history.data.lastNote}</p>}
        </div>
        <div className="flex shrink-0 gap-1">
          {canCount && <button type="button" aria-label={t('advanced.camera.title')} title={t('advanced.camera.title')} className="system-button-ghost px-2 py-1" onClick={() => setCamera(true)}><Glyph e="📷" /></button>}
          {camera && <CameraRepCounter onDone={applyCamera} onClose={() => setCamera(false)} />}
          <button type="button" aria-label={t('training.moveUp')} className="system-button-ghost px-2 py-1" onClick={() => onMove(-1)}>↑</button>
          <button type="button" aria-label={t('training.moveDown')} className="system-button-ghost px-2 py-1" onClick={() => onMove(1)}>↓</button>
          <button type="button" aria-label={t('common.delete')} className="system-button-ghost px-2 py-1" onClick={onRemove}><Glyph e="✕" /></button>
        </div>
      </div>

      <table className="w-full text-sm">
        <thead><tr className="text-xs text-slate-400">
          <th className="w-8">#</th><th>{t('training.warmupSet')}</th>
          {(tracking === 'WeightReps' || tracking === 'BodyweightReps') && <><th>{weightLabel(unit)}</th><th>{t('training.reps')}</th></>}
          {tracking === 'Duration' && <th>{t('training.seconds')}</th>}
          {tracking === 'DistanceDuration' && <><th>m</th><th>{t('training.seconds')}</th></>}
          <th>RPE</th><th />
        </tr></thead>
        <tbody>
          {ex.sets.map((s, i) => (
            <tr key={s.uid} className={s.done ? 'opacity-60' : ''}>
              <td className="text-center text-slate-400">{s.isWarmup ? 'W' : i + 1}</td>
              <td className="text-center"><input type="checkbox" aria-label={t('training.warmupSet')} checked={s.isWarmup} onChange={(e) => onSet(s.uid, { isWarmup: e.target.checked })} /></td>
              {(tracking === 'WeightReps' || tracking === 'BodyweightReps') && <>
                <td className="px-1"><WeightField label={t('training.weight')} kg={s.weightKg} unit={unit} onChange={(v) => onSet(s.uid, { weightKg: v })} /></td>
                <td className="px-1">
                  <NumberField label={t('training.reps')} value={s.reps} onChange={(v) => onSet(s.uid, { reps: v == null ? null : Math.round(v) })} />
                  <E1rmBadge weightKg={s.weightKg} reps={s.reps} unit={unit} />
                </td>
              </>}
              {tracking === 'Duration' && <td className="px-1"><NumberField label={t('training.seconds')} value={s.durationSeconds} onChange={(v) => onSet(s.uid, { durationSeconds: v == null ? null : Math.round(v) })} /></td>}
              {tracking === 'DistanceDuration' && <>
                <td className="px-1"><NumberField label="m" value={s.distanceMeters} onChange={(v) => onSet(s.uid, { distanceMeters: v })} /></td>
                <td className="px-1"><NumberField label={t('training.seconds')} value={s.durationSeconds} onChange={(v) => onSet(s.uid, { durationSeconds: v == null ? null : Math.round(v) })} /></td>
              </>}
              <td className="px-1"><RpePicker label="RPE" value={s.rpe} onChange={(v) => onSet(s.uid, { rpe: v })} /></td>
              <td className="whitespace-nowrap">
                <button type="button" aria-pressed={s.done} aria-label={t('training.completeSet')} onClick={() => onComplete(s)}
                  className={`rounded-sm border px-2 py-1 ${s.done ? 'border-emerald-400 bg-emerald-400/20 text-emerald-200' : 'border-slate-500/50 text-slate-300'}`}><Glyph e="✓" /></button>
                {tracking === 'WeightReps' && <button type="button" aria-label={t('training.plates.title')} className="ml-1 text-xs text-sky-300" onClick={() => onPlates(s.weightKg)}><Glyph e="⚖" /></button>}
              </td>
            </tr>
          ))}
        </tbody>
      </table>

      <div className="flex flex-wrap items-center gap-2 text-sm">
        <button type="button" className="system-button-ghost px-3 py-1" onClick={() => onChange((e) => ({ ...e, sets: [...e.sets, emptySet(e.sets[e.sets.length - 1])] }))}>＋ {t('training.addSet')}</button>
        {ex.sets.length > 1 && <button type="button" className="system-button-ghost px-3 py-1" onClick={() => onChange((e) => ({ ...e, sets: e.sets.slice(0, -1) }))}>− {t('training.removeSet')}</button>}
        {!last && (
          <label className="ml-auto flex items-center gap-1 text-xs">{t('training.linkNext')}
            <select className="system-input w-auto px-1 py-1" value={ex.linkNext} onChange={(e) => onChange((x) => ({ ...x, linkNext: e.target.value as GroupType }))}>
              <option value="None">—</option><option value="Superset">{t('training.group.Superset')}</option><option value="Circuit">{t('training.group.Circuit')}</option>
            </select>
          </label>
        )}
      </div>
      <input className="system-input text-sm" maxLength={500} placeholder={t('training.exerciseNote')} aria-label={t('training.exerciseNote')}
        value={ex.notes} onChange={(e) => onChange((x) => ({ ...x, notes: e.target.value }))} />
    </article>
  )
}

function ExercisePicker({ exercises, onPick, onClose }: { exercises: Exercise[]; onPick: (e: Exercise) => void; onClose: () => void }) {
  const { t, i18n } = useTranslation()
  const [q, setQ] = useState('')
  const [muscle, setMuscle] = useState('')
  const list = exercises.filter((e) => (!muscle || e.primaryMuscles.includes(muscle) || e.secondaryMuscles.includes(muscle))
    && (!q || `${e.name.tr} ${e.name.en ?? ''} ${e.key}`.toLocaleLowerCase(i18n.language).includes(q.toLocaleLowerCase(i18n.language))))
  const muscles = [...new Set(exercises.flatMap((e) => e.primaryMuscles))]
  return (
    <SystemWindow modal title={t('training.addExercise')} onClose={onClose}
      actions={<button type="button" className="system-button-ghost" onClick={onClose}>{t('common.close')}</button>}>
      <input className="system-input" placeholder={t('common.search')} aria-label={t('common.search')} value={q} onChange={(e) => setQ(e.target.value)} autoFocus />
      <select className="system-input" aria-label={t('training.library.muscle')} value={muscle} onChange={(e) => setMuscle(e.target.value)}>
        <option value="">{t('training.library.allMuscles')}</option>
        {muscles.map((m) => <option key={m} value={m}>{t(`training.muscles.${m}`)}</option>)}
      </select>
      <ul className="max-h-72 space-y-1 overflow-y-auto">
        {list.map((e) => (
          <li key={e.id}>
            <button type="button" className="w-full rounded-sm px-2 py-1.5 text-left hover:bg-sky-400/10" onClick={() => onPick(e)}>
              {loc(e.name, i18n.language)} <span className="text-xs text-slate-500">· {e.primaryMuscles.map((m) => t(`training.muscles.${m}`)).join(', ')}</span>
            </button>
          </li>
        ))}
      </ul>
    </SystemWindow>
  )
}
