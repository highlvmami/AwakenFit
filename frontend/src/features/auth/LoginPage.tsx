import { useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { translateError } from '../../lib/apiError'
import { useFeature } from '../flags/useFeatures'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { notify } from '../../system-ui/notificationStore'
import { LanguageSwitch } from '../../app/LanguageSwitch'
import { AuthBrand } from './AuthBrand'
import { authApi } from './authApi'
import { useAuthStore } from './authStore'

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

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    setBusy(true)
    setError(null)
    try {
      const auth = await authApi.login(login, password)
      setSession(auth)
      notify({ title: t('auth.welcomeTitle'), message: t('auth.welcomeBody', { name: auth.user.userName }), variant: 'success' })
      const from = (location.state as { from?: string } | null)?.from
      navigate(from && from !== '/login' ? from : '/', { replace: true })
    } catch (err) {
      setError(translateError(err))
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
          {googleEnabled && (
            <button type="button" className="system-button-ghost w-full" disabled title="G7">
              {t('auth.google')}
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
