import { Glyph } from '../../system-ui/Glyph'
import { Medal } from '../../design/Medal'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { NavLink } from 'react-router-dom'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { notify } from '../../system-ui/notificationStore'
import { ErrorText } from '../admin/shared'
import { Bar } from '../progress/components'
import { haptic } from '../progress/haptics'
import { PROGRESS_KEY } from '../progress/hooks'
import { useExerciseMap, useSports } from '../training/catalog'
import { loc } from '../training/types'
import { calendarGrid, compareWeeks, daysLeft, defaultDeadline, progressText, questPercent, rewardParts, weekStart } from './logic'
import { questsApi } from './questsApi'
import { GOAL_METRICS, type Achievement, type Chain, type FeatureLock, type Goal, type MetricFilter, type Quest, type QuestMetric, type Reward, type Today } from './types'
import { EmptyState, SkeletonGrid, SkeletonList } from '../../system-ui/states'
import { ShareCardButton } from '../social/ShareCard'

export const TODAY_KEY = ['motivation', 'today'] as const

export function useToday() {
  return useQuery({ queryKey: TODAY_KEY, queryFn: questsApi.today, staleTime: 15_000 })
}

/** Everything a saved workout can change on these pages. */
export function useInvalidateMotivation() {
  const qc = useQueryClient()
  return () => void qc.invalidateQueries({ queryKey: ['motivation'] })
}

function useRewardText() {
  const { t } = useTranslation()
  return (r: Reward | null | undefined) => rewardParts(r, t('progress.xp'), t('progress.pointsShort'), t('quests.gold'), t('quests.diamonds')).join(' · ')
}

/** A9 — "50 reps of Pull-ups", "3 workouts", "Run 5 km"… */
export function useMetricLabel() {
  const { t, i18n } = useTranslation()
  const { map } = useExerciseMap()
  const sports = useSports()
  return (metric: QuestMetric, filter: MetricFilter | null | undefined) => {
    const base = t(`quests.metrics.${metric}`)
    const ex = filter?.exerciseId ? map.get(filter.exerciseId) : undefined
    const sport = filter?.sportId ? sports.data?.find((s) => s.id === filter.sportId) : undefined
    const scope = ex ? loc(ex.name, i18n.language)
      : sport ? `${loc(sport.name, i18n.language)}`
        : filter?.muscle ? t(`training.muscles.${filter.muscle}`, { defaultValue: filter.muscle })
          : filter?.category ? t(`quests.categories.${filter.category}`, { defaultValue: filter.category }) : null
    return scope ? `${base} · ${scope}` : base
  }
}

export function QuestsNav() {
  const { t } = useTranslation()
  const tabs = [
    { to: '/quests', label: t('quests.tabs.today'), end: true },
    { to: '/quests/achievements', label: t('quests.tabs.achievements') },
    { to: '/quests/chains', label: t('quests.tabs.chains') },
    { to: '/quests/goals', label: t('quests.tabs.goals') },
    { to: '/quests/report', label: t('quests.tabs.report') },
  ]
  return (
    <nav aria-label={t('nav.quests')} className="mb-4 flex gap-1 overflow-x-auto whitespace-nowrap border-b border-sky-400/20">
      {tabs.map((x) => (
        <NavLink key={x.to} to={x.to} end={x.end}
          className={({ isActive }) => `px-3 py-2 text-sm tracking-wider uppercase ${isActive ? 'border-b-2 border-sky-400 text-sky-200' : 'text-slate-400 hover:text-sky-200'}`}>
          {x.label}
        </NavLink>
      ))}
    </nav>
  )
}

function Wallet({ gold, diamonds }: { gold: number; diamonds: number }) {
  const { t } = useTranslation()
  return (
    <div className="flex gap-3 text-sm" aria-label={t('quests.wallet')}>
      <span className="rounded border border-amber-400/40 px-2 py-0.5 text-amber-200" title={t('quests.gold')}><Glyph e="🪙" /> {gold.toLocaleString()}</span>
      <span className="rounded border border-cyan-300/40 px-2 py-0.5 text-cyan-200" title={t('quests.diamonds')}><Glyph e="💎" /> {diamonds.toLocaleString()}</span>
    </div>
  )
}

/** H4 — one System line per day. */
export function MessageOfDay({ today }: { today: Today | undefined }) {
  const { i18n } = useTranslation()
  if (!today?.message) return null
  return <p className="system-card border-l-4 border-l-sky-400 text-sm text-sky-100 italic">{loc(today.message, i18n.language)}</p>
}

