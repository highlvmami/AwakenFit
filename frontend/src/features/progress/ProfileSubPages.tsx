import { Glyph } from '../../system-ui/Glyph'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { ApiError } from '../../lib/apiError'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { notify } from '../../system-ui/notificationStore'
import { useAuthStore } from '../auth/authStore'
import { useSports, useUserSettings } from '../training/catalog'
import { compressImage } from '../training/photo'
import { loc } from '../training/types'
import { formatDuration, toDisplayWeight, weightLabel } from '../training/units'
import { Avatar, Bar, MuscleMap, RadarChart, STAT_ICONS, StatHistoryChart } from './components'
import { CountUp, useInvalidateProgress, useProgress, useSourceName } from './hooks'
import { formatDerived } from './logic'
import { progressApi } from './progressApi'
import type { PersonalRecord, ProfileVisibility } from './types'
import { EmptyState, SkeletonList } from '../../system-ui/states'
import { AccountPrivacySections } from '../ops/AccountPrivacy'

const Back = ({ to = '/profile' }: { to?: string }) => {
  const { t } = useTranslation()
  return <Link to={to} className="text-sm text-sky-300 hover:underline">← {t('common.back')}</Link>
}

const errorText = (e: unknown, t: (k: string) => string) =>
  e instanceof ApiError ? (t(`errors.${e.code}`) !== `errors.${e.code}` ? t(`errors.${e.code}`) : e.message) : t('errors.generic')

/** §4.5 "İncele": one stat in depth. */
export function StatDetailPage() {
  const { t } = useTranslation()
  const { code = 'STR' } = useParams()
  const { data: progress } = useProgress()
  const detail = useQuery({ queryKey: ['stat', code, progress?.totalXp], queryFn: () => progressApi.stat(code) })
  const name = useSourceName()
  if (!detail.data || !progress) return <SkeletonList rows={3} />
  const s = detail.data.stat
  const sources = [['training', s.training], ['allocated', s.allocated], ['equipment', s.equipment], ['title', s.title], ['class', s.class], ['companion', s.companion]] as const
  const maxSource = Math.max(1, ...detail.data.topSources.map((x) => x.amount))

  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-4">
      <Back />
      <SystemWindow title={`${t('progress.inspect')}: ${t(`progress.statNames.${s.code}`)}`}>
        <div className="flex items-center gap-4">
          <span className="text-5xl text-sky-300"><Glyph e={STAT_ICONS[s.code]} /></span>
          <div>
            <p className="text-5xl font-black text-sky-100 drop-shadow-[0_0_12px_var(--glow)]"><CountUp value={s.total} /></p>
            <p className="text-sm text-slate-400">{t(`progress.statHelp.${s.code}`)}</p>
          </div>
        </div>
        <div className="mt-3">
          <p className="mb-1 text-xs text-slate-400">{t('progress.nextCost', { into: Math.floor(s.progressInto), cost: Math.ceil(s.costForNext) })}</p>
          <Bar value={s.progressInto} max={s.costForNext} label={t('progress.nextPoint', { stat: s.code })} />
        </div>
      </SystemWindow>

      <div className="grid gap-4 md:grid-cols-2">
        <section className="system-card">
          <h2 className="mb-2 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('progress.sourcesTitle')}</h2>
          <ul className="flex flex-col gap-1 text-sm">
            {sources.map(([k, v]) => (
              <li key={k} className={`flex justify-between ${v === 0 ? 'text-slate-500' : ''}`}><span>{t(`progress.statSources.${k}`)}</span><span className="font-semibold">{v}</span></li>
            ))}
          </ul>
        </section>
        <section className="system-card">
          <h2 className="mb-2 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('progress.effectTitle')}</h2>
          <ul className="flex flex-col gap-1 text-sm">
            {detail.data.effectPerPoint.map((e) => {
              const unit = progress.derived.find((d) => d.key === e.key)?.unit ?? ''
              return <li key={e.key} className="flex justify-between"><span>{t(`progress.derived.${e.key}`)}</span><span className="text-emerald-300">+{formatDerived(e.delta, unit)}</span></li>
            })}
            {detail.data.effectPerPoint.length === 0 && <li className="text-slate-500">{t('progress.effectCapped')}</li>}
          </ul>
        </section>
      </div>

      <section className="system-card">
        <h2 className="mb-2 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('progress.topSources')}</h2>
        {detail.data.topSources.length === 0 && <p className="text-sm text-slate-500">{t('progress.noSources')}</p>}
        <ul className="flex flex-col gap-2">
          {detail.data.topSources.map((x) => (
            <li key={`${x.kind}-${x.sourceId}`} className="text-sm">
              <div className="flex justify-between"><span>{name(x.kind, x.sourceId)}</span><span className="text-slate-400">{Math.round(x.amount)}</span></div>
              <Bar value={x.amount} max={maxSource} label={name(x.kind, x.sourceId)} height="h-1.5" />
            </li>
          ))}
        </ul>
      </section>

      <div className="grid gap-4 md:grid-cols-2">
        <section className="system-card">
          <h2 className="mb-2 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('progress.historyTitle')}</h2>
          <StatHistoryChart points={detail.data.history} />
        </section>
        <section className="system-card">
          <h2 className="mb-2 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('progress.radar')}</h2>
          <RadarChart values={Object.fromEntries(progress.stats.map((x) => [x.code, x.total]))} previous={progress.statsMonthAgo} size={220} />
          <p className="text-center text-xs text-slate-500">{t('progress.radarLegend')}</p>
        </section>
      </div>
    </div>
  )
}

