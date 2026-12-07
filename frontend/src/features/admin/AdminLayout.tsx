import { useTranslation } from 'react-i18next'
import { NavLink, Outlet } from 'react-router-dom'
import { hasRole, useAuthStore } from '../auth/authStore'

/** G3 — admin panel shell. Moderators see the subset the API allows them. */
export function AdminLayout() {
  const { t } = useTranslation()
  const isAdmin = hasRole(useAuthStore((s) => s.user), 'Admin')
  const items = [
    { to: '/admin', label: t('admin.dashboard'), end: true, staff: true },
    { to: '/admin/users', label: t('admin.users'), staff: true },
    { to: '/admin/stats', label: t('admin.ops.stats.title'), staff: true },
    { to: '/admin/support', label: t('admin.ops.support.title'), staff: true },
    { to: '/admin/announcements', label: t('admin.ops.announcements.title') },
    { to: '/admin/bulk-grants', label: t('admin.ops.grants.title') },
    { to: '/admin/errors', label: t('admin.errors'), staff: true },
    { to: '/admin/reviews', label: t('admin.reviews'), staff: true },
    { to: '/admin/moderation', label: t('admin.moderation.title'), staff: true },
    { to: '/admin/sports', label: t('admin.sports') },
    { to: '/admin/exercises', label: t('admin.exercises') },
    { to: '/admin/templates', label: t('admin.templates') },
    { to: '/admin/rules', label: t('admin.rules') },
    { to: '/admin/balance', label: t('admin.balance') },
    { to: '/admin/content', label: t('admin.content.title') },
    { to: '/admin/motivation-balance', label: t('admin.motivationBalance.title') },
    { to: '/admin/interface', label: t('admin.interface.title') },
    { to: '/admin/character', label: t('admin.character.title') },
    { to: '/admin/economy', label: t('admin.economy.title') },
    { to: '/admin/combat', label: t('admin.combat.title') },
    { to: '/admin/social', label: t('admin.social.title') },
    { to: '/admin/competition', label: t('admin.stages.competition') },
    { to: '/admin/advanced-training', label: t('admin.stages.advanced') },
    { to: '/admin/seasons', label: t('admin.stages.seasons') },
    { to: '/admin/audit', label: t('admin.audit') },
    { to: '/admin/flags', label: t('admin.flags') },
    { to: '/admin/version', label: t('admin.version') },
    { to: '/admin/maintenance', label: t('admin.maintenance') },
    { to: '/admin/operations', label: t('admin.ops.operations') },
  ].filter((i) => i.staff || isAdmin)

  return (
    <div className="flex flex-col gap-4 md:flex-row">
      <nav aria-label={t('admin.title')} className="system-card flex shrink-0 flex-row flex-wrap gap-1 md:w-52 md:flex-col">
        <p className="mb-2 hidden text-xs tracking-[0.2em] text-sky-300 uppercase md:block">{t('admin.title')}</p>
        {items.map((i) => (
          <NavLink key={i.to} to={i.to} end={i.end}
            className={({ isActive }) => `rounded-sm px-3 py-1.5 text-sm ${isActive ? 'bg-sky-400/15 text-sky-200' : 'text-slate-300 hover:text-sky-200'}`}>
            {i.label}
          </NavLink>
        ))}
      </nav>
      <section className="min-w-0 flex-1"><Outlet /></section>
    </div>
  )
}
