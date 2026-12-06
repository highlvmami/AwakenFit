import { useTranslation } from 'react-i18next'
import { Link, NavLink } from 'react-router-dom'
import { Avatar } from '../progress/components'
import { rankColor } from '../combat/logic'
import { loc } from '../training/types'
import { ago, effectivePresence, PRESENCE_DOT } from './logic'
import { useLive } from './realtime'
import type { Presence, UserCard } from './types'

export function PresenceDot({ userId, loaded }: { userId: string; loaded: Presence | null }) {
  const { t } = useTranslation()
  const live = useLive((s) => s.presence[userId])
  const p = effectivePresence(loaded, live)
  if (!p) return null
  return <span className={`inline-block h-2.5 w-2.5 shrink-0 rounded-full ${PRESENCE_DOT[p.status]}`} role="img" aria-label={t(`social.presence.${p.status}`)} />
}

export function PresenceText({ userId, loaded }: { userId: string; loaded: Presence | null }) {
  const { t } = useTranslation()
  const live = useLive((s) => s.presence[userId])
  const p = effectivePresence(loaded, live)
  if (!p) return null
  if (p.status !== 'Offline') return <span className={p.status === 'Training' ? 'text-amber-300' : 'text-emerald-300'}>{t(`social.presence.${p.status}`)}</span>
  if (!p.lastSeen) return <span className="text-slate-500">{t('social.presence.Offline')}</span>
  const [key, n] = ago(p.lastSeen)
  return <span className="text-slate-500">{t('social.lastSeen', { when: t(key, { count: n }) })}</span>
}

export function RankChip({ rank }: { rank: string }) {
  return <span className="rounded-sm border px-1 text-[10px] font-bold" style={{ borderColor: rankColor(rank), color: rankColor(rank) }}>{rank}</span>
}

/** One user in a list: avatar with presence, name, level, rank and title. Extra buttons go on the right. */
export function UserRow({ user, children, sub }: { user: UserCard; children?: React.ReactNode; sub?: React.ReactNode }) {
  const { t, i18n } = useTranslation()
  return (
    <div className="system-card flex items-center gap-3">
      <Link to={`/u/${encodeURIComponent(user.userName)}`} className="relative shrink-0">
        <Avatar userId={user.id} hasAvatar={user.hasAvatar} name={user.userName} size="h-11 w-11" />
        <span className="absolute -right-0.5 -bottom-0.5"><PresenceDot userId={user.id} loaded={user.presence} /></span>
      </Link>
      <div className="min-w-0 flex-1">
        <Link to={`/u/${encodeURIComponent(user.userName)}`} className="flex items-center gap-2 font-semibold text-sky-100 hover:underline">
          <span className="truncate">{user.userName}</span><RankChip rank={user.rank} />
        </Link>
        <p className="truncate text-xs text-slate-400">
          {t('social.levelShort', { level: user.level })}{user.title ? ` · ${loc(user.title, i18n.language)}` : ''}
          {' · '}<PresenceText userId={user.id} loaded={user.presence} />
        </p>
        {sub}
      </div>
      {children && <div className="flex shrink-0 flex-wrap justify-end gap-1">{children}</div>}
    </div>
  )
}

/** Tab strip shared by the social pages. */
export function SocialTabs() {
  const { t } = useTranslation()
  const tabs = [['/feed', 'social.tabs.feed'], ['/friends', 'social.tabs.friends'], ['/chat', 'social.tabs.chat'], ['/notifications', 'social.tabs.notifications']]
  return (
    <nav className="mb-4 flex gap-1 overflow-x-auto" aria-label={t('social.title')}>
      {tabs.map(([to, key]) => (
        <NavLink key={to} to={to} className={({ isActive }) => `px-3 py-1.5 text-sm whitespace-nowrap tracking-wider uppercase ${isActive ? 'border-b-2 border-sky-400 text-sky-200' : 'text-slate-400 hover:text-sky-200'}`}>
          {t(key)}
        </NavLink>
      ))}
    </nav>
  )
}
