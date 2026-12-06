import { useQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { Link, Navigate, useParams } from 'react-router-dom'
import { LanguageSwitch } from '../../app/LanguageSwitch'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { AuthBrand } from '../auth/AuthBrand'
import { useAuthStore } from '../auth/authStore'
import { socialApi } from './socialApi'

export const INVITE_STORAGE_KEY = 'awakenfit.invite'

/** L7 — landing page of an invite link: who invited you, then on to registration with the code filled in. */
export function JoinPage() {
  const { t } = useTranslation()
  const { code = '' } = useParams()
  const signedIn = useAuthStore((s) => !!s.user)
  const q = useQuery({ queryKey: ['invite', code], queryFn: () => socialApi.lookupInvite(code), retry: false })
  if (signedIn) return <Navigate to={q.data ? `/u/${encodeURIComponent(q.data.userName)}` : '/friends'} replace />
  if (q.data) sessionStorage.setItem(INVITE_STORAGE_KEY, q.data.code)
  return (
    <div className="flex min-h-screen flex-col items-center justify-center gap-4 p-4">
      <div className="self-end"><LanguageSwitch /></div>
      <AuthBrand />
      <SystemWindow title={t('social.join.title')}>
        {q.isLoading && <p className="text-sm text-slate-400">{t('common.loading')}</p>}
        {q.data && <p className="text-sm">{t('social.join.body', { name: q.data.userName })}</p>}
        {q.error && <p role="alert" className="text-sm text-red-300">{t('errors.INVITE_INVALID')}</p>}
        <div className="mt-4 flex gap-2">
          <Link className="system-button" to={`/register${q.data ? `?invite=${q.data.code}` : ''}`}>{t('auth.submitRegister')}</Link>
          <Link className="system-button-ghost" to="/login">{t('auth.goLogin')}</Link>
        </div>
      </SystemWindow>
    </div>
  )
}