function QuestRow({ q }: { q: Quest }) {
  const { t, i18n } = useTranslation()
  const label = useMetricLabel()
  const reward = useRewardText()
  const done = q.status === 'Completed', failed = q.status === 'Failed'
  return (
    <li className={`rounded border p-3 ${done ? 'border-emerald-400/50 bg-emerald-400/5' : failed ? 'border-red-400/40 opacity-70' : 'border-slate-700'}`}>
      <div className="flex items-start justify-between gap-3">
        <div className="min-w-0">
          <p className="flex items-center gap-2 font-semibold text-sky-100"><span aria-hidden="true"><Medal icon={q.icon} tier={done ? 'Gold' : 'quest'} size={32} /></span>{loc(q.name, i18n.language)}</p>
          <p className="text-xs text-slate-400">{label(q.metric, q.filter)}</p>
        </div>
        <span className={`shrink-0 text-xs font-semibold tracking-wider uppercase ${done ? 'text-emerald-300' : failed ? 'text-red-300' : 'text-slate-300'}`}>
          {done ? t('quests.status.Completed') : failed ? t('quests.status.Failed') : progressText(q.progress, q.target)}
        </span>
      </div>
      <div className="mt-2"><Bar value={questPercent(q)} max={100} color={q.kind === 'Penalty' ? 'red' : done ? 'amber' : 'sky'} label={loc(q.name, i18n.language)} height="h-1.5" /></div>
      <p className="mt-1 text-xs text-amber-200/80">{reward(q.reward)}</p>
    </li>
  )
}

function QuestList({ title, quests, extra }: { title: string; quests: Quest[]; extra?: ReactNode }) {
  if (quests.length === 0 && !extra) return null
  return (
    <section className="system-card" aria-label={title}>
      <h2 className="mb-2 text-sm font-semibold tracking-widest text-sky-300 uppercase">{title}</h2>
      {extra}
      <ul className="grid gap-2">{quests.map((q) => <QuestRow key={q.id} q={q} />)}</ul>
    </section>
  )
}

function LockedNote({ lock }: { lock: FeatureLock | undefined }) {
  const { t, i18n } = useTranslation()
  if (!lock || lock.unlocked) return null
  return <p className="text-sm text-slate-400"><Glyph e="🔒" /> {t('quests.locked', { name: loc(lock.name, i18n.language), level: lock.minLevel })}</p>
}

