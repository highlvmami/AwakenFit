import { Glyph } from '../system-ui/Glyph'
import { useTranslation } from 'react-i18next'
import { Link, NavLink } from 'react-router-dom'
import { isStaff, type User } from '../features/auth/authStore'
import { CharacterView } from '../features/character/CharacterView'
import { useCharacter, useQuality } from '../features/character/hooks'
import { useCombatOverview } from '../features/combat/hooks'
import { useInventory } from '../features/economy/hooks'
import { useUnreadNotifications } from '../features/notifications/hooks'
import { Bar } from '../features/progress/components'
import { CountUp, useProgress } from '../features/progress/hooks'
import { levelPercent } from '../features/progress/logic'
import { RankChip } from '../features/social/components'
import { useChatInfo } from '../features/social/hooks'
import { loc } from '../features/training/types'
import { APP_NAME } from './config'
import { LanguageSwitch } from './LanguageSwitch'

const compact = (n: number) => (n >= 10_000 ? `${(n / 1000).toFixed(1)}K` : String(n))

/** Desktop: the hunter (3D character, level, rank, wallet) and the grouped menu on the left. */
export function Sidebar({ user, onLogout }: { user: User | null; onLogout: () => void }) {
  const { t } = useTranslation()
  const chat = useChatInfo().data?.unread ?? 0
  const notes = useUnreadNotifications().data?.count ?? 0
  const groups: { title: string; items: { to: string; icon: string; label: string; end?: boolean; badge?: number }[] }[] = [
    { title: t('nav.groups.main'), items: [
      { to: '/', icon: '🏠', label: t('nav.home'), end: true },
      { to: '/quests', icon: '📜', label: t('nav.quests') },
      { to: '/train', icon: '🏋️', label: t('nav.train'), end: true },
      { to: '/train/plan', icon: '🗺️', label: t('nav.plan') },
      { to: '/history', icon: '🗓️', label: t('nav.history') },
      { to: '/library', icon: '📚', label: t('nav.library') },
    ] },
    { title: t('nav.groups.hunter'), items: [
      { to: '/profile', icon: '🧬', label: t('nav.profile') },
      { to: '/character', icon: '🧍', label: t('nav.character') },
      { to: '/combat', icon: '⚔️', label: t('nav.combat') },
      { to: '/inventory', icon: '🎒', label: t('nav.inventory') },
      { to: '/market', icon: '🏪', label: t('nav.market') },
      { to: '/collection', icon: '🗂', label: t('nav.collection') },
      { to: '/profile/measurements', icon: '📏', label: t('nav.measurements') },
    ] },
    { title: t('nav.groups.compete'), items: [
      { to: '/seasons', icon: '🌟', label: t('nav.seasons') },
      { to: '/guild', icon: '🛡️', label: t('nav.guild') },
      { to: '/leaderboards', icon: '🏆', label: t('nav.leaderboards') },
      { to: '/pvp', icon: '🥊', label: t('nav.pvp') },
      { to: '/challenges', icon: '🎯', label: t('nav.challenges') },
    ] },
    { title: t('nav.groups.social'), items: [
      { to: '/feed', icon: '📰', label: t('nav.feed') },
      { to: '/friends', icon: '🤝', label: t('nav.friends') },
      { to: '/chat', icon: '💬', label: t('nav.chat'), badge: chat },
      { to: '/notifications', icon: '🔔', label: t('nav.notifications'), badge: notes },
    ] },
    { title: t('nav.groups.settings'), items: [
      { to: '/settings/training', icon: '⚙️', label: t('nav.settings') },
      { to: '/settings/appearance', icon: '🎨', label: t('nav.appearance') },
      { to: '/settings/notifications', icon: '🔕', label: t('nav.notificationSettings') },
      { to: '/settings/privacy', icon: '🔒', label: t('nav.privacy') },
      { to: '/settings/account', icon: '👤', label: t('nav.account') },
      { to: '/settings/sessions', icon: '💻', label: t('nav.sessions') },
      { to: '/support', icon: '🛟', label: t('nav.support') },
      ...(isStaff(user) ? [{ to: '/admin', icon: '🛡️', label: t('nav.admin') }] : []),
    ] },
  ]
  return (
    <aside className="sticky top-0 hidden h-screen w-72 shrink-0 flex-col border-r border-sky-400/20 bg-slate-950/60 lg:flex">
      <Link to="/" lang="en" className="px-5 pt-5 pb-3 text-lg font-bold tracking-[0.35em] text-sky-200 uppercase drop-shadow-[0_0_8px_var(--glow)]">{APP_NAME}</Link>
      <div className="min-h-0 flex-1 overflow-y-auto px-3 pb-3">
        {!user?.mustChangePassword && <HunterCard userName={user?.userName ?? ''} />}
        <nav aria-label="main" className="mt-3 space-y-3">
          {groups.map((g) => (
            <div key={g.title}>
              <p className="px-2 pb-1 text-[10px] tracking-[0.25em] text-slate-500 uppercase">{g.title}</p>
              <ul>
                {g.items.map((i) => (
                  <li key={i.to}>
                    <NavLink to={i.to} end={i.end}
                      className={({ isActive }) => `flex items-center gap-3 rounded-sm px-2 py-1.5 text-sm transition ${isActive
                        ? 'bg-sky-400/15 text-sky-100 shadow-[inset_3px_0_0_var(--glow)]' : 'text-slate-300 hover:bg-slate-800/60 hover:text-sky-100'}`}>
                      <span aria-hidden className="w-5 text-center"><Glyph e={i.icon} /></span>
                      <span className="flex-1">{i.label}</span>
                      {!!i.badge && <span className="rounded-full bg-red-500 px-1.5 text-[10px] leading-4 font-bold text-white">{i.badge > 99 ? '99+' : i.badge}</span>}
                    </NavLink>
                  </li>
                ))}
              </ul>
            </div>
          ))}
        </nav>
      </div>
      <div className="flex items-center justify-between gap-2 border-t border-sky-400/20 px-4 py-3">
        <LanguageSwitch />
        <button type="button" className="system-button-ghost px-3 py-1 text-sm" onClick={onLogout}>{t('nav.logout')}</button>
      </div>
    </aside>
  )
}

