import { useTranslation } from 'react-i18next'
import { SystemWindow } from '../system-ui/SystemWindow'
import { useMaintenanceStore } from './maintenanceStore'

/** O5 — "[Sistem Bakımda]" screen with the estimated end time. */
export function MaintenanceScreen({ onRetry }: { onRetry: () => void }) {
  const { t, i18n } = useTranslation()
  const { message, estimatedEndAt } = useMaintenanceStore()
  return (
    <div className="flex min-h-screen items-center justify-center p-4">
      <SystemWindow title={t('maintenance.title')} variant="warning"
        actions={<button type="button" className="system-button" onClick={onRetry}>{t('maintenance.check')}</button>}>
        <p className="text-center">{message || t('maintenance.body')}</p>
        {estimatedEndAt && (
          <p className="text-center text-sm text-amber-200">
            {t('maintenance.eta', { time: new Date(estimatedEndAt).toLocaleString(i18n.language) })}
          </p>
        )}
      </SystemWindow>
    </div>
  )
}