/** A1/A2/A3/A10/C3/J3 — today's quests, streak, login bonus, rest day, sleep and status effects. */
export function QuestsPage() {
  const { t, i18n } = useTranslation()
  const qc = useQueryClient()
  const today = useToday()
  const reward = useRewardText()
  const [bonusOpen, setBonusOpen] = useState(false)
  const [sleep, setSleep] = useState('')
  const [confirmRest, setConfirmRest] = useState(false)

  const setToday = (d: Today) => {
    qc.setQueryData(TODAY_KEY, d)
    void qc.invalidateQueries({ queryKey: PROGRESS_KEY })
  }
  const claim = useMutation({
    mutationFn: questsApi.claimBonus,
    onSuccess: (r) => {
      setToday(r.today)
      setBonusOpen(false)
      void haptic('quest')
      notify({ variant: 'success', title: t('quests.bonus.claimed', { day: r.day }), message: reward(r.reward) })
    },
  })
  const rest = useMutation({ mutationFn: questsApi.restDay, onSuccess: (d) => { setToday(d); setConfirmRest(false); notify({ variant: 'info', title: t('quests.rest.done') }) } })
  const logSleep = useMutation({ mutationFn: (h: number) => questsApi.sleep(h), onSuccess: (d) => { setToday(d); setSleep(''); notify({ variant: 'success', title: t('common.saved') }) } })

  const d = today.data
  const lock = (f: string) => d?.locks.find((l) => l.feature === f)

  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-4">
      <QuestsNav />
      <ErrorText error={today.error ?? claim.error ?? rest.error ?? logSleep.error} />
      {!d ? <SkeletonList rows={5} /> : (
        <>
          <div className="flex flex-wrap items-center justify-between gap-3">
            <Wallet gold={d.gold} diamonds={d.diamonds} />
            {d.bonus.available && (
              <button type="button" className="system-button animate-pulse" onClick={() => setBonusOpen(true)}><Glyph e="🎁" /> {t('quests.bonus.open')}</button>
            )}
          </div>
          <MessageOfDay today={d} />

          {d.penalty && (
            <SystemWindow variant="danger" title={t('quests.penalty.title')} className="max-w-none!">
              <p className="mb-2 text-sm">{t('quests.penalty.body', { pct: Math.round((1 - (d.effects.find((e) => e.key === 'penalty')?.statMultiplier ?? 0.95)) * 100) })}</p>
              <ul><QuestRow q={d.penalty} /></ul>
            </SystemWindow>
          )}

          <section className="system-card grid gap-3 sm:grid-cols-3" aria-label={t('quests.streak.title')}>
            <div>
              <p className="text-xs tracking-widest text-slate-400 uppercase">{t('quests.streak.title')}</p>
              <p className="text-3xl font-bold text-amber-200 drop-shadow-[0_0_8px_#f59e0b]"><Glyph e="🔥" /> {d.streak.current}</p>
              <p className="text-xs text-slate-400">{t('quests.streak.longest', { n: d.streak.longest })}</p>
            </div>
            <div className="text-sm text-slate-300">
              <p>{t('quests.streak.bonus', { pct: Math.round((d.streak.xpMultiplier - 1) * 100) })}</p>
              {d.streak.nextMilestone && <p>{t('quests.streak.next', { n: d.streak.nextMilestone })}</p>}
              <p>{d.streak.trainedToday ? t('quests.streak.trained') : d.streak.restToday ? t('quests.rest.today') : t('quests.streak.notYet')}</p>
            </div>
            <div className="flex flex-col gap-2 text-sm">
              <button type="button" className="system-button-ghost" disabled={d.streak.restToday || d.streak.restDaysLeft <= 0 || d.streak.trainedToday}
                onClick={() => setConfirmRest(true)}>
                
                <Glyph e="😴" /> {t('quests.rest.declare', { n: d.streak.restDaysLeft })}
              </button>
              <form className="flex gap-2" onSubmit={(e) => { e.preventDefault(); const h = Number(sleep); if (h > 0) logSleep.mutate(h) }}>
                <label className="sr-only" htmlFor="sleep-hours">{t('quests.sleep.label')}</label>
                <input id="sleep-hours" className="system-input w-20" type="number" min={0} max={16} step={0.5} placeholder={d.sleepHours?.toString() ?? '7.5'}
                  value={sleep} onChange={(e) => setSleep(e.target.value)} />
                <button type="submit" className="system-button-ghost px-2" disabled={!sleep || logSleep.isPending}>{t('quests.sleep.save')}</button>
              </form>
              <p className="text-xs text-slate-500">{d.sleepHours != null ? t('quests.sleep.logged', { h: d.sleepHours }) : t('quests.sleep.help')}</p>
            </div>
          </section>

          {d.effects.length > 0 && (
            <section className="flex flex-wrap gap-2" aria-label={t('quests.effects.title')}>
              {d.effects.map((e) => (
                <span key={e.key} title={t(`quests.effects.${e.key}.help`, { defaultValue: '' })}
                  className={`rounded border px-2 py-1 text-xs ${e.kind === 'Buff' ? 'border-emerald-400/50 text-emerald-200' : 'border-red-400/50 text-red-200'}`}>
                  {e.kind === 'Buff' ? '▲' : '▼'} {t(`quests.effects.${e.key}.name`, { defaultValue: e.key })}
                  {e.xpMultiplier !== 1 && ` · XP ${e.xpMultiplier > 1 ? '+' : ''}${Math.round((e.xpMultiplier - 1) * 100)}%`}
                  {e.statMultiplier !== 1 && ` · ${t('quests.effects.stats')} ${Math.round((e.statMultiplier - 1) * 100)}%`}
                  {e.damageMultiplier !== 1 && ` · ${t('quests.effects.damage')} ${Math.round((e.damageMultiplier - 1) * 100)}%`}
                </span>
              ))}
            </section>
          )}

          <QuestList title={t('quests.daily', { pct: Math.round(d.difficulty * 100) })} quests={d.daily} />
          <QuestList title={t('quests.weekly')} quests={d.weekly} extra={<LockedNote lock={lock('weekly-quests')} />} />
          <QuestList title={t('quests.goalQuests')} quests={d.goalQuests} />

          <section className="system-card" aria-label={t('quests.hidden.title')}>
            <h2 className="mb-2 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('quests.hidden.title')}</h2>
            <LockedNote lock={lock('hidden-quests')} />
            <ul className="grid gap-2 sm:grid-cols-2">
              {d.hidden.map((h) => (
                <li key={h.id} className={`rounded border p-3 text-sm ${h.done ? 'border-emerald-400/50' : 'border-dashed border-slate-600'}`}>
                  {h.done ? (
                    <>
                      <p className="font-semibold text-emerald-200"><Glyph e={h.icon} /> {loc(h.name, i18n.language)}</p>
                      <p className="text-xs text-slate-400">{loc(h.description, i18n.language)}</p>
                      <p className="text-xs text-amber-200/80">{reward(h.reward)}</p>
                    </>
                  ) : (
                    <>
                      <p className="font-semibold text-slate-300"><Glyph e="❔" /> {t('quests.hidden.unknown')}</p>
                      <p className="text-xs text-slate-400 italic">{loc(h.hint, i18n.language)}</p>
                    </>
                  )}
                </li>
              ))}
            </ul>
          </section>

          <section className="system-card" aria-label={t('quests.locks.title')}>
            <h2 className="mb-2 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('quests.locks.title')}</h2>
            <ul className="grid gap-1 text-sm sm:grid-cols-2">
              {d.locks.map((l) => (
                <li key={l.feature} className={l.unlocked ? 'text-sky-100' : 'text-slate-500'}>
                  <Glyph e={l.unlocked ? '✓' : '🔒'} /> {loc(l.name, i18n.language)} <span className="text-xs">({t('progress.lvShort')} {l.minLevel})</span>
                </li>
              ))}
            </ul>
          </section>
        </>
      )}

      {bonusOpen && d && (
        <SystemWindow modal variant="success" title={t('quests.bonus.title')} onClose={() => setBonusOpen(false)} className="max-w-2xl!"
          actions={<>
            <button type="button" className="system-button" disabled={claim.isPending} onClick={() => claim.mutate()}>{t('quests.bonus.claim')}</button>
            <button type="button" className="system-button-ghost" onClick={() => setBonusOpen(false)}>{t('common.close')}</button>
          </>}>
          <p className="mb-3 text-center text-sm">{t('quests.bonus.body')}</p>
          <ol className="grid grid-cols-4 gap-2 sm:grid-cols-7">
            {d.bonus.calendar.map((r, i) => {
              const day = i + 1
              const state = day < d.bonus.nextDay ? 'past' : day === d.bonus.nextDay ? 'next' : 'future'
              return (
                <li key={day} className={`rounded border p-2 text-center text-xs ${state === 'next' ? 'border-amber-300 bg-amber-300/10 text-amber-100' : state === 'past' ? 'border-emerald-400/40 text-emerald-300' : 'border-slate-700 text-slate-400'}`}>
                  <p className="font-semibold">{t('quests.bonus.day', { n: day })}</p>
                  {state === 'past' ? <p className="mt-1 text-lg"><Glyph e="✓" /></p> : rewardParts(r, t('progress.xp'), t('progress.pointsShort'), t('quests.gold'), t('quests.diamonds')).map((x) => <p key={x} className="whitespace-nowrap">{x}</p>)}
                </li>
              )
            })}
          </ol>
        </SystemWindow>
      )}
      {confirmRest && (
        <SystemWindow modal variant="warning" title={t('quests.rest.title')} onClose={() => setConfirmRest(false)}
          actions={<>
            <button type="button" className="system-button" disabled={rest.isPending} onClick={() => rest.mutate()}>{t('common.confirm')}</button>
            <button type="button" className="system-button-ghost" onClick={() => setConfirmRest(false)}>{t('common.cancel')}</button>
          </>}>
          <p className="text-sm">{t('quests.rest.body')}</p>
        </SystemWindow>
      )}
    </div>
  )
}