/** I8 + B6 — muscle map with this week's load or current fatigue. */
export function BodyPage() {
  const { t, i18n } = useTranslation()
  const [mode, setMode] = useState<'week' | 'fatigue'>('week')
  const body = useQuery({ queryKey: ['body'], queryFn: progressApi.body })
  if (!body.data) return <SkeletonList rows={3} />
  const values = mode === 'week' ? body.data.weeklyLoad : body.data.fatigue
  const rows = Object.entries(values).sort((a, b) => b[1] - a[1])
  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-4">
      <Back />
      <SystemWindow title={t('progress.body.title')}>
        <div className="mb-3 flex justify-center gap-2" role="radiogroup" aria-label={t('progress.body.mode')}>
          {(['week', 'fatigue'] as const).map((m) => (
            <button key={m} type="button" role="radio" aria-checked={mode === m} className={mode === m ? 'system-button px-3 py-1' : 'system-button-ghost px-3 py-1'} onClick={() => setMode(m)}>
              {t(`progress.body.${m}`)}
            </button>
          ))}
        </div>
        <MuscleMap values={values} mode={mode} />
        <p className="mt-2 text-center text-xs text-slate-400">{t(mode === 'week' ? 'progress.body.weekHelp' : 'progress.body.fatigueHelp', { hours: body.data.halfLifeHours })}</p>
      </SystemWindow>
      <section className="system-card">
        {rows.length === 0 && <p className="text-sm text-slate-500">{t('progress.body.empty')}</p>}
        <ul className="grid gap-x-6 gap-y-1 sm:grid-cols-2">
          {rows.map(([m, v]) => (
            <li key={m} className="text-sm">
              <div className="flex justify-between">
                <span>{t(`training.muscles.${m}`)}</span>
                <span className="text-slate-400">
                  {mode === 'fatigue' ? `${Math.round(v)} / 100 · XP ×${(1 - v / 200).toFixed(2)}` : `${Math.round(v)}${body.data.weeklySets[m] ? ` · ${t('progress.body.sets', { count: body.data.weeklySets[m] })}` : ''}`}
                </span>
              </div>
              <Bar value={v} max={mode === 'fatigue' ? 100 : Math.max(...rows.map((r) => r[1]))} color={mode === 'fatigue' ? 'amber' : 'sky'} label={m} height="h-1.5" />
            </li>
          ))}
        </ul>
        <p className="mt-3 text-xs text-slate-500" lang={i18n.language}>{t('progress.body.health')}</p>
      </section>
    </div>
  )
}

