import { Glyph } from '../../system-ui/Glyph'
import { RankEmblem } from '../../design/RankEmblem'
import { useQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { WEB_VERSION } from '../../app/config'
import { SkeletonList } from '../../system-ui/states'
import { useAuthStore } from '../auth/authStore'
import { EventAlert } from '../combat/EventAlert'
import { useCombatOverview } from '../combat/hooks'
import { rankColor } from '../combat/logic'
import { notificationsApi } from '../notifications/notificationsApi'
import { TYPE_ICONS } from '../notifications/NotificationsPage'
import { Bar } from '../progress/components'
import { useProgress } from '../progress/hooks'
import { MessageOfDay, useToday } from '../quests/QuestsPages'
import type { Quest } from '../quests/types'
import { useFeedText } from '../social/FeedPage'
import { useFeed } from '../social/hooks'
import { NOTIFICATIONS_KEY } from '../social/realtime'
import { loc } from '../training/types'

/** The hunter's dashboard: today's quests, streak, rank, the weekly boss, friends' activity and the latest notifications. */
export function HomePage() {
  const { t } = useTranslation()
  const user = useAuthStore((s) => s.user)
  const today = useToday().data
  const progress = useProgress().data
  const combat = useCombatOverview().data
  const done = today ? today.daily.filter((q) => q.status === 'Completed').length : 0
  const hour = new Date().getHours()
  const greet = hour < 6 ? 'night' : hour < 12 ? 'morning' : hour < 18 ? 'day' : 'evening'

  return (
    <div className="mx-auto max-w-6xl space-y-4">
      <header className="flex flex-wrap items-end justify-between gap-2">
        <div>
          <p className="text-xs tracking-[0.3em] text-sky-300 uppercase">[{t('home.system')}]</p>
          <h1 className="text-2xl font-bold text-sky-100">{t(`home.greet.${greet}`, { name: user?.userName })}</h1>
        </div>
        <Link to="/train" className="system-button px-5 py-2"><Glyph e="🏋" /> {t('home.startWorkout')}</Link>
      </header>

      {today && <MessageOfDay today={today} />}
      <EventAlert />

      <section className="grid grid-cols-2 gap-3 lg:grid-cols-4" aria-label={t('home.summary')}>
        <Tile label={t('home.tiles.streak')} value={today ? `${today.streak.current}` : '—'}
          sub={today ? (today.streak.trainedToday ? t('home.tiles.trainedToday') : t('home.tiles.notYet')) : ''} to="/quests" warn={!!today && !today.streak.trainedToday && today.streak.current > 0} />
        <Tile label={t('home.tiles.xpToday')} value={progress ? `${progress.xpToday}` : '—'} sub={progress ? `/ ${progress.dailyXpCap} XP` : ''} to="/history"
          bar={progress ? [progress.xpToday, progress.dailyXpCap] : undefined} />
        <Tile label={t('home.tiles.rank')} value={combat ? combat.rank : '—'} rank={combat?.rank} color={combat ? rankColor(combat.rank) : undefined}
          sub={combat?.nextRank ? t('home.tiles.nextRank', { rank: combat.nextRank }) : ''} to="/combat" />
        <Tile label={t('home.tiles.quests')} value={today ? `${done} / ${today.daily.length}` : '—'} sub={today?.bonus.available ? t('quests.bonus.open') : ''} to="/quests"
          bar={today ? [done, today.daily.length] : undefined} />
      </section>

      <div className="grid grid-cols-[minmax(0,1fr)] gap-4 lg:grid-cols-3">
        <section className="system-card space-y-3 lg:col-span-2" aria-label={t('quests.homeTitle')}>
          <div className="flex items-center justify-between">
            <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('quests.homeTitle')}</h2>
            <Link to="/quests" className="text-xs text-sky-300 hover:underline">{t('home.all')} →</Link>
          </div>
          {!today && <SkeletonList rows={3} card={false} />}
          {today?.penalty && <QuestRow q={today.penalty} danger={today.penalty.status !== 'Completed'} />}
          {today?.daily.map((q) => <QuestRow key={q.id} q={q} />)}
          {today && today.weekly.length > 0 && <>
            <h3 className="pt-1 text-xs tracking-widest text-slate-500 uppercase">{t('home.weekly')}</h3>
            {today.weekly.slice(0, 2).map((q) => <QuestRow key={q.id} q={q} />)}
          </>}
        </section>

        <div className="space-y-4">
          <BossCard />
          <section className="system-card grid grid-cols-2 gap-2" aria-label={t('home.shortcuts')}>
            {[['/combat', '⚔️', 'nav.combat'], ['/character', '🧍', 'nav.character'], ['/inventory', '🎒', 'nav.inventory'], ['/market', '🏪', 'nav.market'], ['/train/plan', '🗺️', 'nav.plan'], ['/quests/report', '📊', 'quests.tabs.report']].map(([to, icon, key]) => (
              <Link key={to} to={to} className="flex flex-col items-center gap-1 rounded-sm border border-slate-700/70 py-3 text-sm text-slate-200 hover:border-sky-400/60 hover:text-sky-100">
                <span className="text-xl text-sky-300" aria-hidden><Glyph e={icon} /></span>{t(key)}
              </Link>
            ))}
          </section>
        </div>
      </div>

      <div className="grid grid-cols-[minmax(0,1fr)] gap-4 lg:grid-cols-2">
        <FriendsActivity />
        <LatestNotifications />
      </div>
      <p className="text-center text-[11px] text-slate-600">v{WEB_VERSION}</p>
    </div>
  )
}

