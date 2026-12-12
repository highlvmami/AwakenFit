import { Glyph } from '../../system-ui/Glyph'
import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useParams } from 'react-router-dom'
import { useExercises, useUserSettings } from './catalog'
import { E1rmChart, PlateCalculator } from './components'
import { trainingApi } from './trainingApi'
import { loc, MUSCLES, STATS } from './types'
import { toDisplayWeight, weightLabel } from './units'
import { EmptyState, SkeletonList } from '../../system-ui/states'

/** I5 — exercise library with muscle filter. */
export function LibraryPage() {
  const { t, i18n } = useTranslation()
  const exercises = useExercises()
  const [q, setQ] = useState('')
  const [muscle, setMuscle] = useState('')
  const lang = i18n.language
  const list = (exercises.data ?? []).filter((e) => (!muscle || e.primaryMuscles.includes(muscle) || e.secondaryMuscles.includes(muscle))
    && (!q || `${e.name.tr} ${e.name.en ?? ''}`.toLocaleLowerCase(lang).includes(q.toLocaleLowerCase(lang))))
  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-3">
      <h1 className="text-xl font-bold tracking-[0.2em] text-sky-200 uppercase">{t('training.library.title')}</h1>
      <div className="flex flex-wrap gap-2">
        <input className="system-input flex-1" placeholder={t('common.search')} aria-label={t('common.search')} value={q} onChange={(e) => setQ(e.target.value)} />
        <select className="system-input w-auto" aria-label={t('training.library.muscle')} value={muscle} onChange={(e) => setMuscle(e.target.value)}>
          <option value="">{t('training.library.allMuscles')}</option>
          {MUSCLES.map((m) => <option key={m} value={m}>{t(`training.muscles.${m}`)}</option>)}
        </select>
      </div>
      {exercises.isLoading && !exercises.data && <SkeletonList rows={4} />}
      {exercises.data && list.length === 0 && <EmptyState icon="🔍" title={t('empty.library.title')} body={t('empty.library.body')} />}
      <ul className="grid gap-2 sm:grid-cols-2">
        {list.map((e) => (
          <li key={e.id}>
            <Link to={`/library/${e.id}`} className="system-card block transition hover:border-sky-300">
              <p className="font-semibold text-sky-100">{loc(e.name, lang)}</p>
              <p className="text-xs text-slate-400">{e.primaryMuscles.map((m) => t(`training.muscles.${m}`)).join(', ')}{e.equipment ? ` · ${e.equipment}` : ''}</p>
              <p className="mt-1 text-[11px] text-sky-300/80">{Object.entries(e.statWeights).map(([k, v]) => `${k} ${v}`).join(' · ')}</p>
            </Link>
          </li>
        ))}
      </ul>
    </div>
  )
}

export function ExerciseDetailPage() {
  const { id = '' } = useParams()
  const { t, i18n } = useTranslation()
  const { settings } = useUserSettings()
  const exercises = useExercises()
  const fresh = useQuery({ queryKey: ['exercise', id], queryFn: () => trainingApi.exercise(id) })
  const history = useQuery({ queryKey: ['exercise-history', id], queryFn: () => trainingApi.exerciseHistory(id), retry: false })
  const [plates, setPlates] = useState(false)
  const e = fresh.data ?? exercises.data?.find((x) => x.id === id)
  const lang = i18n.language
  if (!e) return <SkeletonList rows={3} />
  const unit = settings.weightUnit
  const lines = (s: string) => s.split('\n').filter(Boolean)
  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-3">
      <header className="system-card">
        <h1 className="text-xl font-bold text-sky-100">{loc(e.name, lang)}</h1>
        {loc(e.description, lang) && <p className="text-sm text-slate-300">{loc(e.description, lang)}</p>}
        <p className="mt-1 text-sm"><span className="text-slate-400">{t('training.library.primary')}:</span> {e.primaryMuscles.map((m) => t(`training.muscles.${m}`)).join(', ')}</p>
        {e.secondaryMuscles.length > 0 && <p className="text-sm"><span className="text-slate-400">{t('training.library.secondary')}:</span> {e.secondaryMuscles.map((m) => t(`training.muscles.${m}`)).join(', ')}</p>}
        {e.equipment && <p className="text-sm"><span className="text-slate-400">{t('training.library.equipment')}:</span> {e.equipment}</p>}
        <div className="mt-2 flex flex-wrap gap-1" aria-label={t('training.library.stats')}>
          {STATS.filter((s) => e.statWeights[s]).map((s) => (
            <span key={s} className="rounded-sm border border-sky-400/40 px-2 py-0.5 text-xs text-sky-200">{s} {Math.round(e.statWeights[s] * 100)}%</span>
          ))}
        </div>
        {e.mediaUrl && <img src={e.mediaUrl} alt="" className="mt-2 max-h-64 rounded-sm" loading="lazy" />}
      </header>
      {lines(loc(e.formTips, lang)).length > 0 && (
        <section className="system-card">
          <h2 className="mb-1 text-sm tracking-[0.2em] text-emerald-300 uppercase">{t('training.library.tips')}</h2>
          <ul className="list-disc space-y-1 pl-5 text-sm">{lines(loc(e.formTips, lang)).map((l) => <li key={l}>{l}</li>)}</ul>
        </section>
      )}
      {lines(loc(e.commonMistakes, lang)).length > 0 && (
        <section className="system-card">
          <h2 className="mb-1 text-sm tracking-[0.2em] text-red-300 uppercase">{t('training.library.mistakes')}</h2>
          <ul className="list-disc space-y-1 pl-5 text-sm">{lines(loc(e.commonMistakes, lang)).map((l) => <li key={l}>{l}</li>)}</ul>
        </section>
      )}
      {(e.tracking === 'WeightReps' || e.tracking === 'BodyweightReps') && (
        <section className="system-card">
          <div className="mb-2 flex items-center justify-between">
            <h2 className="text-sm tracking-[0.2em] text-sky-300 uppercase">{t('training.history.e1rm')}</h2>
            {history.data && history.data.bestE1rm > 0 && <span className="text-sm">{t('training.history.best')}: <b>{toDisplayWeight(history.data.bestE1rm, unit)} {weightLabel(unit)}</b></span>}
          </div>
          <E1rmChart points={history.data?.sessions ?? []} unit={unit} />
          {e.tracking === 'WeightReps' && <button type="button" className="system-button-ghost mt-2 px-3 py-1 text-sm" onClick={() => setPlates(true)}><Glyph e="⚖" /> {t('training.plates.title')}</button>}
        </section>
      )}
      {history.data?.lastNote && <p className="system-card text-sm text-amber-200"><Glyph e="📝" /> {history.data.lastNote}</p>}
      {plates && <PlateCalculator initialKg={history.data?.sessions.at(-1)?.bestWeightKg ?? null} onClose={() => setPlates(false)} />}
      <Link to="/library" className="system-button-ghost self-center">{t('training.library.title')}</Link>
    </div>
  )
}