/** B5 — personal records. */
/** Shows a record value in the user's units ("100 kg", "12 tekrar", "5:10 /km"). */
export function useRecordFormatter() {
  const { t } = useTranslation()
  const { settings } = useUserSettings()
  return (type: string, value: number) => {
    switch (type) {
      case 'max-weight': case 'best-e1rm': return `${toDisplayWeight(value, settings.weightUnit)} ${weightLabel(settings.weightUnit)}`
      case 'max-reps': return t('progress.records.reps', { count: value })
      case 'max-duration': case 'longest-session': return formatDuration(value)
      case 'fastest-pace': return `${formatDuration(value)} /km`
      default: return `${(value / 1000).toFixed(2)} km`
    }
  }
}

export function RecordsPage() {
  const { t, i18n } = useTranslation()
  const records = useQuery({ queryKey: ['records'], queryFn: progressApi.records })
  const name = useSourceName()
  const format = useRecordFormatter()
  const fmt = (r: PersonalRecord) => format(r.type, r.value)
  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-4">
      <Back />
      <SystemWindow title={t('progress.records.title')}>
        {records.data?.length === 0 && <EmptyState icon="🏆" title={t('empty.records.title')} body={t('progress.records.empty')} action={{ to: '/train', label: t('empty.history.action') }} />}
        <ul className="divide-y divide-slate-800">
          {records.data?.map((r) => (
            <li key={`${r.sourceId}-${r.type}`} className="flex items-center justify-between gap-2 py-2 text-sm">
              <span>
                <span className="block font-semibold text-sky-100">{name(r.kind, r.sourceId)}</span>
                <span className="text-xs text-slate-400">{t(`progress.records.types.${r.type}`)} · {new Date(r.achievedAt).toLocaleDateString(i18n.language)}</span>
              </span>
              <Link to={`/history/${r.workoutId}`} className="text-lg font-bold text-amber-200">{fmt(r)}</Link>
            </li>
          ))}
        </ul>
      </SystemWindow>
    </div>
  )
}

