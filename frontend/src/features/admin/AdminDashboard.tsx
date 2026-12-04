import { useQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { adminApi } from './adminApi'
import { ErrorText, PageTitle } from './shared'

export function AdminDashboard() {
  const { t } = useTranslation()
  const q = useQuery({ queryKey: ['admin', 'dashboard'], queryFn: adminApi.dashboard })
  const d = q.data
  const stats = d
    ? [
        [t('admin.stats.totalUsers'), d.totalUsers],
        [t('admin.stats.newUsers'), d.newUsersLast7Days],
        [t('admin.stats.activeSessions'), d.activeSessions],
        [t('admin.stats.errors24h'), d.errorsLast24Hours],
        [t('admin.stats.maintenance'), d.maintenanceEnabled ? t('common.yes') : t('common.no')],
        [t('admin.stats.webVersion'), d.webVersion],
        [t('admin.stats.nativeVersion'), d.latestNativeVersion],
      ]
    : []
  return (
    <div>
      <PageTitle>{t('admin.dashboard')}</PageTitle>
      <ErrorText error={q.error} />
      {q.isLoading && <p>{t('common.loading')}</p>}
      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        {stats.map(([label, value]) => (
          <div key={String(label)} className="system-card">
            <p className="text-xs tracking-wider text-slate-400 uppercase">{label}</p>
            <p className="mt-1 text-2xl font-bold text-sky-100">{value}</p>
          </div>
        ))}
      </div>
    </div>
  )
}
