import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { EmptyArt } from '../design/EmptyArt'
import { SystemWindow } from '../system-ui/SystemWindow'

export function NotFoundPage() {
  const { t } = useTranslation()
  return (
    <div className="flex min-h-[60vh] items-center justify-center p-4">
      <SystemWindow title={t('notFound.title')} variant="warning"
        actions={<Link to="/" className="system-button">{t('notFound.back')}</Link>}>
        <div className="flex justify-center"><EmptyArt variant="lost" size={110} /></div>
        <p className="text-center">{t('notFound.body')}</p>
      </SystemWindow>
    </div>
  )
}
