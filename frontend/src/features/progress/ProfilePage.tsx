import { Glyph } from '../../system-ui/Glyph'
import { ShareCardButton } from '../social/ShareCard'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { notify } from '../../system-ui/notificationStore'
import { useSports } from '../training/catalog'
import { loc } from '../training/types'
import { Avatar, Bar, CharacterPlaceholder, RadarChart, STAT_ICONS } from './components'
import { CharacterShowcase } from '../character/CharacterShowcase'
import { useCharacter, useQuality } from '../character/hooks'
import { haptic } from './haptics'
import { CountUp, PROGRESS_KEY, useProgress } from './hooks'
import { formatDerived, levelPercent, pendingTotal, previewAllocation } from './logic'
import { progressApi } from './progressApi'
import type { Progress, Stat, StatCode } from './types'
import { SkeletonList } from '../../system-ui/states'
import { questsApi } from '../quests/questsApi'

/**
 * Profile tab (spec §9): the 3D character showcase (C6) on the left, identity, level, XP/HP/MP and the
 * nine stats on the right, detailed derived values and the radar chart below. Mobile stacks them vertically.
 */
export function ProfilePage() {
  const { t, i18n } = useTranslation()
  const { data: progress, error } = useProgress()
  const profile = useQuery({ queryKey: ['profile'], queryFn: progressApi.profile })
  const sports = useSports()
  const [compare, setCompare] = useState(false)
  const character = useCharacter()
  const quality = useQuality()

  if (error) return <p className="text-red-300">{t('errors.generic')}</p>
  if (!progress || !profile.data) return <SkeletonList rows={4} />
  const p = profile.data
  const maxHp = progress.derived.find((d) => d.key === 'maxHp')?.value ?? 0
  const maxMp = progress.derived.find((d) => d.key === 'maxMp')?.value ?? 0
  const favorites = (sports.data ?? []).filter((s) => p.favoriteSportIds.includes(s.id))
  const totals = Object.fromEntries(progress.stats.map((s) => [s.code, s.total]))

  return (
    <div className="mx-auto flex max-w-5xl flex-col gap-4">
      <div className="grid grid-cols-[minmax(0,1fr)] gap-4 lg:grid-cols-[minmax(0,2fr)_minmax(0,3fr)]">
        <div className="order-2 lg:order-1">
          {character.data ? (
            <CharacterShowcase appearance={character.data.appearance} parts={character.data.parts} visual={character.data.visual} quality={quality}
              gear={character.data.gear} companion={character.data.companion}
              actions={<><Link to="/character" className="system-button-ghost px-2 py-1 text-xs">{t('character.edit')}</Link>
                <Link to={`/u/${p.userName}/character`} className="system-button-ghost px-2 py-1 text-xs">{t('character.publicView')}</Link></>} />
          ) : <CharacterPlaceholder level={progress.level} />}
        </div>

        <section className="system-card order-1 flex flex-col gap-3 lg:order-2" aria-labelledby="hunter-name">
          <div className="flex items-center gap-3">
            <Avatar userId={p.userId} hasAvatar={p.hasAvatar} name={p.userName} />
            <div className="min-w-0 flex-1">
              <h1 id="hunter-name" className="truncate text-xl font-bold tracking-wider text-sky-100">{p.userName}</h1>
              <p className="text-xs text-slate-400">
                {t('progress.rank')}: <span className="text-slate-200">{character.data?.visual.rank ?? 'E'}</span> · {t('progress.class')}: <span className="text-slate-200">{t('progress.unawakened')}</span>
                {' · '}{t('progress.titleLabel')}: <span className="text-slate-200">—</span>
              </p>
              <p className="text-xs text-slate-500">{t('progress.joined', { date: new Date(p.joinedAt).toLocaleDateString(i18n.language) })}</p>
            </div>
            <Link to="/profile/edit" className="system-button-ghost px-2 py-1 text-xs">{t('progress.editProfile')}</Link>
            <ShareCardButton kind="profile" className="system-button-ghost px-2 py-1 text-xs" />
          </div>

          <div>
            <div className="mb-1 flex items-baseline justify-between text-sm">
              <span className="font-semibold text-sky-200">{t('progress.level')} <span className="text-2xl"><CountUp value={progress.level} /></span></span>
              <span className="text-slate-400">
                {progress.isMaxLevel ? t('progress.maxLevel') : <><CountUp value={progress.xpIntoLevel} /> / {progress.xpForNext} XP</>}
              </span>
            </div>
            <Bar value={levelPercent(progress)} max={100} label={t('progress.xp')} />
            <p className="mt-1 text-xs text-slate-500">
              {t('progress.today', { xp: progress.xpToday, cap: progress.dailyXpCap })}
              {progress.heldWorkouts > 0 && <span className="ml-2 text-amber-300">{t('progress.held', { count: progress.heldWorkouts, xp: progress.heldXp })}</span>}
            </p>
          </div>
          <div className="grid grid-cols-2 gap-3 text-xs">
            <div><span className="text-rose-300">HP {maxHp}/{maxHp}</span><Bar value={1} max={1} color="red" label="HP" height="h-2" /></div>
            <div><span className="text-indigo-300">MP {maxMp}/{maxMp}</span><Bar value={1} max={1} color="blue" label="MP" height="h-2" /></div>
          </div>

          <StatsPanel progress={progress} />
        </section>
      </div>

      <section className="grid grid-cols-[minmax(0,1fr)] gap-4 lg:grid-cols-[minmax(0,3fr)_minmax(0,2fr)]">
        <div className="system-card">
          <h2 className="mb-2 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('progress.detailed')}</h2>
          <DerivedGrid progress={progress} />
        </div>
        <div className="system-card flex flex-col items-center">
          <div className="mb-1 flex w-full items-center justify-between">
            <h2 className="text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('progress.radar')}</h2>
            <label className="flex items-center gap-1 text-xs text-slate-400">
              <input type="checkbox" checked={compare} onChange={(e) => setCompare(e.target.checked)} />{t('progress.compareMonth')}
            </label>
          </div>
          <RadarChart values={totals} previous={compare ? progress.statsMonthAgo : null} />
        </div>
      </section>

      <section className="system-card grid grid-cols-[minmax(0,1fr)] gap-3 sm:grid-cols-2">
        <div>
          <h2 className="mb-2 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('progress.about')}</h2>
          <p className="text-sm text-slate-200">{p.bio ?? <span className="text-slate-500">{t('progress.noBio')}</span>}</p>
          <div className="mt-2 flex flex-wrap gap-1">
            {favorites.map((s) => <span key={s.id} className="rounded-full border border-sky-400/40 px-2 py-0.5 text-xs"><Glyph e={s.icon} /> {loc(s.name, i18n.language)}</span>)}
          </div>
        </div>
        <dl className="grid grid-cols-2 gap-2 text-sm">
          {([['totalWorkouts', p.highlights.totalWorkouts], ['totalMinutes', p.highlights.totalMinutes], ['currentStreak', p.highlights.currentStreak],
            ['longestStreak', p.highlights.longestStreak]] as const).map(([k, v]) => (
            <div key={k} className="rounded border border-slate-700/60 p-2">
              <dt className="text-xs text-slate-400">{t(`progress.highlights.${k}`)}</dt>
              <dd className="text-xl font-bold text-sky-100"><CountUp value={v} /></dd>
            </div>
          ))}
        </dl>
        <div className="flex flex-wrap gap-2 sm:col-span-2">
          <Link to="/profile/body" className="system-button-ghost px-3 py-1 text-sm">{t('progress.body.title')}</Link>
          <Link to="/profile/records" className="system-button-ghost px-3 py-1 text-sm">{t('progress.records.title')}</Link>
          <Link to="/quests/achievements" className="system-button-ghost px-3 py-1 text-sm">{t('progress.achievementsLink')}</Link>
        </div>
        <BadgeShowcase />
      </section>
    </div>
  )
}