const tierColor = { Bronze: 'text-orange-300 border-orange-400/60', Silver: 'text-slate-200 border-slate-300/60', Gold: 'text-amber-200 border-amber-300/80' }

/** H6 — badge wall. Secret achievements stay "???" until earned. */
export function AchievementsPage() {
  const { t, i18n } = useTranslation()
  const q = useQuery({ queryKey: ['motivation', 'achievements'], queryFn: questsApi.achievements })
  const reward = useRewardText()
  const label = useMetricLabel()
  const [open, setOpen] = useState<Achievement | null>(null)
  const earned = (a: Achievement) => a.tiers.filter((x) => x.unlocked).length
  const total = q.data?.reduce((s, a) => s + a.tiers.length, 0) ?? 0
  const got = q.data?.reduce((s, a) => s + earned(a), 0) ?? 0
  return (
    <div className="mx-auto max-w-3xl">
      <QuestsNav />
      <ErrorText error={q.error} />
      {q.isLoading && <SkeletonGrid />}
      {q.data && <p className="mb-3 text-sm text-slate-400">{t('quests.achievements.summary', { got, total })}</p>}
      <ul className="grid grid-cols-3 gap-3 sm:grid-cols-5">
        {q.data?.map((a) => {
          const best = [...a.tiers].reverse().find((x) => x.unlocked)
          const hidden = a.secret && !best
          return (
            <li key={a.id}>
              <button type="button" onClick={() => setOpen(a)}
                className={`flex w-full flex-col items-center gap-1 rounded border p-3 text-center ${best ? tierColor[best.tier] + ' bg-slate-900/60' : 'border-slate-700 text-slate-500 grayscale'}`}>
                <span aria-hidden="true"><Medal icon={hidden ? '❔' : a.icon} tier={best?.tier ?? 'none'} size={64} stars={earned(a)} /></span>
                <span className="text-xs leading-tight">{hidden ? '???' : loc(a.name, i18n.language)}</span>
                <span className="text-[10px] tracking-wider">{a.tiers.map((x) => (x.unlocked ? '★' : '☆')).join('')}</span>
              </button>
            </li>
          )
        })}
      </ul>
      {open && (
        <SystemWindow modal title={open.secret && earned(open) === 0 ? '???' : `${loc(open.name, i18n.language)}`} onClose={() => setOpen(null)}
          actions={<button type="button" className="system-button" onClick={() => setOpen(null)}>{t('common.close')}</button>}>
          {open.secret && earned(open) === 0 ? <p className="text-sm">{t('quests.achievements.secret')}</p> : (
            <>
              <p className="text-sm">{loc(open.description, i18n.language)}</p>
              <p className="mb-2 text-xs text-slate-400">{label(open.metric, open.filter)} · {t('quests.achievements.current', { v: Math.round(open.value * 10) / 10 })}</p>
              <ul className="grid gap-2">
                {open.tiers.map((x) => (
                  <li key={x.tier} className={`rounded border p-2 text-sm ${tierColor[x.tier]} ${x.unlocked ? '' : 'opacity-60'}`}>
                    <div className="flex justify-between"><span>{t(`quests.tiers.${x.tier}`)}</span><span>{progressText(open.value, x.threshold)}</span></div>
                    <Bar value={Math.min(open.value, x.threshold)} max={x.threshold} color="amber" label={t(`quests.tiers.${x.tier}`)} height="h-1" />
                    <p className="text-xs text-amber-200/80">{reward(x.reward)}</p>
                  </li>
                ))}
              </ul>
            </>
          )}
        </SystemWindow>
      )}
    </div>
  )
}