function Tile({ label, value, sub, to, bar, color, warn, rank }: { rank?: string; label: string; value: string; sub?: string; to: string; bar?: [number, number]; color?: string; warn?: boolean }) {
  return (
    <Link to={to} className={`system-card space-y-1 hover:border-sky-300 ${warn ? 'border-amber-400/60' : ''}`}>
      <p className="text-[11px] tracking-widest text-slate-400 uppercase">{label}</p>
      {rank ? <RankEmblem rank={rank} size={44} /> : <p className="text-2xl font-bold text-sky-100" style={color ? { color, textShadow: `0 0 10px ${color}88` } : undefined}>{value}</p>}
      {bar && <Bar value={bar[0]} max={Math.max(1, bar[1])} label={label} height="h-1.5" />}
      {sub && <p className={`text-xs ${warn ? 'text-amber-300' : 'text-slate-400'}`}>{sub}</p>}
    </Link>
  )
}

function QuestRow({ q, danger }: { q: Quest; danger?: boolean }) {
  const { i18n } = useTranslation()
  const doneQ = q.status === 'Completed'
  const pct = Math.min(q.progress, q.target)
  return (
    <div className={`flex items-center gap-3 rounded-sm border px-3 py-2 ${danger ? 'border-red-500/50 bg-red-500/5' : doneQ ? 'border-emerald-500/40 bg-emerald-500/5' : 'border-slate-700/70'}`}>
      <span className="text-xl" aria-hidden><Glyph e={q.icon} /></span>
      <div className="min-w-0 flex-1 space-y-1">
        <p className={`truncate text-sm ${doneQ ? 'text-emerald-200 line-through decoration-emerald-400/50' : danger ? 'text-red-200' : 'text-slate-100'}`}>{loc(q.name, i18n.language)}</p>
        <Bar value={pct} max={Math.max(1, q.target)} label={loc(q.name, i18n.language)} height="h-1" color={danger ? 'red' : 'sky'} />
      </div>
      <span className="shrink-0 text-xs text-slate-400">{doneQ ? '✓' : `${Math.round(q.progress * 10) / 10} / ${q.target}`}</span>
    </div>
  )
}

