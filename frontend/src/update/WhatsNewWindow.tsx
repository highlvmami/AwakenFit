import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { WEB_VERSION } from '../app/config'
import { SystemWindow } from '../system-ui/SystemWindow'
import { useUpdateStore } from './updateStore'

const SEEN_KEY = 'af:lastSeenVersion'

/** Shown once on the first launch after an update (spec §3 "Yenilikler"). */
export function WhatsNewWindow() {
  const { t } = useTranslation()
  const info = useUpdateStore((s) => s.info)
  const [seen, setSeen] = useState(() => localStorage.getItem(SEEN_KEY))

  // First install: remember the version silently; there is nothing "new" to show yet.
  if (seen === null) {
    localStorage.setItem(SEEN_KEY, WEB_VERSION)
    return null
  }
  if (seen === WEB_VERSION || !info?.changelog) return null

  const close = () => {
    localStorage.setItem(SEEN_KEY, WEB_VERSION)
    setSeen(WEB_VERSION)
  }

  return (
    <SystemWindow modal title={t('update.whatsNewTitle')} variant="success" onClose={close}
      actions={<button type="button" className="system-button" onClick={close}>{t('common.close')}</button>}>
      <p className="text-center text-xs tracking-widest text-emerald-300 uppercase">{t('update.whatsNewVersion', { version: WEB_VERSION })}</p>
      <pre className="max-h-60 overflow-auto font-sans text-sm whitespace-pre-wrap">{info.changelog}</pre>
    </SystemWindow>
  )
}