/** The nine stats with "İncele" and the §4.4 point distribution (preview, undo before confirming). */
function StatsPanel({ progress }: { progress: Progress }) {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const [pending, setPending] = useState<Partial<Record<StatCode, number>>>({})
  const [confirming, setConfirming] = useState(false)
  const used = pendingTotal(pending)
  const left = progress.freePoints - used
  const preview = previewAllocation(pending, progress.pointEffects)

  const save = useMutation({
    mutationFn: () => progressApi.allocate(pending as Record<string, number>),
    onSuccess: (p) => {
      qc.setQueryData(PROGRESS_KEY, p)
      setPending({})
      setConfirming(false)
      void haptic('quest')
      notify({ variant: 'success', title: t('progress.allocate.done') })
    },
  })
  const change = (code: StatCode, d: number) => {
    void haptic('tap')
    setPending((s) => ({ ...s, [code]: Math.max(0, (s[code] ?? 0) + d) }))
  }

  return (
    <div>
      <div className="mb-1 flex items-center justify-between">
        <h2 className="text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('progress.stats')}</h2>
        {progress.freePoints > 0 && <span className="rounded bg-amber-400/15 px-2 py-0.5 text-xs text-amber-200">{t('progress.freePoints', { count: left })}</span>}
      </div>
      <ul className="flex flex-col gap-1.5">
        {progress.stats.map((s) => <StatRow key={s.code} stat={s} pending={pending[s.code] ?? 0} canAdd={left > 0} onChange={(d) => change(s.code, d)} />)}
      </ul>
      {progress.freePoints > 0 && (
        <div className="mt-3 flex h-56 flex-col rounded border border-amber-400/40 bg-amber-400/5 p-2 text-sm">
          <p className="mb-1 text-xs text-amber-200">{t('progress.allocate.preview')}</p>
          <ul className="grid min-h-0 flex-1 grid-cols-2 content-start gap-x-3 overflow-y-auto text-xs">
            {Object.entries(preview).map(([k, v]) => {
              const unit = progress.derived.find((d) => d.key === k)?.unit ?? ''
              return <li key={k}>{t(`progress.derived.${k}`)} <span className="text-emerald-300">+{formatDerived(v, unit)}</span></li>
            })}
          </ul>
          <div className="mt-2 flex gap-2">
            <button type="button" className="system-button px-3 py-1" disabled={used === 0} onClick={() => setConfirming(true)}>{t('progress.allocate.confirm')}</button>
            <button type="button" className="system-button-ghost px-3 py-1" onClick={() => setPending({})}>{t('progress.allocate.undo')}</button>
          </div>
        </div>
      )}
      {confirming && (
        <SystemWindow modal variant="warning" title={t('progress.allocate.title')} onClose={() => setConfirming(false)}
          actions={<>
            <button type="button" className="system-button" disabled={save.isPending} onClick={() => save.mutate()}>{t('common.confirm')}</button>
            <button type="button" className="system-button-ghost" onClick={() => setConfirming(false)}>{t('common.cancel')}</button>
          </>}>
          <p>{Object.entries(pending).filter(([, v]) => v).map(([k, v]) => `${k} +${v}`).join(' · ')}</p>
          <p className="mt-1 text-sm text-slate-400">{t('progress.allocate.permanent')}</p>
        </SystemWindow>
      )}
    </div>
  )
}

