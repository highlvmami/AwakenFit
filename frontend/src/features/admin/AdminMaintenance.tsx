import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { notify } from '../../system-ui/notificationStore'
import { adminApi } from './adminApi'
import { ErrorText, PageTitle } from './shared'

const toLocalInput = (iso: string | null) => {
  if (!iso) return ''
  const d = new Date(iso)
  return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16)
}

/** O5 — one-switch maintenance mode. */
export function AdminMaintenance() {
  const { t } = useTranslation()
  const queryClient = useQueryClient()
  const q = useQuery({ queryKey: ['admin', 'maintenance'], queryFn: adminApi.maintenance })
  const [enabled, setEnabled] = useState(false)
  const [message, setMessage] = useState('')
  const [eta, setEta] = useState('')
  useEffect(() => {
    if (!q.data) return
    setEnabled(q.data.enabled)
    setMessage(q.data.message ?? '')
    setEta(toLocalInput(q.data.estimatedEndAt))
  }, [q.data])

  const save = useMutation({
    mutationFn: () => adminApi.setMaintenance({ enabled, message: message || null, estimatedEndAt: eta ? new Date(eta).toISOString() : null }),
    onSuccess: () => {
      notify({ title: t('common.saved'), variant: enabled ? 'warning' : 'success' })
      void queryClient.invalidateQueries({ queryKey: ['admin'] })
    },
  })

  return (
    <div className="max-w-xl">
      <PageTitle>{t('admin.maintenance')}</PageTitle>
      <form className="system-card space-y-3" onSubmit={(e) => { e.preventDefault(); save.mutate() }}>
        <p className="text-xs text-slate-400">{t('admin.maintenanceForm.hint')}</p>
        <label className="flex items-center gap-2">
          <input type="checkbox" checked={enabled} onChange={(e) => setEnabled(e.target.checked)} /> {t('admin.maintenanceForm.enabled')}
        </label>
        <label className="block text-sm">{t('admin.maintenanceForm.message')}
          <input className="system-input" maxLength={500} value={message} onChange={(e) => setMessage(e.target.value)} />
        </label>
        <label className="block text-sm">{t('admin.maintenanceForm.eta')}
          <input className="system-input" type="datetime-local" value={eta} onChange={(e) => setEta(e.target.value)} />
        </label>
        <ErrorText error={q.error ?? save.error} />
        <button type="submit" className={enabled ? 'system-button-danger' : 'system-button'} disabled={save.isPending}>{t('common.save')}</button>
      </form>
    </div>
  )
}