/** Bio, favorite sports (max 5), avatar and visibility. */
export function ProfileEditPage() {
  const { t, i18n } = useTranslation()
  const qc = useQueryClient()
  const navigate = useNavigate()
  const profile = useQuery({ queryKey: ['profile'], queryFn: progressApi.profile })
  const sports = useSports()
  const [bio, setBio] = useState('')
  const [favs, setFavs] = useState<string[]>([])
  const [visibility, setVisibility] = useState<ProfileVisibility>('Friends')
  const [avatarVersion, setAvatarVersion] = useState(0)

  useEffect(() => {
    if (!profile.data) return
    setBio(profile.data.bio ?? '')
    setFavs(profile.data.favoriteSportIds)
    setVisibility(profile.data.visibility)
  }, [profile.data])

  const save = useMutation({
    mutationFn: () => progressApi.saveProfile({ bio: bio.trim() || null, favoriteSportIds: favs, visibility }),
    onSuccess: (p) => { qc.setQueryData(['profile'], p); notify({ variant: 'success', title: t('common.saved') }); navigate('/profile') },
  })
  const avatar = useMutation({
    mutationFn: async (file: File | null) => file ? progressApi.uploadAvatar(await compressImage(file, 512, 0.9)) : progressApi.removeAvatar(),
    onSuccess: (p) => { qc.setQueryData(['profile'], p); setAvatarVersion((v) => v + 1) },
  })

  if (!profile.data) return <SkeletonList rows={3} />
  const toggle = (id: string) => setFavs((f) => f.includes(id) ? f.filter((x) => x !== id) : f.length >= 5 ? f : [...f, id])

  return (
    <div className="mx-auto flex max-w-2xl flex-col gap-4">
      <Back />
      <SystemWindow title={t('progress.editProfile')}>
        <form className="flex flex-col gap-4" onSubmit={(e) => { e.preventDefault(); save.mutate() }}>
          <div className="flex items-center gap-3">
            <Avatar userId={profile.data.userId} hasAvatar={profile.data.hasAvatar} name={profile.data.userName} size="h-20 w-20" version={avatarVersion} />
            <label className="system-button-ghost cursor-pointer px-3 py-1 text-sm">
              {t('progress.avatar.choose')}
              <input type="file" accept="image/*" className="sr-only" onChange={(e) => e.target.files?.[0] && avatar.mutate(e.target.files[0])} />
            </label>
            {profile.data.hasAvatar && <button type="button" className="system-button-ghost px-3 py-1 text-sm" onClick={() => avatar.mutate(null)}>{t('progress.avatar.remove')}</button>}
          </div>
          {avatar.error && <p className="text-sm text-red-300">{errorText(avatar.error, t)}</p>}
          <label className="flex flex-col gap-1 text-sm">
            {t('progress.bio')}
            <textarea className="system-input min-h-20 px-2 py-1.5" maxLength={200} value={bio} onChange={(e) => setBio(e.target.value)} />
            <span className="self-end text-xs text-slate-500">{bio.length}/200</span>
          </label>
          <fieldset>
            <legend className="mb-1 text-sm">{t('progress.favorites', { count: favs.length })}</legend>
            <div className="flex flex-wrap gap-1.5">
              {(sports.data ?? []).map((s) => (
                <button key={s.id} type="button" aria-pressed={favs.includes(s.id)} onClick={() => toggle(s.id)}
                  className={`rounded-full border px-2.5 py-1 text-xs ${favs.includes(s.id) ? 'border-sky-300 bg-sky-400/20 text-sky-100' : 'border-slate-600 text-slate-300'}`}>
                  <Glyph e={s.icon} /> {loc(s.name, i18n.language)}
                </button>
              ))}
            </div>
          </fieldset>
          <label className="flex flex-col gap-1 text-sm">
            {t('progress.visibility.label')}
            <select className="system-input px-2 py-1.5" value={visibility} onChange={(e) => setVisibility(e.target.value as ProfileVisibility)}>
              {(['Public', 'Friends', 'Private'] as const).map((v) => <option key={v} value={v}>{t(`progress.visibility.${v}`)}</option>)}
            </select>
          </label>
          {save.error && <p className="text-sm text-red-300">{errorText(save.error, t)}</p>}
          <button type="submit" className="system-button self-start" disabled={save.isPending}>{t('common.save')}</button>
        </form>
      </SystemWindow>
    </div>
  )
}

