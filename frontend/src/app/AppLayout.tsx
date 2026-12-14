import { useQueryClient } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { NavLink, Outlet, useNavigate } from 'react-router-dom'
import { authApi } from '../features/auth/authApi'
import { refreshSession } from '../lib/api'
import { isStaff, useAuthStore } from '../features/auth/authStore'
import { QuickAddFab, TrainingBackground } from '../features/training/QuickAdd'
import { LevelBadge } from '../features/progress/components'
import { LevelUpCinematic } from '../features/progress/LevelUp'
import { Intro } from '../design/Intro'
import { ChangePasswordForm } from '../features/progress/ProfileSubPages'
import { SystemWindow } from '../system-ui/SystemWindow'
import { APP_NAME } from './config'
import { OnboardingGate } from '../features/ui/Onboarding'
import { PullToRefresh } from '../system-ui/gestures'
import { LanguageSwitch } from './LanguageSwitch'
import { Sidebar } from './Sidebar'
import { WalletBadge } from '../features/economy/components'
import { SocialBadges, SocialRuntime } from '../features/social/SocialRuntime'
import { ShareCardHost } from '../features/social/ShareCard'
import { AccountBanners } from '../features/ops/Banners'
import { useWidgetSync } from '../features/widget/widget'

const linkClass = ({ isActive }: { isActive: boolean }) =>
  `px-3 py-1.5 text-sm tracking-wider uppercase transition ${isActive ? 'text-sky-200 border-b-2 border-sky-400' : 'text-slate-400 hover:text-sky-200'}`

export function AppLayout() {
  useWidgetSync()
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
    <div className="flex min-h-screen">
      <Intro />
      <a href="#main" className="skip-link system-button">{t('a11y.skipToContent')}</a>
      <Sidebar user={user} onLogout={logout} />
      <div className="mx-auto flex min-w-0 max-w-6xl flex-1 flex-col">
      <header className="flex flex-wrap items-center justify-between gap-3 border-b border-sky-400/20 px-4 py-3 lg:hidden">
        <span lang="en" className="text-lg font-bold tracking-[0.3em] text-sky-200 uppercase drop-shadow-[0_0_8px_var(--glow)]">{APP_NAME}</span>
        <nav className="-mx-1 flex max-w-full items-center gap-1 overflow-x-auto whitespace-nowrap md:flex-wrap" aria-label="main">
          <NavLink to="/" end className={linkClass}>{t('nav.home')}</NavLink>
          <NavLink to="/profile" className={linkClass}>{t('nav.profile')}</NavLink>
          <NavLink to="/character" className={linkClass}>{t('nav.character')}</NavLink>
          <NavLink to="/quests" className={linkClass}>{t('nav.quests')}</NavLink>
          <NavLink to="/combat" className={linkClass}>{t('nav.combat')}</NavLink>
          <NavLink to="/feed" className={linkClass}>{t('nav.social')}</NavLink>
          <NavLink to="/friends" className={linkClass}>{t('nav.friends')}</NavLink>
          <NavLink to="/inventory" className={linkClass}>{t('nav.inventory')}</NavLink>
          <NavLink to="/market" className={linkClass}>{t('nav.market')}</NavLink>
          <NavLink to="/collection" className={linkClass}>{t('nav.collection')}</NavLink>
          <NavLink to="/train" className={linkClass}>{t('nav.train')}</NavLink>
          <NavLink to="/history" className={linkClass}>{t('nav.history')}</NavLink>
          <NavLink to="/library" className={linkClass}>{t('nav.library')}</NavLink>
          <NavLink to="/settings/training" className={linkClass}>{t('nav.settings')}</NavLink>
          <NavLink to="/settings/appearance" className={linkClass}>{t('nav.appearance')}</NavLink>
          <NavLink to="/settings/account" className={linkClass}>{t('nav.account')}</NavLink>
          <NavLink to="/settings/privacy" className={linkClass}>{t('nav.privacy')}</NavLink>
          <NavLink to="/settings/notifications" className={linkClass}>{t('nav.notificationSettings')}</NavLink>
          <NavLink to="/settings/sessions" className={linkClass}>{t('nav.sessions')}</NavLink>
          {isStaff(user) && <NavLink to="/admin" className={linkClass}>{t('nav.admin')}</NavLink>}
        </nav>
        <div className="flex w-full flex-wrap items-center justify-between gap-2 sm:w-auto sm:flex-nowrap sm:gap-3">
          {!user?.mustChangePassword && <><SocialBadges /><WalletBadge /><LevelBadge /></>}
          <LanguageSwitch />
          <button type="button" className="system-button-ghost px-3 py-1 text-sm" onClick={logout}>{t('nav.logout')}</button>
        </div>
      </header>
      <main id="main" tabIndex={-1} className="flex-1 p-4 focus:outline-none lg:p-6">
        {user?.mustChangePassword ? <PasswordRequired /> : <PullToRefresh><AccountBanners /><Outlet /></PullToRefresh>}
      </main>
      </div>
      {!user?.mustChangePassword && <>
        <QuickAddFab />
        <TrainingBackground />
        <LevelUpCinematic />
        <OnboardingGate />
        <SocialRuntime />
        <ShareCardHost />
      </>}
    </div>
  )
}

/** Spec §2 — after an admin issued a temporary password, nothing else works until a new one is set. */
function PasswordRequired() {
  const { t } = useTranslation()
  const setUser = useAuthStore((s) => s.setUser)
  const done = async () => {
    // The old access token still says "must change": refresh it, then reload the user.
    try {
      await refreshSession()
      setUser(await authApi.me())
    } catch {
      window.location.assign('/login')
    }
  }
  return (
    <div className="flex justify-center py-8">
      <SystemWindow title={t('account.password.requiredTitle')} variant="warning">
        <p className="mb-3 text-sm">{t('account.password.requiredBody')}</p>
        <ChangePasswordForm onDone={() => void done()} />
      </SystemWindow>
    </div>
  )
}