/** H8 — sport quest chains, step by step. */
export function ChainsPage() {
  const { t, i18n } = useTranslation()
  const q = useQuery({ queryKey: ['motivation', 'chains'], queryFn: questsApi.chains })
  const reward = useRewardText()
  const label = useMetricLabel()
  return (
    <div className="mx-auto max-w-3xl">
      <QuestsNav />
      <ErrorText error={q.error} />
      {q.isLoading && <SkeletonList rows={3} />}
      <div className="grid gap-4">
        {q.data?.map((c: Chain) => (
          <section key={c.id} className={`system-card ${c.locked ? 'opacity-60' : ''}`} aria-label={loc(c.name, i18n.language)}>
            <div className="mb-2 flex items-center justify-between gap-2">
              <h2 className="font-semibold text-sky-100"><Glyph e={c.icon} /> {loc(c.name, i18n.language)}</h2>
              <span className="text-xs text-slate-400">{c.locked ? `${t('progress.lvShort')} ${c.minLevel}` : t('quests.chains.step', { n: Math.min(c.currentStep + 1, c.steps.length), total: c.steps.length })}</span>
            </div>
            <p className="mb-3 text-sm text-slate-400">{loc(c.description, i18n.language)}</p>
            <ol className="relative grid gap-2 border-l border-sky-400/30 pl-4">
              {c.steps.map((s, i) => {
                const current = i === c.currentStep && !c.locked
                return (
                  <li key={i} className={`text-sm ${s.done ? 'text-emerald-200' : current ? 'text-sky-100' : 'text-slate-500'}`}>
                    <span className={`absolute -left-1.5 mt-1 h-3 w-3 rounded-full ${s.done ? 'bg-emerald-400' : current ? 'bg-sky-400 shadow-[0_0_8px_var(--glow)]' : 'bg-slate-700'}`} aria-hidden="true" />
                    <div className="flex justify-between gap-2"><span>{loc(s.name, i18n.language)}</span><span className="text-xs">{s.done ? '✓' : progressText(s.value, s.target)}</span></div>
                    {current && <p className="text-xs text-slate-400">{label(s.metric, s.filter)} · <span className="text-amber-200/80">{reward(s.reward)}</span></p>}
                  </li>
                )
              })}
            </ol>
          </section>
        ))}
      </div>
    </div>
  )
}

