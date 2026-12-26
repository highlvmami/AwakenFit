import { Glyph } from '../../system-ui/Glyph'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../../lib/api'
import { SkeletonList } from '../../system-ui/states'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { notify } from '../../system-ui/notificationStore'
import { ErrorText } from '../admin/shared'
import { RewardLine } from '../combat/components'
import type { BoardRow } from '../competition/competitionApi'
import type { Reward } from '../quests/types'
import { UserRow } from '../social/components'
import { loc, type Localized } from '../training/types'

export interface SeasonInfo {
  id: string; key: string; name: Localized; description: Localized; icon: string; color: string; startsAt: string; endsAt: string; xpPerTier: number
  tiers: { tier: number; reward: Reward }[]; repeatReward: Reward | null
}
export interface SeasonProgress {
  season: SeasonInfo; seasonXp: number; tier: number; repeats: number; xpIntoTier: number; claimed: string[]; claimable: string[]; claimUntil: string
  maxRepeats: number
}
export interface SeasonEvent {
  id: string; key: string; seasonId: string | null; name: Localized; description: Localized; icon: string; color: string; startsAt: string; endsAt: string
  xpMultiplier: number; status: 'Upcoming' | 'Running' | 'Ended'; participated: boolean
  quests: { key: string; name: Localized; icon: string; metric: string; target: number; progress: number; completed: boolean; reward: Reward }[]
}
export interface Prestige {
  prestige: number; level: number; requiredLevel: number; maxPrestige: number; canPrestige: boolean; xpBonus: number; nextXpBonus: number; reward: Reward
  lifetimeXp: number; history: { prestige: number; level: number; xp: number; at: string }[]
}
interface Overview { current: SeasonProgress | null; unclaimed: SeasonProgress[]; events: SeasonEvent[]; prestige: Prestige }

export const seasonsApi = {
  overview: () => api<Overview>('/api/seasons'),
  claim: (id: string) => api<{ claimed: string[]; total: Reward; season: SeasonProgress }>(`/api/seasons/${id}/claim`, { method: 'POST' }),
  eventBoard: (key: string) => api<{ eventKey: string; rows: BoardRow[]; me: BoardRow | null; participants: number }>(`/api/seasons/events/${encodeURIComponent(key)}/leaderboard`),
  prestige: () => api<Prestige>('/api/seasons/prestige', { method: 'POST' }),
}

const h2 = 'mb-2 text-sm font-semibold tracking-widest text-sky-300 uppercase'

/** E4 free season pass, F1 events with their quests and leaderboards, J5 prestige. */
export function SeasonsPage() {
  const { t } = useTranslation()
  const data = useQuery({ queryKey: ['seasons'], queryFn: seasonsApi.overview })
  if (data.isLoading) return <div className="mx-auto max-w-3xl"><SkeletonList rows={4} /></div>
  const o = data.data
  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-4">
      <ErrorText error={data.error} />
      {o?.current ? <SeasonPass progress={o.current} /> : o && <section className="system-card text-sm text-slate-400">{t('seasons.none')}</section>}
      {o?.unclaimed.map((u) => <SeasonPass key={u.season.id} progress={u} ended />)}
      {o?.events.map((e) => <EventCard key={e.id} event={e} />)}
      {o && <PrestigeCard prestige={o.prestige} />}
    </div>
  )
}

function SeasonPass({ progress, ended = false }: { progress: SeasonProgress; ended?: boolean }) {
  const { t, i18n } = useTranslation()
  const qc = useQueryClient()
  const s = progress.season
  const claim = useMutation({
    mutationFn: () => seasonsApi.claim(s.id),
    onSuccess: (r) => {
      void qc.invalidateQueries({ queryKey: ['seasons'] })
      void qc.invalidateQueries({ queryKey: ['progress'] })
      notify({ variant: 'success', title: t('seasons.claimed', { count: r.claimed.length }) })
    },
  })
  const last = s.tiers.length
  const pct = s.xpPerTier > 0 ? Math.min(100, (progress.xpIntoTier / s.xpPerTier) * 100) : 0
  return (
    <SystemWindow title={`${loc(s.name, i18n.language)}${ended ? ` — ${t('seasons.ended')}` : ''}`}>
      <div className="flex flex-col gap-3 text-sm">
        {loc(s.description, i18n.language) && <p className="text-slate-300">{loc(s.description, i18n.language)}</p>}
        <p className="text-xs text-slate-400">
          {new Date(s.startsAt).toLocaleDateString(i18n.language)} – {new Date(s.endsAt).toLocaleDateString(i18n.language)} · {t('seasons.free')}
          {ended && ` · ${t('seasons.claimUntil', { date: new Date(progress.claimUntil).toLocaleDateString(i18n.language) })}`}
        </p>
        <p>{t('seasons.tier', { tier: progress.tier, max: last, xp: progress.seasonXp.toLocaleString(i18n.language) })}
          {progress.repeats > 0 && ` · ${t('seasons.repeats', { count: progress.repeats })}`}</p>
        <div className="h-2 rounded-sm bg-slate-800"><div className="h-2 rounded-sm" style={{ width: `${pct}%`, background: s.color }} /></div>
        <ol className="flex gap-2 overflow-x-auto pb-2" aria-label={t('seasons.tiers')}>
          {s.tiers.map((tier) => {
            const key = `tier-${tier.tier}`
            const state = progress.claimed.includes(key) ? 'claimed' : progress.claimable.includes(key) ? 'ready' : tier.tier <= progress.tier ? 'ready' : 'locked'
            return (
              <li key={tier.tier} className={`min-w-28 shrink-0 rounded-sm border p-2 text-xs ${state === 'claimed' ? 'border-emerald-500/50 opacity-70' : state === 'ready' ? 'border-amber-400' : 'border-slate-700 opacity-60'}`}>
                <p className="font-bold">{t('seasons.tierShort', { tier: tier.tier })} <Glyph e={state === 'claimed' ? '✓' : state === 'locked' ? '🔒' : '🎁'} /></p>
                <RewardLine reward={tier.reward} />
              </li>
            )
          })}
        </ol>
        {s.repeatReward && <p className="text-xs text-slate-400">{t('seasons.repeat', { max: progress.maxRepeats })} <RewardLine reward={s.repeatReward} /></p>}
        <ErrorText error={claim.error} />
        <button type="button" className="system-button self-start" disabled={progress.claimable.length === 0 || claim.isPending} onClick={() => claim.mutate()}>
          {t('seasons.claim', { count: progress.claimable.length })}
        </button>
      </div>
    </SystemWindow>
  )
}

