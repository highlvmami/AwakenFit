import { Glyph } from '../../system-ui/Glyph'
import { ShareCardButton } from '../social/ShareCard'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { translateError } from '../../lib/apiError'
import { notify } from '../../system-ui/notificationStore'
import { useExerciseMap, useSports, useUserSettings } from './catalog'
import { AuthImage, useUndoStore } from './components'
import { draftFromWorkout, useDraftStore } from './draft'
import { useSyncStore } from './sync'
import { trainingApi } from './trainingApi'
import { loc, type Workout } from './types'
import type { RewardSummary } from '../progress/types'
import { useSourceName } from '../progress/hooks'
import { distanceLabel, formatDuration, pace, toDisplayDistance, toDisplayWeight, weightLabel } from './units'
import { EmptyState, SkeletonList } from '../../system-ui/states'
import { SwipeRow } from '../../system-ui/gestures'
import { WeatherBadge, WorkoutRoute } from '../advanced/AdvancedTraining'
import { WorkoutTagsPanel } from '../competition/CompetitionPages'

function StatusBadge({ w }: { w: Workout }) {
  const { t } = useTranslation()
  if (w.reviewStatus === 'Approved') return null
  const cls = w.reviewStatus === 'PendingReview' ? 'border-amber-400/60 text-amber-200' : 'border-red-400/60 text-red-200'
  return <span className={`rounded-sm border px-1.5 text-[11px] ${cls}`}>{t(`training.review.${w.reviewStatus}`)}</span>
}

/** Workout history with delete + 10 s undo (M6) and the offline queue status (G1). */
export function HistoryPage() {
  const { t, i18n } = useTranslation()
  const queryClient = useQueryClient()
  const [page, setPage] = useState(1)
  const sports = useSports()
  const { settings } = useUserSettings()
  const { pending, failed, clearFailed } = useSyncStore()
  const showUndo = useUndoStore((s) => s.show)
  const q = useQuery({ queryKey: ['workouts', page], queryFn: () => trainingApi.workouts({ page }) })
  const sportById = new Map((sports.data ?? []).map((s) => [s.id, s]))
  const lang = i18n.language

  const remove = useMutation({
    mutationFn: (id: string) => trainingApi.deleteWorkout(id),
    onSuccess: (_, id) => {
      void queryClient.invalidateQueries({ queryKey: ['workouts'] })
      void queryClient.invalidateQueries({ queryKey: ['progress'] })
      showUndo(t('training.deleted'), async () => {
        await trainingApi.restoreWorkout(id)
        void queryClient.invalidateQueries({ queryKey: ['workouts'] })
        void queryClient.invalidateQueries({ queryKey: ['progress'] })
      })
    },
    onError: (e) => notify({ title: translateError(e), variant: 'danger' }),
  })

  const total = q.data?.totalCount ?? 0
  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-3">
      <h1 className="text-xl font-bold tracking-[0.2em] text-sky-200 uppercase">{t('training.history.title')}</h1>
      {pending > 0 && <p className="system-card border-amber-400/50 text-sm text-amber-200"><Glyph e="⏳" /> {t('training.history.pending', { count: pending })}</p>}
      {failed.length > 0 && (
        <div className="system-card border-red-400/50 text-sm text-red-200">
          {failed.map((f) => <p key={f.clientId}><Glyph e="✕" /> {t(`errors.${f.code}`, { defaultValue: f.message, message: f.message })}</p>)}
          <button type="button" className="mt-1 text-xs underline" onClick={clearFailed}>{t('common.close')}</button>
        </div>
      )}
      {q.isLoading && <SkeletonList />}
      {q.error && <p className="text-red-300">{translateError(q.error)}</p>}
      {q.data?.items.length === 0 && <EmptyState icon="📜" title={t('empty.history.title')} body={t('empty.history.body')} action={{ to: '/train', label: t('empty.history.action') }} />}
      <ul className="space-y-2">
        {q.data?.items.map((w) => {
          const sport = sportById.get(w.sportId)
          const sets = w.exercises.reduce((n, e) => n + e.sets.length, 0)
          return (
            <SwipeRow key={w.id} label={t('common.delete')} onSwipe={() => remove.mutate(w.id)}>
            <div className="system-card flex items-center justify-between gap-3">
              <Link to={`/history/${w.id}`} className="min-w-0 flex-1">
                <p className="font-semibold"><Glyph e={sport?.icon} /> {sport ? loc(sport.name, lang) : '…'} <StatusBadge w={w} /></p>
                <p className="text-xs text-slate-400">
                  {new Date(w.startedAt).toLocaleString(lang, { dateStyle: 'medium', timeStyle: 'short' })} · {formatDuration(w.durationSeconds)}
                  {sets > 0 && ` · ${t('training.setsLogged', { count: sets })}`}
                  {w.volumeKg > 0 && ` · ${toDisplayWeight(w.volumeKg, settings.weightUnit)} ${weightLabel(settings.weightUnit)}`}
                  {w.distanceMeters != null && ` · ${toDisplayDistance(w.distanceMeters, settings.distanceUnit)} ${distanceLabel(settings.distanceUnit)}`}
                </p>
              </Link>
              <button type="button" className="system-button-ghost px-3 py-1 text-sm" disabled={remove.isPending} onClick={() => remove.mutate(w.id)}>{t('common.delete')}</button>
            </div>
            </SwipeRow>
          )
        })}
      </ul>
      {total > 20 && (
        <div className="flex justify-center gap-3">
          <button type="button" className="system-button-ghost px-3 py-1" disabled={page <= 1} onClick={() => setPage(page - 1)}>{t('common.previous')}</button>
          <button type="button" className="system-button-ghost px-3 py-1" disabled={page * 20 >= total} onClick={() => setPage(page + 1)}>{t('common.next')}</button>
        </div>
      )}
    </div>
  )
}

