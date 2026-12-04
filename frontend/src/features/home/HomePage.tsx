import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { WEB_VERSION, platform } from '../../app/config'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { useUpdateStore } from '../../update/updateStore'
import { useAuthStore } from '../auth/authStore'

export function HomePage() {
  const { t } = useTranslation()
  const user = useAuthStore((s) => s.user)
  const nativeVersion = useUpdateStore((s) => s.nativeVersion)
  const [demo, setDemo] = useState(false)

  return (
    <div className="flex flex-col items-center gap-6 py-6">
      <SystemWindow title={t('home.title')}>
        <p className="text-center text-sky-100">{t('home.greeting', { name: user?.userName })}</p>
        <p className="text-center text-sm text-slate-400">{t('home.stage')}</p>
        <dl className="mt-3 grid grid-cols-2 gap-x-4 gap-y-1 text-sm">
          <dt className="text-slate-400">{t('home.webVersion')}</dt><dd>{WEB_VERSION}</dd>
          {nativeVersion && (<><dt className="text-slate-400">{t('home.nativeVersion')}</dt><dd>{nativeVersion}</dd></>)}
          <dt className="text-slate-400">{t('home.platform')}</dt><dd>{platform()}</dd>
          <dt className="text-slate-400">{t('home.role')}</dt><dd>{user?.roles.join(', ')}</dd>
        </dl>
        <div className="flex justify-center pt-3">
          <button type="button" className="system-button" onClick={() => setDemo(true)}>{t('home.testWindow')}</button>
        </div>
      </SystemWindow>

      {demo && (
        <SystemWindow modal variant="success" title={t('home.testWindowTitle')} onClose={() => setDemo(false)}
          actions={<button type="button" className="system-button" onClick={() => setDemo(false)}>{t('common.confirm')}</button>}>
          <p className="text-center">{t('home.testWindowBody')}</p>
        </SystemWindow>
      )}
    </div>
  )
}