/** Password change (spec §2), haptics (M1) and progress reset with double confirmation. */
export function AccountSettingsPage() {
  const { t } = useTranslation()
  const user = useAuthStore((s) => s.user)
  const invalidate = useInvalidateProgress()
  const qc = useQueryClient()
  const [mode, setMode] = useState<'GameOnly' | 'Everything'>('GameOnly')
  const [confirmName, setConfirmName] = useState('')
  const [asking, setAsking] = useState(false)

  const reset = useMutation({
    mutationFn: () => progressApi.reset(mode, confirmName),
    onSuccess: () => {
      setAsking(false)
      setConfirmName('')
      invalidate()
      void qc.invalidateQueries({ queryKey: ['workouts'] })
      notify({ variant: 'warning', title: t('progress.reset.done') })
    },
  })

  return (
    <div className="mx-auto flex max-w-2xl flex-col gap-4">
      {user?.hasPassword !== false && !user?.isDemo && <SystemWindow title={t('account.password.title')}><ChangePasswordForm /></SystemWindow>}

      <section className="system-card">
        <h2 className="mb-2 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('account.prefs')}</h2>
        <p className="text-sm text-slate-300">{t('account.prefsMoved')}</p>
        <Link to="/settings/appearance" className="system-button-ghost mt-2 px-3 py-1 text-sm">{t('nav.appearance')}</Link>
      </section>

      <AccountPrivacySections />

      <section className="system-card border-red-500/40">
        <h2 className="mb-2 text-sm font-semibold tracking-widest text-red-300 uppercase">{t('progress.reset.title')}</h2>
        <fieldset className="flex flex-col gap-1 text-sm">
          {(['GameOnly', 'Everything'] as const).map((m) => (
            <label key={m} className="flex items-start gap-2">
              <input type="radio" name="reset-mode" checked={mode === m} onChange={() => setMode(m)} className="mt-1" />
              <span><span className="font-semibold">{t(`progress.reset.${m}`)}</span><span className="block text-xs text-slate-400">{t(`progress.reset.${m}Help`)}</span></span>
            </label>
          ))}
        </fieldset>
        <label className="mt-3 flex flex-col gap-1 text-sm">
          {t('progress.reset.typeName', { name: user?.userName })}
          <input className="system-input px-2 py-1.5" value={confirmName} onChange={(e) => setConfirmName(e.target.value)} autoComplete="off" />
        </label>
        <button type="button" className="system-button-danger mt-3" disabled={confirmName.trim().toLowerCase() !== user?.userName.toLowerCase()} onClick={() => setAsking(true)}>
          {t('progress.reset.button')}
        </button>
        {reset.error && <p className="mt-2 text-sm text-red-300">{errorText(reset.error, t)}</p>}
      </section>

      {asking && (
        <SystemWindow modal variant="danger" title={t('progress.reset.confirmTitle')} onClose={() => setAsking(false)}
          actions={<>
            <button type="button" className="system-button-danger" disabled={reset.isPending} onClick={() => reset.mutate()}>{t('progress.reset.button')}</button>
            <button type="button" className="system-button-ghost" onClick={() => setAsking(false)}>{t('common.cancel')}</button>
          </>}>
          <p>{t(`progress.reset.confirm${mode}`)}</p>
        </SystemWindow>
      )}
    </div>
  )
}

export function ChangePasswordForm({ onDone }: { onDone?: () => void }) {
  const { t } = useTranslation()
  const [current, setCurrent] = useState('')
  const [next, setNext] = useState('')
  const [repeat, setRepeat] = useState('')
  const change = useMutation({
    mutationFn: () => progressApi.changePassword(current, next),
    onSuccess: () => {
      setCurrent(''); setNext(''); setRepeat('')
      notify({ variant: 'success', title: t('account.password.changed') })
      onDone?.()
    },
  })
  const mismatch = repeat.length > 0 && next !== repeat
  return (
    <form className="flex flex-col gap-2" onSubmit={(e) => { e.preventDefault(); if (!mismatch) change.mutate() }}>
      <label className="flex flex-col gap-1 text-sm">{t('account.password.current')}
        <input type="password" autoComplete="current-password" className="system-input px-2 py-1.5" value={current} onChange={(e) => setCurrent(e.target.value)} required /></label>
      <label className="flex flex-col gap-1 text-sm">{t('account.password.new')}
        <input type="password" autoComplete="new-password" minLength={8} className="system-input px-2 py-1.5" value={next} onChange={(e) => setNext(e.target.value)} required /></label>
      <label className="flex flex-col gap-1 text-sm">{t('account.password.repeat')}
        <input type="password" autoComplete="new-password" className="system-input px-2 py-1.5" value={repeat} onChange={(e) => setRepeat(e.target.value)} required /></label>
      {mismatch && <p className="text-sm text-amber-300">{t('account.password.mismatch')}</p>}
      {change.error && <p className="text-sm text-red-300">{errorText(change.error, t)}</p>}
      <button type="submit" className="system-button self-start" disabled={change.isPending || mismatch}>{t('account.password.submit')}</button>
    </form>
  )
}