/** The hunter at a glance: live 3D character with gear, name, rank, title, level bar and wallet. */
function HunterCard({ userName }: { userName: string }) {
  const { t, i18n } = useTranslation()
  const progress = useProgress().data
  const character = useCharacter().data
  const inv = useInventory().data
  const combat = useCombatOverview().data
  const quality = useQuality()
  return (
    <section className="system-card relative overflow-hidden p-0" aria-label={t('progress.title')}>
      <Link to="/character" className="block h-64 bg-[radial-gradient(circle_at_50%_70%,color-mix(in_srgb,var(--glow)_25%,transparent),transparent_70%)]" aria-label={t('nav.character')}>
        {character && (
          <CharacterView className="h-full w-full" appearance={character.appearance} parts={character.parts} visual={character.visual} quality={quality}
            gear={inv?.loadout.showGear ? inv.looks : null} companion={inv?.companion ?? null} camera="card" interactive={false} label={userName} />
        )}
      </Link>
      <div className="space-y-2 p-3">
        <Link to="/profile" className="flex items-center gap-2">
          <span className="truncate font-bold text-sky-100">{userName}</span>
          {combat && <RankChip rank={combat.rank} />}
        </Link>
        {combat?.titleName && <p className="-mt-1 truncate text-xs text-amber-200/90">{combat.titleIcon} {loc(combat.titleName, i18n.language)}</p>}
        {progress && <>
          <div className="flex items-baseline justify-between text-xs text-slate-400">
            <span>{t('progress.lvShort')} <b className="text-base text-sky-200"><CountUp value={progress.level} /></b></span>
            <span>{progress.isMaxLevel ? t('progress.maxLevel') : `${progress.xpIntoLevel} / ${progress.xpForNext} XP`}</span>
          </div>
          <Bar value={levelPercent(progress)} max={100} label={t('progress.xp')} height="h-1.5" />
          <div className="flex items-center justify-between text-xs">
            <Link to="/market" className="flex gap-2" aria-label={t('economy.openMarket')}>
              <span className="text-amber-200"><Glyph e="🪙" /> {compact(progress.gold ?? 0)}</span>
              <span className="text-cyan-200"><Glyph e="💎" /> {compact(progress.diamonds ?? 0)}</span>
            </Link>
            {progress.freePoints > 0 && <Link to="/profile" className="text-amber-300 hover:underline">+{progress.freePoints} {t('progress.pointsShort')}</Link>}
          </div>
        </>}
      </div>
    </section>
  )
}