function StatRow({ stat, pending, canAdd, onChange }: { stat: Stat; pending: number; canAdd: boolean; onChange: (d: number) => void }) {
  const { t } = useTranslation()
  return (
    <li className="grid grid-cols-[4.5rem_1fr_auto] items-center gap-2">
      <span className="whitespace-nowrap text-sm font-bold text-sky-200" title={t(`progress.statNames.${stat.code}`)}><Glyph e={STAT_ICONS[stat.code]} /> {stat.code}</span>
      <div>
        <div className="flex items-baseline justify-between text-xs">
          <span className="text-slate-300">{t(`progress.statNames.${stat.code}`)}</span>
          <span className="text-base font-bold text-sky-100">
            <CountUp value={stat.total} />{pending > 0 && <span className="ml-1 text-emerald-300">+{pending}</span>}
          </span>
        </div>
        <Bar value={stat.progressInto} max={stat.costForNext} label={t('progress.nextPoint', { stat: stat.code })} height="h-1" />
      </div>
      <span className="flex items-center gap-1">
        <Link to={`/profile/stats/${stat.code}`} className="system-button-ghost px-2 py-0.5 text-xs">{t('progress.inspect')}</Link>
        {(canAdd || pending > 0) && (
          <>
            {pending > 0 && <button type="button" className="system-button-ghost px-2 py-0.5 text-xs" aria-label={t('progress.allocate.minus', { stat: stat.code })} onClick={() => onChange(-1)}>−</button>}
            <button type="button" className="system-button px-2 py-0.5 text-xs" disabled={!canAdd} aria-label={t('progress.allocate.plus', { stat: stat.code })} onClick={() => onChange(1)}>+</button>
          </>
        )}
      </span>
    </li>
  )
}