export function WorkoutDetailPage() {
  const { id = '' } = useParams()
  const { t, i18n } = useTranslation()
  const navigate = useNavigate()
  const sports = useSports()
  const { map: exercises } = useExerciseMap()
  const { settings } = useUserSettings()
  const setDraft = useDraftStore((s) => s.set)
  const q = useQuery({ queryKey: ['workout', id], queryFn: () => trainingApi.workout(id) })
  const [saving, setSaving] = useState(false)
  const lang = i18n.language
  if (q.isLoading) return <SkeletonList rows={3} />
  if (!q.data) return <p className="text-center text-red-300">{translateError(q.error)}</p>
  const w = q.data
  const sport = sports.data?.find((s) => s.id === w.sportId)
  const unit = settings.weightUnit
  const p = pace(w.durationSeconds, w.distanceMeters, settings.distanceUnit)

  const saveAsTemplate = async () => {
    const name = window.prompt(t('training.templateName'), sport ? loc(sport.name, lang) : '')
    if (!name) return
    setSaving(true)
    try {
      await trainingApi.createTemplate({
        sportId: w.sportId, name: { tr: name, en: null }, description: null, programKey: null, programName: null, dayOrder: 0, isActive: true,
        items: w.exercises.map((e) => {
          const working = e.sets.filter((s) => !s.isWarmup)
          const first = working[0] ?? e.sets[0]
          return { exerciseId: e.exerciseId, groupKey: e.groupKey, groupType: e.groupType, targetSets: Math.max(1, working.length), targetReps: first?.reps ?? null,
            targetWeightKg: first?.weightKg ?? null, targetDurationSeconds: first?.durationSeconds ?? null, targetDistanceMeters: first?.distanceMeters ?? null, restSeconds: null }
        }),
      })
      notify({ title: t('training.templateSaved'), variant: 'success' })
    } catch (e) {
      notify({ title: translateError(e), variant: 'danger' })
    } finally {
      setSaving(false)
    }
  }

  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-3">
      <header className="system-card">
        <h1 className="text-xl font-bold"><Glyph e={sport?.icon} /> {sport ? loc(sport.name, lang) : ''} <StatusBadge w={w} /></h1>
        <p className="text-sm text-slate-400">{new Date(w.startedAt).toLocaleString(lang, { dateStyle: 'full', timeStyle: 'short' })}</p>
        <dl className="mt-2 grid grid-cols-2 gap-1 text-sm sm:grid-cols-4">
          <dt className="text-slate-400">{t('training.duration')}</dt><dd>{formatDuration(w.durationSeconds)}</dd>
          {w.volumeKg > 0 && <><dt className="text-slate-400">{t('training.volume')}</dt><dd>{toDisplayWeight(w.volumeKg, unit)} {weightLabel(unit)}</dd></>}
          {w.intensity && <><dt className="text-slate-400">{t('training.session.intensity')}</dt><dd>{t(`training.intensity.${w.intensity}`)}</dd></>}
          {w.distanceMeters != null && <><dt className="text-slate-400">{t('training.distance')}</dt><dd>{toDisplayDistance(w.distanceMeters, settings.distanceUnit)} {distanceLabel(settings.distanceUnit)}</dd></>}
          {p && <><dt className="text-slate-400">{t('training.pace')}</dt><dd>{p}/{distanceLabel(settings.distanceUnit)}</dd></>}
          {w.rpe && <><dt className="text-slate-400">RPE</dt><dd>{w.rpe}</dd></>}
          <dt className="text-slate-400">{t('training.warmupDone')}</dt><dd>{w.warmupDone ? '✓' : '—'}</dd>
          <dt className="text-slate-400">{t('training.cooldownDone')}</dt><dd>{w.cooldownDone ? '✓' : '—'}</dd>
        </dl>
        {w.reviewReason && <p className="mt-2 text-xs text-amber-200">{t(`training.reviewReason.${w.reviewReason}`, { defaultValue: w.reviewReason })}</p>}
        {w.notes && <p className="mt-2 whitespace-pre-wrap text-sm"><Glyph e="📝" /> {w.notes}</p>}
        <WeatherBadge weather={w.weather} bonusKey={w.weatherBonusKey} />
        {w.cameraVerified && <p className="mt-1 text-xs text-emerald-300"><Glyph e="📷" /> {t('advanced.camera.verified')}</p>}
        {w.taggedFromWorkoutId && <p className="mt-1 text-xs text-sky-300"><Glyph e="🤝" /> {t('compete.tags.copy')}</p>}
      </header>
      {w.reward && <RewardCard reward={w.reward} />}
      {w.hasRoute && <WorkoutRoute workoutId={w.id} />}
      {w.exercises.map((e, i) => {
        const def = exercises.get(e.exerciseId)
        return (
          <section key={i} className={`system-card ${e.groupType !== 'None' ? 'border-l-4 border-l-fuchsia-400' : ''}`}>
            <h2 className="font-semibold">{def ? <Link to={`/library/${def.id}`} className="hover:underline">{loc(def.name, lang)}</Link> : '…'}
              {e.groupType !== 'None' && <span className="ml-2 text-xs text-fuchsia-300">{t(`training.group.${e.groupType}`)}</span>}</h2>
            <ol className="mt-1 text-sm text-slate-300">
              {e.sets.map((s, j) => (
                <li key={j}>{s.isWarmup ? 'W' : e.sets.slice(0, j + 1).filter((x) => !x.isWarmup).length}. {s.reps != null && `${s.reps} × `}{s.weightKg ? `${toDisplayWeight(s.weightKg, unit)} ${weightLabel(unit)}` : s.reps != null ? 'BW' : ''}
                  {s.durationSeconds ? ` ${formatDuration(s.durationSeconds)}` : ''}{s.distanceMeters ? ` ${s.distanceMeters} m` : ''}{s.rpe ? ` · RPE ${s.rpe}` : ''}</li>
              ))}
            </ol>
            {e.notes && <p className="mt-1 text-xs text-amber-200/80"><Glyph e="📝" /> {e.notes}</p>}
          </section>
        )
      })}
      {!w.taggedFromWorkoutId && <WorkoutTagsPanel workoutId={w.id} />}
      {w.photoId && <AuthImage path={`/api/photos/${w.photoId}`} alt={t('training.photo.preview')} className="max-h-80 rounded-sm border border-sky-400/30" />}
      <div className="flex flex-wrap justify-center gap-3">
        {sport && <button type="button" className="system-button" onClick={() => { setDraft(draftFromWorkout(w, sport)); navigate('/train/log') }}>↻ {t('training.repeat')}</button>}
        {w.exercises.length > 0 && <button type="button" className="system-button-ghost" disabled={saving} onClick={saveAsTemplate}>{t('training.saveAsTemplate')}</button>}
        <Link to="/history" className="system-button-ghost">{t('training.history.title')}</Link>
      </div>
    </div>
  )
}

