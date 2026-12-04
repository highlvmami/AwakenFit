import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { SystemWindow } from '../system-ui/SystemWindow'

export function NotFoundPage() {
  const { t } = useTranslation()
  return (
    <div className="flex min-h-[60vh] items-center justify-center p-4">
      <SystemWindow title={t('notFound.title')} variant="warning"
        actions={<Link to="/" className="system-button">{t('notFound.back')}</Link>}>
        <p className="text-center">{t('notFound.body')}</p>
      </SystemWindow>
    </div>
  )
}
