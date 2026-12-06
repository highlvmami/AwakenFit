import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { WEB_VERSION, platform } from '../../app/config'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { useUpdateStore } from '../../update/updateStore'
import { useAuthStore } from '../auth/authStore'
import { Link } from 'react-router-dom'
import { MessageOfDay, useToday } from '../quests/QuestsPages'
import { EventAlert } from '../combat/EventAlert'

export function HomePage() {
  const { t } = useTranslation()
  const user = useAuthStore((s) => s.user)
  const nativeVersion = useUpdateStore((s) => s.nativeVersion)
  const [demo, setDemo] = useState(false)
  const today = useToday()
  const d = today.data
  const done = d ? d.daily.filter((q) => q.status === 'Completed').length : 0

  return (
    <div className="flex flex-col items-center gap-6 py-6">
      {d && (
        <div className="flex w-full max-w-xl flex-col gap-3">
          <MessageOfDay today={d} />
          <EventAlert />
          <Link to="/quests" className="system-card flex items-center justify-between gap-3 hover:border-sky-300">
            <span>
              <span className="block text-xs tracking-widest text-sky-300 uppercase">{t('quests.homeTitle')}</span>
              <span className="text-sm text-sky-100">{t('quests.homeSummary', { done, total: d.daily.length })}</span>
              {d.penalty && <span className="block text-sm text-red-300">⚠ {t('quests.penalty.title')}</span>}
              {d.bonus.available && <span className="block text-sm text-amber-200">🎁 {t('quests.bonus.open')}</span>}
            </span>
            <span className="text-2xl font-bold text-amber-200">🔥 {d.streak.current}</span>
          </Link>
        </div>
      )}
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