/** F5 — personal goals with a deadline; each one also gets a weekly helper quest. */
export function GoalsPage() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const today = useToday()
  const goals = useQuery({ queryKey: ['motivation', 'goals'], queryFn: questsApi.goals })
  const label = useMetricLabel()
  const { map } = useExerciseMap()
  const { i18n } = useTranslation()
  const day = today.data?.date ?? new Date().toISOString().slice(0, 10)
  const [form, setForm] = useState({ title: '', metric: 'Workouts' as QuestMetric, target: 10, deadline: '', exerciseId: '' })
  const [cancel, setCancel] = useState<Goal | null>(null)
  const refresh = () => void qc.invalidateQueries({ queryKey: ['motivation'] })
  const create = useMutation({
    mutationFn: () => questsApi.createGoal({
      title: form.title.trim(), metric: form.metric, target: form.target, deadline: form.deadline || defaultDeadline(day),
      filter: form.exerciseId ? { exerciseId: form.exerciseId } : null,
    }),
    onSuccess: () => { setForm({ ...form, title: '' }); refresh(); notify({ variant: 'success', title: t('quests.goals.created') }) },
  })
  const cancelGoal = useMutation({ mutationFn: (id: string) => questsApi.cancelGoal(id), onSuccess: () => { setCancel(null); refresh() } })
  const lock = today.data?.locks.find((l) => l.feature === 'goals')
  const exerciseMetric = ['Reps', 'Sets', 'VolumeKg', 'BestSetReps', 'BestWeightKg'].includes(form.metric)
  const exercises = [...map.values()].sort((a, b) => loc(a.name, i18n.language).localeCompare(loc(b.name, i18n.language)))

  return (
    <div className="mx-auto max-w-3xl">
      <QuestsNav />
      <ErrorText error={goals.error ?? create.error ?? cancelGoal.error} />
      <LockedNote lock={lock} />
      <form className="system-card mb-4 grid gap-3 sm:grid-cols-2" onSubmit={(e) => { e.preventDefault(); create.mutate() }}>
        <h2 className="text-sm font-semibold tracking-widest text-sky-300 uppercase sm:col-span-2">{t('quests.goals.new')}</h2>
        <label className="text-sm sm:col-span-2">{t('quests.goals.titleLabel')}
          <input className="system-input" required maxLength={80} value={form.title} placeholder={t('quests.goals.placeholder')} onChange={(e) => setForm({ ...form, title: e.target.value })} />
        </label>
        <label className="text-sm">{t('quests.goals.metric')}
          <select className="system-input" value={form.metric} onChange={(e) => setForm({ ...form, metric: e.target.value as QuestMetric })}>
            {GOAL_METRICS.map((m) => <option key={m} value={m}>{t(`quests.metrics.${m}`)}</option>)}
          </select>
        </label>
        <label className="text-sm">{t('quests.goals.target')}
          <input className="system-input" type="number" min={0.1} step="any" required value={form.target} onChange={(e) => setForm({ ...form, target: Number(e.target.value) })} />
        </label>
        {exerciseMetric && (
          <label className="text-sm">{t('quests.goals.exercise')}
            <select className="system-input" value={form.exerciseId} onChange={(e) => setForm({ ...form, exerciseId: e.target.value })}>
              <option value="">{t('quests.goals.anyExercise')}</option>
              {exercises.map((x) => <option key={x.id} value={x.id}>{loc(x.name, i18n.language)}</option>)}
            </select>
          </label>
        )}
        <label className="text-sm">{t('quests.goals.deadline')}
          <input className="system-input" type="date" min={day} value={form.deadline || defaultDeadline(day)} onChange={(e) => setForm({ ...form, deadline: e.target.value })} />
        </label>
        <div className="sm:col-span-2"><button type="submit" className="system-button" disabled={create.isPending || (lock && !lock.unlocked)}>{t('quests.goals.create')}</button></div>
      </form>
      <ul className="grid gap-3">
        {goals.data?.length === 0 && <li><EmptyState icon="🎯" title={t('quests.goals.empty')} body={t('empty.goals.body')} /></li>}
        {goals.data?.map((g) => (
          <li key={g.id} className={`system-card ${g.status === 'Active' ? '' : 'opacity-70'}`}>
            <div className="flex items-start justify-between gap-2">
              <div>
                <p className="font-semibold text-sky-100">{g.title}</p>
                <p className="text-xs text-slate-400">{label(g.metric, g.filter)}</p>
              </div>
              <span className="text-xs tracking-wider text-slate-300 uppercase">
                {g.status === 'Active' ? t('quests.goals.daysLeft', { n: Math.max(0, daysLeft(day, g.deadline)) }) : t(`quests.goals.status.${g.status}`)}
              </span>
            </div>
            <div className="my-2"><Bar value={Math.min(g.progress, g.target)} max={g.target} color={g.status === 'Completed' ? 'amber' : 'sky'} label={g.title} /></div>
            <div className="flex items-center justify-between text-xs text-slate-400">
              <span>{progressText(g.progress, g.target)}</span>
              {g.status === 'Active' && <button type="button" className="system-button-ghost px-2 py-0.5 text-xs" onClick={() => setCancel(g)}>{t('common.cancel')}</button>}
            </div>
          </li>
        ))}
      </ul>
      {cancel && (
        <SystemWindow modal variant="warning" title={t('quests.goals.cancelTitle')} onClose={() => setCancel(null)}
          actions={<>
            <button type="button" className="system-button-danger" onClick={() => cancelGoal.mutate(cancel.id)}>{t('common.confirm')}</button>
            <button type="button" className="system-button-ghost" onClick={() => setCancel(null)}>{t('common.close')}</button>
          </>}>
          <p className="text-sm">{t('quests.goals.cancelBody', { title: cancel.title })}</p>
        </SystemWindow>
      )}
    </div>
  )
}

