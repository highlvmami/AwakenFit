import { Glyph } from '../../system-ui/Glyph'
import { useQuery } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { ApiError, translateError } from '../../lib/apiError'
import { GoogleButton } from '../ops/google'
import { opsApi } from '../ops/opsApi'
import { useFeature } from '../flags/useFeatures'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { notify } from '../../system-ui/notificationStore'
import { LanguageSwitch } from '../../app/LanguageSwitch'
import { AuthBrand } from './AuthBrand'
import { authApi } from './authApi'
import { useAuthStore, type AuthResponse } from './authStore'

export function LoginPage() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const location = useLocation()
  const setSession = useAuthStore((s) => s.setSession)
  const googleEnabled = useFeature('auth.google')
  const [login, setLogin] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  const demo = useQuery({ queryKey: ['demo-available'], queryFn: opsApi.demoAvailable, staleTime: 60_000 })
  // G7 — a first Google sign-in needs the privacy notice accepted; the token is kept while the user reads it.
  const [pendingGoogle, setPendingGoogle] = useState<{ token: string; email: string } | null>(null)
  const [accepted, setAccepted] = useState(false)

  const signedIn = (auth: AuthResponse) => {
    setSession(auth)
    notify({ title: t('auth.welcomeTitle'), message: t('auth.welcomeBody', { name: auth.user.userName }), variant: 'success' })
    const from = (location.state as { from?: string } | null)?.from
    navigate(from && from !== '/login' ? from : '/', { replace: true })
  }

  const run = async (work: () => Promise<AuthResponse>) => {
    setBusy(true)
    setError(null)
    try {
      signedIn(await work())
    } catch (err) {
      setError(translateError(err))
    } finally {
      setBusy(false)
    }
  }

  const submit = (e: FormEvent) => {
    e.preventDefault()
    void run(() => authApi.login(login, password))
  }

  const google = async (token: string, acceptPrivacy = false) => {
    setBusy(true)
    setError(null)
    try {
      signedIn(await opsApi.googleLogin({ idToken: token, acceptPrivacy, language: document.documentElement.lang }))
    } catch (err) {
      if (err instanceof ApiError && err.code === 'PRIVACY_NOT_ACCEPTED') setPendingGoogle({ token, email: String(err.details?.email ?? '') })
      else setError(translateError(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="flex min-h-screen flex-col items-center justify-center gap-4 p-4">
      <div className="self-end"><LanguageSwitch /></div>
      <AuthBrand />
      <SystemWindow title={t('auth.loginTitle')}>
        <form onSubmit={submit} className="space-y-3" noValidate>
          <label className="block text-sm">
            <span className="mb-1 block text-slate-300">{t('auth.login')}</span>
            <input className="system-input" autoComplete="username" value={login} onChange={(e) => setLogin(e.target.value)} required />
          </label>
          <label className="block text-sm">
            <span className="mb-1 block text-slate-300">{t('auth.password')}</span>
            <input className="system-input" type="password" autoComplete="current-password" value={password}
              onChange={(e) => setPassword(e.target.value)} required />
          </label>
          {error && <p role="alert" className="text-sm text-red-300">{error}</p>}
          <button type="submit" className="system-button w-full" disabled={busy || !login || !password}>
            {busy ? t('common.loading') : t('auth.submitLogin')}
          </button>
          {googleEnabled && !pendingGoogle && <GoogleButton onToken={(token) => void google(token)} />}
          {pendingGoogle && (
            <div className="flex flex-col gap-2 rounded-sm border border-sky-500/40 p-3 text-sm">
              <p>{t('ops.google.newAccount', { email: pendingGoogle.email })}</p>
              <label className="flex items-start gap-2">
                <input type="checkbox" className="mt-1" checked={accepted} onChange={(e) => setAccepted(e.target.checked)} />
                <span>{t('auth.privacyAccept')}</span>
              </label>
              <details className="text-xs text-slate-300">
                <summary className="cursor-pointer text-sky-300">{t('auth.privacyLink')}</summary>
                <p className="mt-1">{t('auth.privacyText')}</p>
              </details>
              <button type="button" className="system-button" disabled={!accepted || busy} onClick={() => void google(pendingGoogle.token, true)}>
                {t('ops.google.create')}
              </button>
            </div>
          )}
          {demo.data?.enabled && (
            <button type="button" className="system-button-ghost w-full" disabled={busy} onClick={() => void run(opsApi.demoLogin)}>
              
              <Glyph e="🎮" /> {t('ops.demo.try')}
            </button>
          )}
        </form>
        <p className="pt-2 text-center text-sm text-slate-400">
          {t('auth.noAccount')} <Link className="text-sky-300 underline" to="/register">{t('auth.goRegister')}</Link>
        </p>
      </SystemWindow>
      <p className="max-w-md text-center text-xs text-slate-500">{t('auth.healthNote')}</p>
    </div>
  )
}
