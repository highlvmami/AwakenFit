import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { NavLink, Outlet } from 'react-router-dom'
import { hasRole, useAuthStore } from '../auth/authStore'

/** G3 — admin panel shell. Moderators see the subset the API allows them. */
export function AdminLayout() {
  const { t } = useTranslation()
  const [q, setQ] = useState('')
  const isAdmin = hasRole(useAuthStore((s) => s.user), 'Admin')
  type Item = { to: string; label: string; end?: boolean; staff?: boolean }
  const groups: { key: string; items: Item[] }[] = [
    { key: 'overview', items: [
      { to: '/admin', label: t('admin.dashboard'), end: true, staff: true },
      { to: '/admin/stats', label: t('admin.ops.stats.title'), staff: true },
      { to: '/admin/errors', label: t('admin.errors'), staff: true },
      { to: '/admin/audit', label: t('admin.audit') },
    ] },
    { key: 'people', items: [
      { to: '/admin/users', label: t('admin.users'), staff: true },
      { to: '/admin/reviews', label: t('admin.reviews'), staff: true },
      { to: '/admin/moderation', label: t('admin.moderation.title'), staff: true },
      { to: '/admin/support', label: t('admin.ops.support.title'), staff: true },
      { to: '/admin/announcements', label: t('admin.ops.announcements.title') },
      { to: '/admin/bulk-grants', label: t('admin.ops.grants.title') },
    ] },
    { key: 'training', items: [
      { to: '/admin/sports', label: t('admin.sports') },
      { to: '/admin/exercises', label: t('admin.exercises') },
      { to: '/admin/templates', label: t('admin.templates') },
      { to: '/admin/rules', label: t('admin.rules') },
      { to: '/admin/advanced-training', label: t('admin.stages.advanced') },
    ] },
    { key: 'game', items: [
      { to: '/admin/balance', label: t('admin.balance') },
      { to: '/admin/content', label: t('admin.content.title') },
      { to: '/admin/motivation-balance', label: t('admin.motivationBalance.title') },
      { to: '/admin/economy', label: t('admin.economy.title') },
      { to: '/admin/combat', label: t('admin.combat.title') },
      { to: '/admin/character', label: t('admin.character.title') },
      { to: '/admin/seasons', label: t('admin.stages.seasons') },
      { to: '/admin/competition', label: t('admin.stages.competition') },
      { to: '/admin/social', label: t('admin.social.title') },
    ] },
    { key: 'system', items: [
      { to: '/admin/interface', label: t('admin.interface.title') },
      { to: '/admin/flags', label: t('admin.flags') },
      { to: '/admin/version', label: t('admin.version') },
      { to: '/admin/maintenance', label: t('admin.maintenance') },
      { to: '/admin/operations', label: t('admin.ops.operations') },
    ] },
  ]
  const visible = groups
    .map((g) => ({ ...g, items: g.items.filter((i) => (i.staff || isAdmin) && (!q || i.label.toLowerCase().includes(q.toLowerCase()))) }))
    .filter((g) => g.items.length > 0)

  return (
    <div className="flex flex-col gap-4 md:flex-row">
      <nav aria-label={t('admin.title')} className="system-card flex shrink-0 flex-col gap-3 md:sticky md:top-4 md:max-h-[calc(100vh-2rem)] md:w-56 md:self-start md:overflow-y-auto">
        <input type="search" value={q} onChange={(e) => setQ(e.target.value)} placeholder={t('admin.nav.search')} aria-label={t('admin.nav.search')} className="system-input" />
        {visible.map((g) => (
          <div key={g.key} className="flex flex-col gap-0.5">
            <p className="px-3 text-[10px] tracking-[0.2em] text-slate-500 uppercase">{t(`admin.nav.${g.key}`)}</p>
            {g.items.map((i) => (
              <NavLink key={i.to} to={i.to} end={i.end}
                className={({ isActive }) => `rounded-sm border-l-2 px-3 py-1.5 text-sm ${isActive ? 'border-sky-400 bg-sky-400/15 text-sky-100' : 'border-transparent text-slate-300 hover:bg-slate-800/60 hover:text-sky-200'}`}>
                {i.label}
              </NavLink>
            ))}
          </div>
        ))}
        {visible.length === 0 && <p className="px-3 text-xs text-slate-500">{t('admin.nav.none')}</p>}
      </nav>
      <section className="min-w-0 flex-1"><Outlet /></section>
    </div>
  )
}