function BossCard() {
  const { t, i18n } = useTranslation()
  const combat = useCombatOverview().data
  const b = combat?.boss
  if (!b) return null
  return (
    <Link to="/combat" className="system-card block space-y-2 hover:border-red-400/60" style={{ borderColor: `${rankColor(b.rank)}66` }}>
      <p className="text-[11px] tracking-widest text-red-300 uppercase">{t('home.boss')}</p>
      <div className="flex items-center gap-3">
        <span className="text-4xl drop-shadow-[0_0_10px_#ef4444aa]" aria-hidden><Glyph e={b.icon} /></span>
        <div className="min-w-0">
          <p className="truncate font-semibold text-slate-100">{loc(b.name, i18n.language)}</p>
          <p className="text-xs text-slate-400">
            {b.wonThisWeek ? <span className="text-emerald-300">{t('home.bossWon')}</span>
              : t('home.bossChance', { chance: Math.round(b.winChance), ends: new Date(b.weekEnds).toLocaleDateString(i18n.language, { weekday: 'long' }) })}
          </p>
        </div>
      </div>
    </Link>
  )
}

function FriendsActivity() {
  const { t } = useTranslation()
  const feed = useFeed()
  const text = useFeedText()
  const items = (feed.data?.pages[0]?.items ?? []).slice(0, 5)
  return (
    <section className="system-card space-y-2" aria-label={t('home.friends')}>
      <div className="flex items-center justify-between">
        <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('home.friends')}</h2>
        <Link to="/feed" className="text-xs text-sky-300 hover:underline">{t('home.all')} →</Link>
      </div>
      {feed.isLoading && <SkeletonList rows={3} card={false} />}
      {!feed.isLoading && items.length === 0 && <p className="py-3 text-sm text-slate-500">{t('social.feed.emptyBody')} <Link to="/friends" className="text-sky-300 underline">{t('social.tabs.friends')}</Link></p>}
      <ul className="divide-y divide-slate-800">
        {items.map((i) => {
          const x = text(i)
          return (
            <li key={i.id} className="flex items-center gap-2 py-2 text-sm">
              <span aria-hidden><Glyph e={x.icon} /></span>
              <span className="min-w-0 flex-1 truncate"><Link to={`/u/${encodeURIComponent(i.user.userName)}`} className="font-semibold text-sky-200 hover:underline">{i.user.userName}</Link> <span className="text-slate-300">{x.text}</span></span>
            </li>
          )
        })}
      </ul>
    </section>
  )
}

function LatestNotifications() {
  const { t, i18n } = useTranslation()
  const q = useQuery({ queryKey: [...NOTIFICATIONS_KEY, 'list', 'home'], queryFn: () => notificationsApi.list(1) })
  const items = (q.data?.items ?? []).slice(0, 5)
  return (
    <section className="system-card space-y-2" aria-label={t('social.tabs.notifications')}>
      <div className="flex items-center justify-between">
        <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('social.tabs.notifications')}</h2>
        <Link to="/notifications" className="text-xs text-sky-300 hover:underline">{t('home.all')} →</Link>
      </div>
      {q.isLoading && <SkeletonList rows={3} card={false} />}
      {!q.isLoading && items.length === 0 && <p className="py-3 text-sm text-slate-500">{t('notifications.empty')}</p>}
      <ul className="divide-y divide-slate-800">
        {items.map((n) => (
          <li key={n.id} className={`flex items-start gap-2 py-2 text-sm ${n.read ? 'opacity-70' : ''}`}>
            <span aria-hidden><Glyph e={TYPE_ICONS[n.type] ?? '📢'} /></span>
            <Link to={n.link ?? '/notifications'} className="min-w-0 flex-1">
              <span className="block truncate font-semibold text-slate-100">{n.title}</span>
              <span className="block truncate text-xs text-slate-400">{n.body}</span>
            </Link>
            <span className="shrink-0 text-[10px] text-slate-500">{new Date(n.createdAt).toLocaleDateString(i18n.language)}</span>
          </li>
        ))}
      </ul>
    </section>
  )
}
