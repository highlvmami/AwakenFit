import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { useNavigate } from 'react-router-dom'
import { api } from '../../lib/api'
import { notify } from '../../system-ui/notificationStore'
import { useAuthStore } from '../auth/authStore'
import { SkeletonList } from '../../system-ui/states'

interface Session {
  id: string
  deviceName: string
  platform: string
  approximateLocation: string | null
  createdAt: string
  lastSeenAt: string
  isCurrent: boolean
}

/** O2 — "Açık oturumlarım". */
export function SessionsPage() {
  const { t, i18n } = useTranslation()
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  const clear = useAuthStore((s) => s.clear)
  const sessions = useQuery({ queryKey: ['sessions'], queryFn: () => api<Session[]>('/api/sessions') })

  const revoke = useMutation({
    mutationFn: (id: string) => api<void>(`/api/sessions/${id}`, { method: 'DELETE' }),
    onSuccess: () => {
      notify({ title: t('sessions.revoked'), variant: 'success' })
      void queryClient.invalidateQueries({ queryKey: ['sessions'] })
    },
  })
  const revokeAll = useMutation({
    mutationFn: (includeCurrent: boolean) => api<{ revoked: number }>(`/api/sessions?includeCurrent=${includeCurrent}`, { method: 'DELETE' }),
    onSuccess: (_, includeCurrent) => {
      if (includeCurrent) {
        clear()
        navigate('/login', { replace: true })
        return
      }
      void queryClient.invalidateQueries({ queryKey: ['sessions'] })
    },
  })

  const fmt = (iso: string) => new Date(iso).toLocaleString(i18n.language)

  return (
    <section className="mx-auto max-w-2xl space-y-4">
      <h1 className="text-xl font-bold tracking-[0.2em] text-sky-200 uppercase">{t('sessions.title')}</h1>
      <p className="text-sm text-slate-400">{t('sessions.subtitle')}</p>

      {sessions.isLoading && <SkeletonList rows={2} />}
      <ul className="space-y-3">
        {sessions.data?.map((s) => (
          <li key={s.id} className="system-card flex flex-wrap items-center justify-between gap-3">
            <div>
              <p className="font-semibold text-slate-100">
                {s.deviceName}{' '}
                {s.isCurrent && <span className="ml-2 rounded-sm border border-emerald-400/60 px-1.5 text-xs text-emerald-300">{t('sessions.current')}</span>}
              </p>
              <p className="text-xs text-slate-400">{t('sessions.lastSeen', { time: fmt(s.lastSeenAt) })} · {t('sessions.started', { time: fmt(s.createdAt) })}</p>
              <p className="text-xs text-slate-500">{t('sessions.location', { location: s.approximateLocation ?? t('common.unknown') })}</p>
            </div>
            {!s.isCurrent && (
              <button type="button" className="system-button-danger px-3 py-1 text-xs" disabled={revoke.isPending} onClick={() => revoke.mutate(s.id)}>
                {t('sessions.revoke')}
              </button>
            )}
          </li>
        ))}
      </ul>

      <div className="flex flex-wrap gap-3">
        <button type="button" className="system-button-ghost" onClick={() => revokeAll.mutate(false)}>{t('sessions.revokeAll')}</button>
        <button type="button" className="system-button-danger" onClick={() => revokeAll.mutate(true)}>{t('sessions.revokeAllIncludingThis')}</button>
      </div>
    </section>
  )
}
