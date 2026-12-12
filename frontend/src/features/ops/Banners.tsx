import { Glyph } from '../../system-ui/Glyph'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { endViewAs } from '../../lib/api'
import { ErrorText } from '../admin/shared'
import { useAuthStore } from '../auth/authStore'
import { opsApi } from './opsApi'

/**
 * Stage 13/14 strips shown above every page: "viewing as" (P2), the pending account deletion (G8), the one-time username
 * choice (G7) and announcement banners (P1).
 */
export function AccountBanners() {
  return (
    <div className="mb-3 flex flex-col gap-2 empty:hidden">
      <ViewAsBanner />
      <DeletionBanner />
      <UserNamePrompt />
      <AnnouncementBanners />
    </div>
  )
}

function ViewAsBanner() {
  const { t } = useTranslation()
  const status = useQuery({ queryKey: ['view-as'], queryFn: opsApi.viewAs, staleTime: 60_000 })
  if (!status.data?.active) return null
  const exit = () => {
    endViewAs()
    window.close()
    window.location.assign('/login')
  }
  return (
    <div role="status" className="flex flex-wrap items-center gap-2 rounded-sm border border-amber-400/60 bg-amber-500/15 px-3 py-2 text-sm text-amber-100">
      <span aria-hidden><Glyph e="👁" /></span>
      <span className="flex-1">
        {t('ops.viewAs.banner', { user: status.data.userName, viewer: status.data.viewerName,
          time: status.data.expiresAt ? new Date(status.data.expiresAt).toLocaleTimeString() : '' })}
      </span>
      <button type="button" className="system-button-ghost px-2 py-1 text-xs" onClick={exit}>{t('ops.viewAs.exit')}</button>
    </div>
  )
}

function DeletionBanner() {
  const { t } = useTranslation()
  const user = useAuthStore((s) => s.user)
  const cancel = useMutation({
    mutationFn: opsApi.cancelDeletion,
    onSuccess: () => { if (user) useAuthStore.getState().setUser({ ...user, deletionScheduledFor: null }) },
  })
  if (!user?.deletionScheduledFor) return null
  const days = Math.max(0, Math.ceil((new Date(user.deletionScheduledFor).getTime() - Date.now()) / 86_400_000))
  return (
    <div role="alert" className="flex flex-wrap items-center gap-2 rounded-sm border border-red-500/60 bg-red-500/15 px-3 py-2 text-sm text-red-100">
      <span aria-hidden><Glyph e="⏳" /></span>
      <span className="flex-1">{t('ops.deletion.banner', { days, date: new Date(user.deletionScheduledFor).toLocaleDateString() })}</span>
      <button type="button" className="system-button px-2 py-1 text-xs" disabled={cancel.isPending} onClick={() => cancel.mutate()}>{t('ops.deletion.cancel')}</button>
      <ErrorText error={cancel.error} />
    </div>
  )
}

function UserNamePrompt() {
  const { t } = useTranslation()
  const user = useAuthStore((s) => s.user)
  const [name, setName] = useState('')
  const save = useMutation({ mutationFn: () => opsApi.chooseUserName(name.trim()), onSuccess: (u) => useAuthStore.getState().setUser(u) })
  if (!user?.needsUserName) return null
  return (
    <form className="system-card flex flex-col gap-2 text-sm" onSubmit={(e) => { e.preventDefault(); save.mutate() }}>
      <p className="font-semibold text-sky-200">{t('ops.userName.title')}</p>
      <p className="text-slate-300">{t('ops.userName.body', { name: user.userName })}</p>
      <div className="flex gap-2">
        <input className="system-input flex-1" value={name} minLength={3} maxLength={20} pattern="[A-Za-z0-9_.]{3,20}" required
          aria-label={t('auth.userName')} placeholder={user.userName} onChange={(e) => setName(e.target.value)} />
        <button type="submit" className="system-button px-3" disabled={save.isPending}>{t('common.save')}</button>
      </div>
      <ErrorText error={save.error} />
    </form>
  )
}

function AnnouncementBanners() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const list = useQuery({ queryKey: ['announcements'], queryFn: opsApi.announcements, staleTime: 5 * 60_000 })
  const dismiss = useMutation({ mutationFn: opsApi.dismiss, onSuccess: () => qc.invalidateQueries({ queryKey: ['announcements'] }) })
  return (
    <>
      {(list.data ?? []).slice(0, 3).map((a) => (
        <article key={a.id} className="flex items-start gap-2 rounded-sm border border-sky-400/50 bg-sky-500/10 px-3 py-2 text-sm">
          <span aria-hidden><Glyph e="📣" /></span>
          <div className="min-w-0 flex-1">
            <p className="font-semibold text-sky-100">{a.title}</p>
            <p className="whitespace-pre-line text-slate-300">{a.body}</p>
            {a.link && <Link to={a.link} className="text-xs text-sky-300 underline">{t('ops.announcements.open')}</Link>}
          </div>
          <button type="button" aria-label={t('ops.announcements.dismiss')} className="text-slate-400 hover:text-sky-200" onClick={() => dismiss.mutate(a.id)}><Glyph e="✕" /></button>
        </article>
      ))}
    </>
  )
}