function Change({ value }: { value: number | null }) {
  const { t } = useTranslation()
  if (value === null) return <span className="text-xs text-emerald-300">▲ {t('quests.report.new')}</span>
  if (value === 0) return <span className="text-xs text-slate-500">±0%</span>
  return <span className={`text-xs ${value > 0 ? 'text-emerald-300' : 'text-red-300'}`}>{value > 0 ? '▲' : '▼'} {Math.abs(value)}%</span>
}

/** F3 weekly report and H7 activity calendar. */
export function ReportPage() {
  const { t, i18n } = useTranslation()
  const today = useToday()
  const sports = useSports()
  const day = today.data?.date ?? new Date().toISOString().slice(0, 10)
  const [offset, setOffset] = useState(0)
  const week = weekStart(day, offset)
  const report = useQuery({ queryKey: ['motivation', 'report', week], queryFn: () => questsApi.report(week) })
  const calendar = useQuery({ queryKey: ['motivation', 'calendar'], queryFn: () => questsApi.calendar(182) })
  const r = report.data
  const diff = r ? compareWeeks(r.this, r.previous) : null
  const grid = calendar.data ? calendarGrid(calendar.data.from, calendar.data.to, calendar.data.days, calendar.data.restDays) : []
  const shades = ['bg-slate-800', 'bg-sky-900', 'bg-sky-700', 'bg-sky-500', 'bg-sky-300 shadow-[0_0_6px_var(--glow)]']
  const rows: [string, keyof NonNullable<typeof diff>, (v: number) => string][] = [
    ['workouts', 'workouts', (v) => String(v)],
    ['minutes', 'minutes', (v) => String(Math.round(v))],
    ['volume', 'volumeKg', (v) => `${Math.round(v).toLocaleString()} kg`],
    ['distance', 'distanceKm', (v) => `${v.toFixed(1)} km`],
    ['xp', 'xp', (v) => v.toLocaleString()],
  ]

  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-4">
      <QuestsNav />
      <ErrorText error={report.error ?? calendar.error} />
      <section className="system-card" aria-label={t('quests.report.title')}>
        <div className="mb-3 flex items-center justify-between gap-2">
          <button type="button" className="system-button-ghost px-2 py-1" onClick={() => setOffset(offset - 1)} aria-label={t('common.previous')}>‹</button>
          <h2 className="text-center text-sm font-semibold tracking-widest text-sky-300 uppercase">
            {t('quests.report.title')}{r && <span className="block text-xs font-normal text-slate-400 normal-case">{r.weekStart} – {r.weekEnd}</span>}
          </h2>
          <button type="button" className="system-button-ghost px-2 py-1" disabled={offset >= 0} onClick={() => setOffset(offset + 1)} aria-label={t('common.next')}>›</button>
        </div>
        {r && diff && (
          <>
            <p className="mb-3 text-sm text-sky-100">
              {t('quests.report.headline', { workouts: r.this.workouts, days: r.this.activeDays })}
              {r.topMuscle && ` ${t('quests.report.topMuscle', { muscle: t(`training.muscles.${r.topMuscle}`, { defaultValue: r.topMuscle }) })}`}
              {offset === 0 && <ShareCardButton kind="week" detail={t('social.share.detail.week', { workouts: r.this.workouts, days: r.this.activeDays })} className="system-button-ghost ml-2 px-2 py-0.5 text-xs" />}
            </p>
            <dl className="grid grid-cols-2 gap-2 sm:grid-cols-5">
              {rows.map(([k, key, fmt]) => (
                <div key={k} className="rounded border border-slate-700 p-2">
                  <dt className="text-xs text-slate-400">{t(`quests.report.${k}`)}</dt>
                  <dd className="font-semibold text-sky-100">{fmt(r.this[key])}</dd>
                  <dd><Change value={diff[key]} /></dd>
                </div>
              ))}
            </dl>
            <div className="mt-3 flex flex-wrap gap-2 text-xs">
              {Object.entries(r.statGains).filter(([, v]) => v > 0).map(([k, v]) => <span key={k} className="rounded bg-sky-400/10 px-2 py-0.5 text-sky-200">{k} +{v}</span>)}
              {Object.entries(r.sports).map(([id, n]) => {
                const s = sports.data?.find((x) => x.id === id)
                return <span key={id} className="rounded bg-slate-800 px-2 py-0.5 text-slate-300">{s ? `${loc(s.name, i18n.language)}` : '?'} ×{n}</span>
              })}
              <span className="rounded bg-amber-400/10 px-2 py-0.5 text-amber-200"><Glyph e="🔥" /> {r.streakAtEnd}</span>
              {r.records > 0 && <span className="rounded bg-emerald-400/10 px-2 py-0.5 text-emerald-200"><Glyph e="🏆" /> {t('quests.report.records', { n: r.records })}</span>}
              <span className="rounded bg-slate-800 px-2 py-0.5 text-slate-300">{t('quests.report.quests', { n: r.this.questsCompleted })}</span>
            </div>
          </>
        )}
      </section>

      <section className="system-card" aria-label={t('quests.calendar.title')}>
        <h2 className="mb-2 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('quests.calendar.title')}</h2>
        <div className="flex gap-[3px] overflow-x-auto pb-1" role="grid" aria-label={t('quests.calendar.title')}>
          {grid.map((w, i) => (
            <div key={i} className="flex flex-col gap-[3px]" role="row">
              {w.map((c) => (
                <span key={c.date} role="gridcell"
                  title={c.inRange ? `${c.date}: ${c.workouts ? t('quests.calendar.tip', { n: c.workouts, xp: c.xp, min: Math.round(c.minutes) }) : c.rest ? t('quests.rest.today') : '—'}` : ''}
                  className={`h-3 w-3 rounded-[2px] ${!c.inRange ? 'opacity-0' : c.rest && c.level === 0 ? 'bg-indigo-900 ring-1 ring-indigo-400/60' : shades[c.level]}`} />
              ))}
            </div>
          ))}
        </div>
        <div className="mt-2 flex items-center gap-1 text-[10px] text-slate-400">
          {t('quests.calendar.less')} {shades.map((s) => <span key={s} className={`h-2.5 w-2.5 rounded-[2px] ${s}`} />)} {t('quests.calendar.more')}
          <span className="ml-3 h-2.5 w-2.5 rounded-[2px] bg-indigo-900 ring-1 ring-indigo-400/60" /> {t('quests.calendar.rest')}
        </div>
      </section>
    </div>
  )
}
