import { useQuery } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { isNative } from '../../app/config'
import { opsApi } from './opsApi'

interface GoogleId {
  accounts: {
    id: {
      initialize: (o: { client_id: string; callback: (r: { credential: string }) => void; ux_mode?: string }) => void
      renderButton: (el: HTMLElement, o: Record<string, unknown>) => void
    }
  }
}

declare global {
  interface Window { google?: GoogleId }
}

let loading: Promise<void> | null = null

/** Loads Google Identity Services once. */
function loadGis(): Promise<void> {
  if (window.google?.accounts?.id) return Promise.resolve()
  loading ??= new Promise<void>((resolve, reject) => {
    const s = document.createElement('script')
    s.src = 'https://accounts.google.com/gsi/client'
    s.async = true
    s.onload = () => resolve()
    s.onerror = () => { loading = null; reject(new Error('gis')) }
    document.head.appendChild(s)
  })
  return loading
}

/**
 * G7 — the official "Sign in with Google" button. It hands back a Google ID token, which the API verifies.
 * Inside the Android app (WebView) Google does not allow this button, so a hint is shown instead.
 */
export function GoogleButton({ onToken, text = 'signin_with' }: { onToken: (idToken: string) => void; text?: 'signin_with' | 'continue_with' }) {
  const { t, i18n } = useTranslation()
  const ref = useRef<HTMLDivElement>(null)
  const callback = useRef(onToken)
  useEffect(() => { callback.current = onToken })
  const [failed, setFailed] = useState(false)
  const config = useQuery({ queryKey: ['google-config'], queryFn: opsApi.googleConfig, staleTime: Infinity })
  const clientId = config.data?.clientId

  useEffect(() => {
    if (!clientId || isNative() || !ref.current) return
    let cancelled = false
    loadGis().then(() => {
      if (cancelled || !ref.current || !window.google) return
      window.google.accounts.id.initialize({ client_id: clientId, callback: (r) => callback.current(r.credential) })
      window.google.accounts.id.renderButton(ref.current, { theme: 'filled_black', size: 'large', text, width: 320, locale: i18n.language })
    }).catch(() => setFailed(true))
    return () => { cancelled = true }
  }, [clientId, text, i18n.language])

  if (config.isLoading) return null
  if (!clientId) return <p className="text-center text-xs text-slate-500">{t('google.notConfigured')}</p>
  if (isNative()) return <p className="text-center text-xs text-slate-500">{t('google.useBrowser')}</p>
  if (failed) return <p className="text-center text-xs text-red-300">{t('google.loadFailed')}</p>
  return <div ref={ref} className="flex justify-center" />
}
