import { Glyph } from '../../system-ui/Glyph'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../../lib/api'
import { notify } from '../../system-ui/notificationStore'
import { AuthImage } from '../training/components'
import { loc, MUSCLES, STATS, type Exercise, type Localized, type ReviewStatus, type Sport, type StatWeights, type Template, type TemplateItem, type Tracking, type WorkoutRules } from '../training/types'
import { formatDuration } from '../training/units'
import type { Paged } from './adminApi'
import { Empty, ErrorText, PageTitle, Pager, tableClass } from './shared'

interface ReviewItem { workoutId: string; userId: string; userName: string; sportId: string; startedAt: string; durationSeconds: number; intensity: string | null; notes: string | null; status: ReviewStatus; reason: string | null; photoId: string | null; similarToPhotoId: string | null; createdAt: string }
type SportInput = Omit<Sport, 'id'>
type ExerciseInput = Omit<Exercise, 'id'>
type TemplateInput = Omit<Template, 'id' | 'isBuiltIn'>

const adminTraining = {
  sports: () => api<Sport[]>('/api/admin/sports'),
  saveSport: (id: string | null, s: SportInput) => api<Sport>(id ? `/api/admin/sports/${id}` : '/api/admin/sports', { method: id ? 'PUT' : 'POST', body: s }),
  exercises: () => api<Exercise[]>('/api/admin/exercises'),
  saveExercise: (id: string | null, e: ExerciseInput) => api<Exercise>(id ? `/api/admin/exercises/${id}` : '/api/admin/exercises', { method: id ? 'PUT' : 'POST', body: e }),
  templates: () => api<Template[]>('/api/admin/templates'),
  saveTemplate: (id: string | null, t: TemplateInput) => api<Template>(id ? `/api/admin/templates/${id}` : '/api/admin/templates', { method: id ? 'PUT' : 'POST', body: t }),
  deleteTemplate: (id: string) => api<void>(`/api/admin/templates/${id}`, { method: 'DELETE' }),
  rules: () => api<WorkoutRules>('/api/admin/settings/workout-rules'),
  saveRules: (r: WorkoutRules) => api<WorkoutRules>('/api/admin/settings/workout-rules', { method: 'PUT', body: r }),
  reviews: (status: ReviewStatus, page: number) => api<Paged<ReviewItem>>(`/api/admin/reviews?status=${status}&page=${page}&pageSize=10`),
  approve: (id: string) => api<ReviewItem>(`/api/admin/reviews/${id}/approve`, { method: 'POST' }),
  reject: (id: string, reason: string) => api<ReviewItem>(`/api/admin/reviews/${id}/reject`, { method: 'POST', body: { reason } }),
}

function LocalizedInput({ label, value, onChange, multiline = false }: { label: string; value: Localized; onChange: (v: Localized) => void; multiline?: boolean }) {
  const Field = multiline ? 'textarea' : 'input'
  return (
    <fieldset className="grid gap-2 text-sm sm:grid-cols-2">
      <label>{label} (TR)<Field className="system-input" value={value.tr} onChange={(e) => onChange({ ...value, tr: e.target.value })} /></label>
      <label>{label} (EN)<Field className="system-input" value={value.en ?? ''} onChange={(e) => onChange({ ...value, en: e.target.value || null })} /></label>
    </fieldset>
  )
}

/** Stat weights editor; shows the running sum, which must be 1 (spec §4.3). */
function WeightsInput({ value, onChange }: { value: StatWeights; onChange: (v: StatWeights) => void }) {
  const { t } = useTranslation()
  const sum = Object.values(value).reduce((a, b) => a + b, 0)
  return (
    <fieldset className="text-sm">
      <legend>{t('admin.training.statWeights')} <span className={Math.abs(sum - 1) <= 0.01 || sum === 0 ? 'text-emerald-300' : 'text-red-300'}>Σ {sum.toFixed(2)}</span></legend>
      <div className="mt-1 grid grid-cols-3 gap-2 sm:grid-cols-9">
        {STATS.map((s) => (
          <label key={s} className="text-center text-xs">{s}
            <input className="system-input px-1 text-center" inputMode="decimal" value={value[s] ?? ''}
              onChange={(e) => { const n = Number(e.target.value); const next = { ...value }; if (!e.target.value || Number.isNaN(n) || n === 0) delete next[s]; else next[s] = n; onChange(next) }} />
          </label>
        ))}
      </div>
    </fieldset>
  )
}