/** XP / stat progress earned by one workout (Stage 3), with the multipliers that shaped it. */
function RewardCard({ reward }: { reward: RewardSummary }) {
  const { t } = useTranslation()
  const name = useSourceName()
  const stats = Object.entries(reward.statProgress).filter(([, v]) => v > 0)
  return (
    <section className="system-card" data-testid="reward-card">
      <h2 className="text-sm font-semibold tracking-widest text-sky-200 uppercase">{t('progress.reward.cardTitle')}</h2>
      {!reward.counted ? (
        <p className="mt-1 text-sm text-amber-200">{t(`progress.reward.held.${reward.heldReason ?? 'pending-review'}`, { xp: reward.xp })}</p>
      ) : (
        <>
          <p className="mt-1 text-2xl font-bold text-sky-100">+{reward.xp} XP
            {reward.bonusXp > 0 && <span className="ml-2 text-sm text-emerald-300">({t('progress.reward.bonus', { xp: reward.bonusXp })})</span>}</p>
          <ul className="mt-1 flex flex-wrap gap-2 text-xs text-slate-300">
            {reward.xp < reward.xpBeforeCap && <li className="rounded bg-amber-500/15 px-2 py-0.5 text-amber-200">{t('progress.reward.capped')}</li>}
            {reward.fatigueMultiplier < 0.99 && <li className="rounded bg-rose-500/15 px-2 py-0.5 text-rose-200">{t('progress.reward.fatigue', { pct: Math.round((1 - reward.fatigueMultiplier) * 100) })}</li>}
            {reward.recoveryMultiplier > 1 && <li className="rounded bg-emerald-500/15 px-2 py-0.5 text-emerald-200">{t('progress.reward.recovery')}</li>}
          </ul>
        </>
      )}
      {stats.length > 0 && (
        <div className="mt-2 flex flex-wrap gap-2 text-xs">
          {stats.map(([k, v]) => <span key={k} className="rounded border border-sky-400/30 px-2 py-0.5">{k} +{v.toFixed(1)}</span>)}
        </div>
      )}
      {reward.records.length > 0 && (
        <ul className="mt-2 text-sm text-amber-100">
          {reward.records.map((r, i) => <li key={i}><Glyph e="🏆" /> {t('progress.reward.record', { name: name(r.kind, r.sourceId), type: t(`progress.records.types.${r.type}`) })} <ShareCardButton kind="record" detail={`${name(r.kind, r.sourceId)} · ${t(`progress.records.types.${r.type}`)}`} className="system-button-ghost ml-1 px-2 py-0 text-xs" /></li>)}
        </ul>
      )}
    </section>
  )
}
