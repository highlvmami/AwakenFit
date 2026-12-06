import { useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { INVITE_STORAGE_KEY } from '../social/JoinPage'
import { LanguageSwitch } from '../../app/LanguageSwitch'
import { translateError } from '../../lib/apiError'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { notify } from '../../system-ui/notificationStore'
import { AuthBrand } from './AuthBrand'
import { authApi } from './authApi'
import { useAuthStore } from './authStore'

export function RegisterPage() {
  const { t, i18n } = useTranslation()
  const navigate = useNavigate()
  const setSession = useAuthStore((s) => s.setSession)
  const [params] = useSearchParams()
  const [form, setForm] = useState({ email: '', userName: '', password: '', inviteCode: params.get('invite') ?? sessionStorage.getItem(INVITE_STORAGE_KEY) ?? '' })
  const [accept, setAccept] = useState(false)
  const [showPrivacy, setShowPrivacy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  const update = (k: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement>) => setForm({ ...form, [k]: e.target.value })

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    setBusy(true)
    setError(null)
    try {
      const auth = await authApi.register({ ...form, inviteCode: form.inviteCode.trim() || null, acceptPrivacy: accept, language: i18n.language })
      sessionStorage.removeItem(INVITE_STORAGE_KEY)
      setSession(auth)
      notify({ title: t('auth.welcomeTitle'), message: t('auth.welcomeBody', { name: auth.user.userName }), variant: 'success' })
      navigate('/', { replace: true })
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
      <SystemWindow title={t('auth.registerTitle')}>
        <form onSubmit={submit} className="space-y-3" noValidate>
          <label className="block text-sm">
            <span className="mb-1 block text-slate-300">{t('auth.email')}</span>
            <input className="system-input" type="email" autoComplete="email" value={form.email} onChange={update('email')} required />
          </label>
          <label className="block text-sm">
            <span className="mb-1 block text-slate-300">{t('auth.userName')}</span>
            <input className="system-input" autoComplete="username" value={form.userName} onChange={update('userName')}
              pattern="[A-Za-z0-9_.]{3,20}" aria-describedby="username-hint" required />
            <span id="username-hint" className="text-xs text-slate-500">{t('auth.userNameHint')}</span>
          </label>
          <label className="block text-sm">
            <span className="mb-1 block text-slate-300">{t('auth.password')}</span>
            <input className="system-input" type="password" autoComplete="new-password" value={form.password}
              onChange={update('password')} aria-describedby="password-hint" required />
            <span id="password-hint" className="text-xs text-slate-500">{t('auth.passwordHint')}</span>
          </label>
          <label className="block text-sm">
            <span className="mb-1 block text-slate-300">{t('auth.inviteCode')}</span>
            <input className="system-input font-mono uppercase" autoComplete="off" maxLength={12} value={form.inviteCode} onChange={update('inviteCode')} />
            <span className="text-xs text-slate-500">{t('auth.inviteHint')}</span>
          </label>
          <label className="flex items-start gap-2 text-sm text-slate-300">
            <input type="checkbox" className="mt-1" checked={accept} onChange={(e) => setAccept(e.target.checked)} />
            <span>
              {t('auth.privacyAccept')}{' '}
              <button type="button" className="text-sky-300 underline" onClick={() => setShowPrivacy((v) => !v)}>
                {t('auth.privacyLink')}
              </button>
            </span>
          </label>
          {showPrivacy && <p className="rounded-sm border border-slate-600/50 bg-slate-900/60 p-3 text-xs text-slate-300">{t('auth.privacyText')}</p>}
          <p className="text-xs text-slate-500">{t('auth.healthNote')}</p>
          <p className="text-xs text-slate-500">{t('social.chat.notice')}</p>
          {error && <p role="alert" className="text-sm text-red-300">{error}</p>}
          <button type="submit" className="system-button w-full" disabled={busy || !accept || !form.email || !form.userName || !form.password}>
            {busy ? t('common.loading') : t('auth.submitRegister')}
          </button>
        </form>
        <p className="pt-2 text-center text-sm text-slate-400">
          {t('auth.haveAccount')} <Link className="text-sky-300 underline" to="/login">{t('auth.goLogin')}</Link>
        </p>
      </SystemWindow>
    </div>
  )
}