function EventCard({ event }: { event: SeasonEvent }) {
  const { t, i18n } = useTranslation()
  const [board, setBoard] = useState(false)
  const lb = useQuery({ queryKey: ['event-board', event.key], queryFn: () => seasonsApi.eventBoard(event.key), enabled: board })
  return (
    <section className="system-card text-sm" style={{ borderColor: event.color }}>
      <h2 className={h2}><Glyph e={event.icon} /> {loc(event.name, i18n.language)} <span className="text-xs text-slate-400">· {t(`seasons.eventStatus.${event.status}`)}</span></h2>
      {loc(event.description, i18n.language) && <p className="mb-2 text-slate-300">{loc(event.description, i18n.language)}</p>}
      <p className="text-xs text-slate-400">{new Date(event.startsAt).toLocaleString(i18n.language)} – {new Date(event.endsAt).toLocaleString(i18n.language)}
        {event.xpMultiplier > 1 && ` · XP ×${event.xpMultiplier}`}{event.participated && ` · ✓ ${t('seasons.participated')}`}</p>
      <ul className="mt-2 flex flex-col gap-2">
        {event.quests.map((q) => (
          <li key={q.key}>
            <p><Glyph e={q.icon} /> {loc(q.name, i18n.language)} — {Math.floor(q.progress)} / {q.target} {q.completed && '✓'}</p>
            <div className="h-1.5 rounded-sm bg-slate-800"><div className="h-1.5 rounded-sm bg-emerald-400" style={{ width: `${Math.min(100, (q.progress / Math.max(1, q.target)) * 100)}%` }} /></div>
            <RewardLine reward={q.reward} />
          </li>
        ))}
      </ul>
      <button type="button" className="system-button-ghost mt-2 px-2 py-1 text-xs" onClick={() => setBoard(!board)}>{t('seasons.leaderboard')}</button>
      {board && lb.data && (
        <ol className="mt-2 flex flex-col gap-1">
          {lb.data.rows.slice(0, 20).map((r) => <li key={r.user.id}><UserRow user={r.user}><span className="font-bold">#{r.rank}</span><span>{Math.round(r.value)} XP</span></UserRow></li>)}
          {lb.data.me && <li className="text-sky-200">{t('compete.board.me', { rank: lb.data.me.rank, value: Math.round(lb.data.me.value), total: lb.data.participants })}</li>}
        </ol>
      )}
    </section>
  )
}

function PrestigeCard({ prestige }: { prestige: Prestige }) {
  const { t, i18n } = useTranslation()
  const qc = useQueryClient()
  const go = useMutation({
    mutationFn: seasonsApi.prestige,
    onSuccess: () => { void qc.invalidateQueries({ queryKey: ['seasons'] }); void qc.invalidateQueries({ queryKey: ['progress'] }); notify({ variant: 'success', title: t('seasons.prestige.done') }) },
  })
  const p = prestige
  return (
    <SystemWindow title={`✦ ${t('seasons.prestige.title')}`}>
      <div className="flex flex-col gap-2 text-sm">
        <p className="text-lg">{t('seasons.prestige.current', { prestige: p.prestige, max: p.maxPrestige })}</p>
        <p className="text-slate-300">{t('seasons.prestige.help', { level: p.requiredLevel, bonus: Math.round(p.nextXpBonus * 100) })}</p>
        <p className="text-xs text-slate-400">{t('seasons.prestige.bonus', { bonus: Math.round(p.xpBonus * 100) })} · {t('seasons.prestige.lifetime', { xp: p.lifetimeXp.toLocaleString(i18n.language) })}</p>
        <span className="text-xs">{t('seasons.prestige.reward')}: <RewardLine reward={p.reward} /></span>
        <ErrorText error={go.error} />
        <button type="button" className="system-button self-start" disabled={!p.canPrestige || go.isPending}
          onClick={() => window.confirm(t('seasons.prestige.confirm')) && go.mutate()}>
          {p.canPrestige ? t('seasons.prestige.go') : t('seasons.prestige.needs', { level: p.requiredLevel, now: p.level })}
        </button>
        {p.history.length > 0 && (
          <ul className="text-xs text-slate-400">{p.history.map((h) => <li key={h.prestige}><Glyph e="✦" />{h.prestige} · {new Date(h.at).toLocaleDateString(i18n.language)} · {h.xp.toLocaleString(i18n.language)} XP</li>)}</ul>
        )}
      </div>
    </SystemWindow>
  )
}
