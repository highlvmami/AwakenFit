import { useQueryClient } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { NavLink, Outlet, useNavigate } from 'react-router-dom'
import { authApi } from '../features/auth/authApi'
import { isStaff, useAuthStore } from '../features/auth/authStore'
import { QuickAddFab, TrainingBackground } from '../features/training/QuickAdd'
import { APP_NAME } from './config'
import { LanguageSwitch } from './LanguageSwitch'

const linkClass = ({ isActive }: { isActive: boolean }) =>
  `px-3 py-1.5 text-sm tracking-wider uppercase transition ${isActive ? 'text-sky-200 border-b-2 border-sky-400' : 'text-slate-400 hover:text-sky-200'}`

export function AppLayout() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const { user, clear } = useAuthStore()

  const logout = async () => {
    try {
      await authApi.logout()
    } finally {
      clear()
      queryClient.clear()
      navigate('/login', { replace: true })
    }
  }

  return (
    <div className="mx-auto flex min-h-screen max-w-6xl flex-col">
      <header className="flex flex-wrap items-center justify-between gap-3 border-b border-sky-400/20 px-4 py-3">
        <span lang="en" className="text-lg font-bold tracking-[0.3em] text-sky-200 uppercase drop-shadow-[0_0_8px_#38bdf8]">{APP_NAME}</span>
        <nav className="-mx-1 flex max-w-full items-center gap-1 overflow-x-auto whitespace-nowrap md:flex-wrap" aria-label="main">
          <NavLink to="/" end className={linkClass}>{t('nav.home')}</NavLink>
          <NavLink to="/train" className={linkClass}>{t('nav.train')}</NavLink>
          <NavLink to="/history" className={linkClass}>{t('nav.history')}</NavLink>
          <NavLink to="/library" className={linkClass}>{t('nav.library')}</NavLink>
          <NavLink to="/settings/training" className={linkClass}>{t('nav.settings')}</NavLink>
          <NavLink to="/settings/sessions" className={linkClass}>{t('nav.sessions')}</NavLink>
          {isStaff(user) && <NavLink to="/admin" className={linkClass}>{t('nav.admin')}</NavLink>}
        </nav>
        <div className="flex items-center gap-3">
          <LanguageSwitch />
          <button type="button" className="system-button-ghost px-3 py-1 text-sm" onClick={logout}>{t('nav.logout')}</button>
        </div>
      </header>
      <main className="flex-1 p-4">
        <Outlet />
      </main>
      <QuickAddFab />
      <TrainingBackground />
    </div>
  )
}