function useSave<T>(fn: (v: T) => Promise<unknown>, keys: string[][], onDone?: () => void) {
  const { t } = useTranslation()
  const qc = useQueryClient()
  return useMutation({
    mutationFn: fn,
    onSuccess: () => { keys.forEach((k) => void qc.invalidateQueries({ queryKey: k })); notify({ title: t('common.saved'), variant: 'success' }); onDone?.() },
  })
}

const emptySport: SportInput = { key: '', name: { tr: '', en: null }, icon: '🏅', category: 'Cardio', loggingMode: 'Session', tracksDistance: false, isOutdoor: false, requiresPhoto: false, statWeights: {}, sortOrder: 100, isActive: true, muscles: [], maxSpeedKmh: null }

export function AdminSports() {
  const { t, i18n } = useTranslation()
  const q = useQuery({ queryKey: ['admin', 'sports'], queryFn: adminTraining.sports })
  const [edit, setEdit] = useState<{ id: string | null; v: SportInput } | null>(null)
  const save = useSave(() => adminTraining.saveSport(edit!.id, edit!.v), [['admin', 'sports'], ['sports']], () => setEdit(null))
  return (
    <div>
      <PageTitle>{t('admin.sports')}</PageTitle>
      <button type="button" className="system-button mb-3" onClick={() => setEdit({ id: null, v: emptySport })}>＋ {t('common.create')}</button>
      {edit && (
        <form className="system-card mb-4 space-y-3" onSubmit={(e) => { e.preventDefault(); save.mutate(undefined) }}>
          <div className="grid gap-2 text-sm sm:grid-cols-4">
            <label>{t('admin.training.key')}<input className="system-input" disabled={!!edit.id} value={edit.v.key} onChange={(e) => setEdit({ ...edit, v: { ...edit.v, key: e.target.value } })} /></label>
            <label>{t('admin.training.icon')}<input className="system-input" value={edit.v.icon} onChange={(e) => setEdit({ ...edit, v: { ...edit.v, icon: e.target.value } })} /></label>
            <label>{t('admin.training.category')}<select className="system-input" value={edit.v.category} onChange={(e) => setEdit({ ...edit, v: { ...edit.v, category: e.target.value as Sport['category'] } })}>
              {['Strength', 'Cardio', 'Mobility', 'Team', 'Racket', 'Combat'].map((c) => <option key={c}>{c}</option>)}</select></label>
            <label>{t('admin.training.mode')}<select className="system-input" value={edit.v.loggingMode} onChange={(e) => setEdit({ ...edit, v: { ...edit.v, loggingMode: e.target.value as Sport['loggingMode'] } })}>
              <option value="Session">{t('admin.training.modeSession')}</option><option value="ExerciseSets">{t('admin.training.modeSets')}</option></select></label>
          </div>
          <LocalizedInput label={t('admin.training.name')} value={edit.v.name} onChange={(name) => setEdit({ ...edit, v: { ...edit.v, name } })} />
          <div className="flex flex-wrap gap-4 text-sm">
            {(['tracksDistance', 'isOutdoor', 'requiresPhoto', 'isActive'] as const).map((f) => (
              <label key={f} className="flex items-center gap-1"><input type="checkbox" checked={edit.v[f]} onChange={(e) => setEdit({ ...edit, v: { ...edit.v, [f]: e.target.checked } })} />{t(`admin.training.${f}`)}</label>
            ))}
            <label className="flex items-center gap-1">{t('admin.training.sortOrder')}<input className="system-input w-20" type="number" value={edit.v.sortOrder} onChange={(e) => setEdit({ ...edit, v: { ...edit.v, sortOrder: Number(e.target.value) } })} /></label>
          </div>
          <WeightsInput value={edit.v.statWeights} onChange={(statWeights) => setEdit({ ...edit, v: { ...edit.v, statWeights } })} />
          <div className="grid gap-2 text-sm sm:grid-cols-[3fr_1fr]">
            <label>{t('admin.training.sportMuscles')}
              <input className="system-input" placeholder="quads, calves" value={(edit.v.muscles ?? []).join(', ')}
                onChange={(e) => setEdit({ ...edit, v: { ...edit.v, muscles: e.target.value.split(',').map((m) => m.trim()).filter(Boolean) } })} /></label>
            <label>{t('admin.training.maxSpeed')}
              <input className="system-input" type="number" min={0} step="any" value={edit.v.maxSpeedKmh ?? ''}
                onChange={(e) => setEdit({ ...edit, v: { ...edit.v, maxSpeedKmh: e.target.value ? Number(e.target.value) : null } })} /></label>
          </div>
          <ErrorText error={save.error} />
          <div className="flex gap-2"><button type="submit" className="system-button" disabled={save.isPending}>{t('common.save')}</button><button type="button" className="system-button-ghost" onClick={() => setEdit(null)}>{t('common.cancel')}</button></div>
        </form>
      )}
      <ErrorText error={q.error} />
      <div className="system-card overflow-x-auto">
        <table className={tableClass}>
          <thead><tr><th /><th>{t('admin.training.name')}</th><th>{t('admin.training.mode')}</th><th>{t('admin.training.statWeights')}</th><th>{t('admin.training.flags')}</th><th /></tr></thead>
          <tbody>
            {q.data?.map((s) => (
              <tr key={s.id} className={s.isActive ? '' : 'opacity-50'}>
                <td><Glyph e={s.icon} /></td><td>{loc(s.name, i18n.language)}<div className="text-xs text-slate-500">{s.key}</div></td><td>{s.loggingMode}</td>
                <td className="text-xs">{Object.entries(s.statWeights).map(([k, v]) => `${k} ${v}`).join(', ')}</td>
                <td className="text-xs">{s.requiresPhoto && <><Glyph e="📷" /> </>}{s.tracksDistance && <><Glyph e="📏" /> </>}{s.isOutdoor && <Glyph e="🌳" />}</td>
                <td><button type="button" className="system-button-ghost px-2 py-1 text-xs" onClick={() => { const { id, ...v } = s; setEdit({ id, v }) }}>{t('admin.edit')}</button></td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  )
}

export function AdminExercises() {
  const { t, i18n } = useTranslation()
  const sports = useQuery({ queryKey: ['admin', 'sports'], queryFn: adminTraining.sports })
  const q = useQuery({ queryKey: ['admin', 'exercises'], queryFn: adminTraining.exercises })
  const [search, setSearch] = useState('')
  const [edit, setEdit] = useState<{ id: string | null; v: ExerciseInput } | null>(null)
  const save = useSave(() => adminTraining.saveExercise(edit!.id, edit!.v), [['admin', 'exercises'], ['exercises']], () => setEdit(null))
  const setSportDefault = sports.data?.find((s) => s.loggingMode === 'ExerciseSets')?.id ?? ''
  const blank: ExerciseInput = { sportId: setSportDefault, key: '', name: { tr: '', en: null }, description: { tr: '', en: null }, tracking: 'WeightReps', primaryMuscles: [], secondaryMuscles: [], equipment: null, defaultRestSeconds: 90, formTips: { tr: '', en: null }, commonMistakes: { tr: '', en: null }, mediaUrl: null, statWeights: { STR: 1 }, isActive: true }
  const toggleMuscle = (list: string[], m: string) => (list.includes(m) ? list.filter((x) => x !== m) : [...list, m])
  const list = (q.data ?? []).filter((e) => !search || `${e.key} ${e.name.tr} ${e.name.en}`.toLowerCase().includes(search.toLowerCase()))
  return (
    <div>
      <PageTitle>{t('admin.exercises')}</PageTitle>
      <div className="mb-3 flex gap-2">
        <button type="button" className="system-button" onClick={() => setEdit({ id: null, v: blank })}>＋ {t('common.create')}</button>
        <input className="system-input" placeholder={t('common.search')} value={search} onChange={(e) => setSearch(e.target.value)} />
      </div>
      {edit && (
        <form className="system-card mb-4 space-y-3" onSubmit={(e) => { e.preventDefault(); save.mutate(undefined) }}>
          <div className="grid gap-2 text-sm sm:grid-cols-4">
            <label>{t('admin.training.key')}<input className="system-input" disabled={!!edit.id} value={edit.v.key} onChange={(e) => setEdit({ ...edit, v: { ...edit.v, key: e.target.value } })} /></label>
            <label>{t('admin.training.sport')}<select className="system-input" value={edit.v.sportId} onChange={(e) => setEdit({ ...edit, v: { ...edit.v, sportId: e.target.value } })}>
              {sports.data?.filter((s) => s.loggingMode === 'ExerciseSets').map((s) => <option key={s.id} value={s.id}>{loc(s.name, i18n.language)}</option>)}</select></label>
            <label>{t('admin.training.tracking')}<select className="system-input" value={edit.v.tracking} onChange={(e) => setEdit({ ...edit, v: { ...edit.v, tracking: e.target.value as Tracking } })}>
              {['WeightReps', 'BodyweightReps', 'Duration', 'DistanceDuration'].map((x) => <option key={x}>{x}</option>)}</select></label>
            <label>{t('admin.training.rest')}<input className="system-input" type="number" value={edit.v.defaultRestSeconds} onChange={(e) => setEdit({ ...edit, v: { ...edit.v, defaultRestSeconds: Number(e.target.value) } })} /></label>
            <label>{t('admin.training.equipment')}<input className="system-input" value={edit.v.equipment ?? ''} onChange={(e) => setEdit({ ...edit, v: { ...edit.v, equipment: e.target.value || null } })} /></label>
            <label className="sm:col-span-3">{t('admin.training.media')}<input className="system-input" placeholder="https://…" value={edit.v.mediaUrl ?? ''} onChange={(e) => setEdit({ ...edit, v: { ...edit.v, mediaUrl: e.target.value || null } })} /></label>
          </div>
          <LocalizedInput label={t('admin.training.name')} value={edit.v.name} onChange={(name) => setEdit({ ...edit, v: { ...edit.v, name } })} />
          <LocalizedInput multiline label={t('admin.training.description')} value={edit.v.description} onChange={(description) => setEdit({ ...edit, v: { ...edit.v, description } })} />
          <LocalizedInput multiline label={t('admin.training.tips')} value={edit.v.formTips} onChange={(formTips) => setEdit({ ...edit, v: { ...edit.v, formTips } })} />
          <LocalizedInput multiline label={t('admin.training.mistakes')} value={edit.v.commonMistakes} onChange={(commonMistakes) => setEdit({ ...edit, v: { ...edit.v, commonMistakes } })} />
          {(['primaryMuscles', 'secondaryMuscles'] as const).map((field) => (
            <fieldset key={field} className="text-sm"><legend>{t(`admin.training.${field}`)}</legend>
              <div className="mt-1 flex flex-wrap gap-1">{MUSCLES.map((m) => (
                <button key={m} type="button" aria-pressed={edit.v[field].includes(m)} onClick={() => setEdit({ ...edit, v: { ...edit.v, [field]: toggleMuscle(edit.v[field], m) } })}
                  className={`rounded-sm border px-2 py-0.5 text-xs ${edit.v[field].includes(m) ? 'border-sky-300 bg-sky-400/20' : 'border-slate-600'}`}>{t(`training.muscles.${m}`)}</button>))}</div>
            </fieldset>
          ))}
          <WeightsInput value={edit.v.statWeights} onChange={(statWeights) => setEdit({ ...edit, v: { ...edit.v, statWeights } })} />
          <label className="flex items-center gap-1 text-sm"><input type="checkbox" checked={edit.v.isActive} onChange={(e) => setEdit({ ...edit, v: { ...edit.v, isActive: e.target.checked } })} />{t('admin.training.isActive')}</label>
          <ErrorText error={save.error} />
          <div className="flex gap-2"><button type="submit" className="system-button" disabled={save.isPending}>{t('common.save')}</button><button type="button" className="system-button-ghost" onClick={() => setEdit(null)}>{t('common.cancel')}</button></div>
        </form>
      )}
      <ErrorText error={q.error} />
      <div className="system-card overflow-x-auto">
        <table className={tableClass}>
          <thead><tr><th>{t('admin.training.name')}</th><th>{t('admin.training.tracking')}</th><th>{t('admin.training.primaryMuscles')}</th><th>{t('admin.training.statWeights')}</th><th /></tr></thead>
          <tbody>
            {list.map((e) => (
              <tr key={e.id} className={e.isActive ? '' : 'opacity-50'}>
                <td>{loc(e.name, i18n.language)}<div className="text-xs text-slate-500">{e.key}</div></td><td className="text-xs">{e.tracking}</td>
                <td className="text-xs">{e.primaryMuscles.join(', ')}</td><td className="text-xs">{Object.entries(e.statWeights).map(([k, v]) => `${k} ${v}`).join(', ')}</td>
                <td><button type="button" className="system-button-ghost px-2 py-1 text-xs" onClick={() => { const { id, ...v } = e; setEdit({ id, v }) }}>{t('admin.edit')}</button></td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  )
}

export function AdminTemplates() {
  const { t, i18n } = useTranslation()
  const qc = useQueryClient()
  const sports = useQuery({ queryKey: ['admin', 'sports'], queryFn: adminTraining.sports })
  const exercises = useQuery({ queryKey: ['admin', 'exercises'], queryFn: adminTraining.exercises })
  const q = useQuery({ queryKey: ['admin', 'templates'], queryFn: adminTraining.templates })
  const [edit, setEdit] = useState<{ id: string | null; v: TemplateInput } | null>(null)
  const save = useSave(() => adminTraining.saveTemplate(edit!.id, edit!.v), [['admin', 'templates'], ['templates']], () => setEdit(null))
  const del = useMutation({ mutationFn: adminTraining.deleteTemplate, onSuccess: () => void qc.invalidateQueries({ queryKey: ['admin', 'templates'] }) })
  const lang = i18n.language
  const sport = sports.data?.find((s) => s.id === edit?.v.sportId)
  const exOptions = (exercises.data ?? []).filter((e) => e.sportId === edit?.v.sportId)
  const blankItem = (): TemplateItem => ({ exerciseId: exOptions[0]?.id ?? '', groupKey: null, groupType: 'None', targetSets: 3, targetReps: 10, targetWeightKg: null, targetDurationSeconds: null, targetDistanceMeters: null, restSeconds: null })
  const setItem = (i: number, patch: Partial<TemplateItem>) => edit && setEdit({ ...edit, v: { ...edit.v, items: edit.v.items.map((x, j) => (j === i ? { ...x, ...patch } : x)) } })
  const num = (v: string) => (v === '' ? null : Number(v))
  return (
    <div>
      <PageTitle>{t('admin.templates')}</PageTitle>
      <button type="button" className="system-button mb-3" onClick={() => setEdit({ id: null, v: { sportId: sports.data?.[0]?.id ?? '', name: { tr: '', en: null }, description: { tr: '', en: null }, programKey: null, programName: null, dayOrder: 1, isActive: true, items: [] } })}>＋ {t('common.create')}</button>
      {edit && (
        <form className="system-card mb-4 space-y-3" onSubmit={(e) => { e.preventDefault(); save.mutate(undefined) }}>
          <div className="grid gap-2 text-sm sm:grid-cols-3">
            <label>{t('admin.training.sport')}<select className="system-input" value={edit.v.sportId} onChange={(e) => setEdit({ ...edit, v: { ...edit.v, sportId: e.target.value, items: [] } })}>
              {sports.data?.map((s) => <option key={s.id} value={s.id}>{loc(s.name, lang)}</option>)}</select></label>
            <label>{t('admin.training.programKey')}<input className="system-input" value={edit.v.programKey ?? ''} onChange={(e) => setEdit({ ...edit, v: { ...edit.v, programKey: e.target.value || null, programName: e.target.value ? edit.v.programName ?? { tr: '', en: null } : null } })} /></label>
            <label>{t('admin.training.day')}<input className="system-input" type="number" value={edit.v.dayOrder} onChange={(e) => setEdit({ ...edit, v: { ...edit.v, dayOrder: Number(e.target.value) } })} /></label>
          </div>
          {edit.v.programKey && <LocalizedInput label={t('admin.training.programName')} value={edit.v.programName ?? { tr: '', en: null }} onChange={(programName) => setEdit({ ...edit, v: { ...edit.v, programName } })} />}
          <LocalizedInput label={t('admin.training.name')} value={edit.v.name} onChange={(name) => setEdit({ ...edit, v: { ...edit.v, name } })} />
          <LocalizedInput multiline label={t('admin.training.description')} value={edit.v.description} onChange={(description) => setEdit({ ...edit, v: { ...edit.v, description } })} />
          {sport?.loggingMode === 'ExerciseSets' && (
            <div className="space-y-2 text-sm">
              {edit.v.items.map((it, i) => (
                <div key={i} className="flex flex-wrap items-end gap-2 border-t border-slate-700/50 pt-2">
                  <label className="flex-1">{t('admin.exercises')}<select className="system-input" value={it.exerciseId} onChange={(e) => setItem(i, { exerciseId: e.target.value })}>
                    {exOptions.map((e) => <option key={e.id} value={e.id}>{loc(e.name, lang)}</option>)}</select></label>
                  <label className="w-16">{t('admin.training.sets')}<input className="system-input" type="number" value={it.targetSets} onChange={(e) => setItem(i, { targetSets: Number(e.target.value) })} /></label>
                  <label className="w-16">{t('training.reps')}<input className="system-input" type="number" value={it.targetReps ?? ''} onChange={(e) => setItem(i, { targetReps: num(e.target.value) })} /></label>
                  <label className="w-20">kg<input className="system-input" type="number" value={it.targetWeightKg ?? ''} onChange={(e) => setItem(i, { targetWeightKg: num(e.target.value) })} /></label>
                  <label className="w-20">{t('training.seconds')}<input className="system-input" type="number" value={it.targetDurationSeconds ?? ''} onChange={(e) => setItem(i, { targetDurationSeconds: num(e.target.value) })} /></label>
                  <label className="w-20">{t('admin.training.group')}<input className="system-input" value={it.groupKey ?? ''} onChange={(e) => setItem(i, { groupKey: e.target.value || null })} /></label>
                  <label className="w-28">{t('admin.training.groupType')}<select className="system-input" value={it.groupType} onChange={(e) => setItem(i, { groupType: e.target.value as TemplateItem['groupType'] })}>
                    <option>None</option><option>Superset</option><option>Circuit</option></select></label>
                  <button type="button" className="system-button-ghost px-2 py-1" onClick={() => setEdit({ ...edit, v: { ...edit.v, items: edit.v.items.filter((_, j) => j !== i) } })}><Glyph e="✕" /></button>
                </div>
              ))}
              <button type="button" className="system-button-ghost px-3 py-1" onClick={() => setEdit({ ...edit, v: { ...edit.v, items: [...edit.v.items, blankItem()] } })}>＋ {t('training.addExercise')}</button>
            </div>
          )}
          <label className="flex items-center gap-1 text-sm"><input type="checkbox" checked={edit.v.isActive} onChange={(e) => setEdit({ ...edit, v: { ...edit.v, isActive: e.target.checked } })} />{t('admin.training.isActive')}</label>
          <ErrorText error={save.error} />
          <div className="flex gap-2"><button type="submit" className="system-button" disabled={save.isPending}>{t('common.save')}</button><button type="button" className="system-button-ghost" onClick={() => setEdit(null)}>{t('common.cancel')}</button></div>
        </form>
      )}
      <ErrorText error={q.error ?? del.error} />
      <div className="system-card overflow-x-auto">
        <table className={tableClass}>
          <thead><tr><th>{t('admin.training.programName')}</th><th>{t('admin.training.day')}</th><th>{t('admin.training.name')}</th><th>{t('admin.exercises')}</th><th /></tr></thead>
          <tbody>
            {q.data?.map((tpl) => (
              <tr key={tpl.id} className={tpl.isActive ? '' : 'opacity-50'}>
                <td>{loc(tpl.programName, lang) || '—'}</td><td>{tpl.dayOrder}</td><td>{loc(tpl.name, lang)}</td><td>{tpl.items.length}</td>
                <td className="whitespace-nowrap">
                  <button type="button" className="system-button-ghost px-2 py-1 text-xs" onClick={() => { const { id, isBuiltIn: _b, ...v } = tpl; setEdit({ id, v }) }}>{t('admin.edit')}</button>
                  <button type="button" className="system-button-ghost ml-1 px-2 py-1 text-xs" onClick={() => window.confirm(t('admin.training.deleteConfirm')) && del.mutate(tpl.id)}>{t('common.delete')}</button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  )
}

const RULE_KEYS: (keyof WorkoutRules)[] = ['maxWorkoutMinutes', 'maxExercisesPerWorkout', 'maxSetsPerExercise', 'maxRepsPerSet', 'maxWeightKg', 'maxDistanceKm', 'maxBackdateDays',
  'maxPhotoWorkoutsPerDay', 'reviewPhotoWorkoutLongerThanMinutes', 'maxPhotoMegabytes', 'photoMaxDimension', 'photoJpegQuality', 'similarPhotoMaxDistance', 'restoreWindowHours']

export function AdminRules() {
  const { t } = useTranslation()
  const q = useQuery({ queryKey: ['admin', 'rules'], queryFn: adminTraining.rules })
  const [form, setForm] = useState<WorkoutRules | null>(null)
  useEffect(() => { if (q.data) setForm(q.data) }, [q.data])
  const save = useSave(() => adminTraining.saveRules(form!), [['admin', 'rules']])
  return (
    <div className="max-w-2xl">
      <PageTitle>{t('admin.rules')}</PageTitle>
      <ErrorText error={q.error} />
      {form && (
        <form className="system-card grid gap-3 sm:grid-cols-2" onSubmit={(e) => { e.preventDefault(); save.mutate(undefined) }}>
          {RULE_KEYS.map((k) => (
            <label key={k} className="text-sm">{t(`admin.rulesForm.${k}`)}
              <input className="system-input" type="number" step="any" value={form[k]} onChange={(e) => setForm({ ...form, [k]: Number(e.target.value) })} />
            </label>
          ))}
          <div className="sm:col-span-2"><ErrorText error={save.error} /><button type="submit" className="system-button" disabled={save.isPending}>{t('common.save')}</button></div>
        </form>
      )}
    </div>
  )
}

/** Review queue for suspicious photo workouts (similar photo, unusually long). */
export function AdminReviews() {
  const { t, i18n } = useTranslation()
  const qc = useQueryClient()
  const [status, setStatus] = useState<ReviewStatus>('PendingReview')
  const [page, setPage] = useState(1)
  const sports = useQuery({ queryKey: ['sports'], queryFn: () => api<Sport[]>('/api/sports') })
  const q = useQuery({ queryKey: ['admin', 'reviews', status, page], queryFn: () => adminTraining.reviews(status, page) })
  const decide = useMutation({
    mutationFn: ({ id, ok }: { id: string; ok: boolean }) => ok ? adminTraining.approve(id) : adminTraining.reject(id, window.prompt(t('admin.reviewsForm.reason')) ?? ''),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: ['admin', 'reviews'] }); notify({ title: t('common.saved'), variant: 'success' }) },
  })
  const sportName = (id: string) => { const s = sports.data?.find((x) => x.id === id); return s ? `${loc(s.name, i18n.language)}` : '' }
  return (
    <div>
      <PageTitle>{t('admin.reviews')}</PageTitle>
      <div className="mb-3 flex gap-2">
        {(['PendingReview', 'Approved', 'Rejected'] as ReviewStatus[]).map((s) => (
          <button key={s} type="button" className={status === s ? 'system-button px-3 py-1' : 'system-button-ghost px-3 py-1'} onClick={() => { setStatus(s); setPage(1) }}>{t(`training.review.${s}`)}</button>
        ))}
      </div>
      <ErrorText error={q.error ?? decide.error} />
      {q.data?.items.length === 0 && <Empty />}
      <div className="grid gap-3 lg:grid-cols-2">
        {q.data?.items.map((r) => (
          <article key={r.workoutId} className="system-card space-y-2 text-sm">
            <p className="font-semibold">{sportName(r.sportId)} · {r.userName}</p>
            <p className="text-xs text-slate-400">{new Date(r.startedAt).toLocaleString(i18n.language)} · {formatDuration(r.durationSeconds)}{r.intensity ? ` · ${t(`training.intensity.${r.intensity}`)}` : ''}</p>
            {r.reason && <p className="text-amber-200">{t(`training.reviewReason.${r.reason}`, { defaultValue: r.reason })}</p>}
            {r.notes && <p className="text-slate-300"><Glyph e="📝" /> {r.notes}</p>}
            <div className="grid grid-cols-2 gap-2">
              {r.photoId && <figure><AuthImage path={`/api/photos/${r.photoId}`} alt={t('admin.reviewsForm.photo')} className="w-full rounded-sm" /><figcaption className="text-xs text-slate-500">{t('admin.reviewsForm.photo')}</figcaption></figure>}
              {r.similarToPhotoId && <figure><AuthImage path={`/api/photos/${r.similarToPhotoId}`} alt={t('admin.reviewsForm.similar')} className="w-full rounded-sm" /><figcaption className="text-xs text-slate-500">{t('admin.reviewsForm.similar')}</figcaption></figure>}
            </div>
            {status === 'PendingReview' && (
              <div className="flex gap-2">
                <button type="button" className="system-button px-3 py-1" disabled={decide.isPending} onClick={() => decide.mutate({ id: r.workoutId, ok: true })}>{t('admin.reviewsForm.approve')}</button>
                <button type="button" className="system-button-danger px-3 py-1" disabled={decide.isPending} onClick={() => decide.mutate({ id: r.workoutId, ok: false })}>{t('admin.reviewsForm.reject')}</button>
              </div>
            )}
          </article>
        ))}
      </div>
      {q.data && q.data.totalCount > 10 && <Pager page={page} pageSize={10} total={q.data.totalCount} onPage={setPage} />}
    </div>
  )
}