/** Every derived value with a tap-to-open breakdown of where it comes from. */
function DerivedGrid({ progress }: { progress: Progress }) {
  const { t } = useTranslation()
  const [open, setOpen] = useState<string | null>(null)
  return (
    <ul className="grid grid-cols-2 gap-1.5 sm:grid-cols-3">
      {progress.derived.map((d) => (
        <li key={d.key}>
          <button type="button" className={`w-full rounded border px-2 py-1.5 text-left transition ${open === d.key ? 'border-sky-400' : 'border-slate-700/60 hover:border-sky-400/50'}`}
            aria-expanded={open === d.key} onClick={() => setOpen(open === d.key ? null : d.key)}>
            <span className="block text-[11px] text-slate-400">{t(`progress.derived.${d.key}`)}</span>
            <span className="text-base font-semibold text-sky-100">{formatDerived(d.value, d.unit)}</span>
            {d.capped && <span className="ml-1 text-[10px] text-amber-300">{t('progress.capped')}</span>}
            {open === d.key && (
              <span className="mt-1 block border-t border-slate-700 pt-1 text-[11px] text-slate-300">
                {d.parts.map((part) => (
                  <span key={part.source} className="block">{['base', 'level', 'equipment'].includes(part.source) ? t(`progress.parts.${part.source}`) : part.source}: +{formatDerived(part.amount, d.unit)}</span>
                ))}
                {d.cap != null && <span className="block text-slate-500">{t('progress.cap', { cap: formatDerived(d.cap, d.unit) })}</span>}
              </span>
            )}
          </button>
        </li>
      ))}
    </ul>
  )
}

const TIER_RANK = { Bronze: 1, Silver: 2, Gold: 3 } as const
const TIER_STYLE = { Bronze: 'border-orange-400/60 text-orange-300', Silver: 'border-slate-300/60 text-slate-200', Gold: 'border-amber-300/80 text-amber-200' } as const

/** The six best badges the hunter has earned (highest tier first). Secret ones stay hidden until earned. */
function BadgeShowcase() {
  const { t, i18n } = useTranslation()
  const q = useQuery({ queryKey: ['motivation', 'achievements'], queryFn: questsApi.achievements })
  const earned = (q.data ?? [])
    .map((a) => ({ a, best: [...a.tiers].reverse().find((x) => x.unlocked) }))
    .filter((x): x is { a: NonNullable<typeof q.data>[number]; best: NonNullable<typeof x.best> } => !!x.best)
    .sort((x, y) => TIER_RANK[y.best.tier] - TIER_RANK[x.best.tier] || y.best.threshold - x.best.threshold)
    .slice(0, 6)
  return (
    <div className="sm:col-span-2" aria-label={t('progress.showcase')}>
      <h3 className="mb-2 text-xs tracking-widest text-slate-400 uppercase">{t('progress.showcase')}</h3>
      {earned.length === 0 ? <p className="text-xs text-slate-500">{t('progress.showcaseEmpty')}</p> : (
        <ul className="grid grid-cols-3 gap-2 sm:grid-cols-6">
          {earned.map(({ a, best }) => (
            <li key={a.id} className={`flex flex-col items-center gap-1 rounded border bg-slate-900/60 p-2 text-center ${TIER_STYLE[best.tier]}`} title={loc(a.description, i18n.language)}>
              <span className="text-2xl" aria-hidden="true"><Glyph e={a.icon} /></span>
              <span className="text-[11px] leading-tight">{loc(a.name, i18n.language)}</span>
              <span className="text-[10px]">{'★'.repeat(TIER_RANK[best.tier])}</span>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
