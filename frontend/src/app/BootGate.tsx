import { useEffect, useRef, useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { useLocation } from 'react-router-dom'
import { endViewAs, refreshSession, startViewAs, viewAsToken } from '../lib/api'
import { authApi } from '../features/auth/authApi'
import { hasRole, useAuthStore } from '../features/auth/authStore'
import { MaintenanceScreen } from '../maintenance/MaintenanceScreen'
import { fetchMaintenanceStatus, useMaintenanceStore } from '../maintenance/maintenanceStore'
import { SystemWindow } from '../system-ui/SystemWindow'
import { NativeUpdateWindow } from '../update/NativeUpdateWindow'
import { WhatsNewWindow } from '../update/WhatsNewWindow'
import { checkForUpdates, installUpdateTriggers } from '../update/versionCheck'
import { useUpdateStore } from '../update/updateStore'
import { API_BASE, VERSION_RECHECK_MS } from './config'

function BootScreen({ text }: { text: string }) {
  return (
    <div className="flex min-h-screen flex-col items-center justify-center gap-4 p-6" role="status" aria-live="polite">
      <div className="h-10 w-10 animate-spin rounded-full border-2 border-sky-400/30 border-t-sky-300 motion-reduce:animate-none" />
      <p className="text-center tracking-[0.15em] text-sky-200">{text}</p>
    </div>
  )
}

/**
 * Launch sequence (spec §3): version check BEFORE the login screen → maintenance check → session restore.
 * Also hosts the blocking update/maintenance screens.
 */
export function BootGate({ children }: { children: ReactNode }) {
  const { t } = useTranslation()
  const location = useLocation()
  const { phase, nativeRequirement, nativeDismissed, offline, info } = useUpdateStore()
  const maintenance = useMaintenanceStore()
  const user = useAuthStore((s) => s.user)
  const [sessionReady, setSessionReady] = useState(false)
  const started = useRef(false)

  const loadMaintenance = async () => {
    try {
      const m = await fetchMaintenanceStatus(API_BASE)
      if (m.enabled) maintenance.enter({ message: m.message, estimatedEndAt: m.estimatedEndAt })
      else maintenance.exit()
    } catch {
      /* offline: ignore */
    }
  }

  useEffect(() => {
    if (started.current) return
    started.current = true
    let cleanup: (() => void) | undefined
    void (async () => {
      await checkForUpdates()
      cleanup = await installUpdateTriggers(VERSION_RECHECK_MS)
      await loadMaintenance()
      // P2 — a tab opened by "view as user" carries its read-only token in the URL fragment (never sent to the server).
      const hash = window.location.hash.match(/^#view-as=(.+)$/)
      if (hash) {
        startViewAs(decodeURIComponent(hash[1]))
        window.history.replaceState(null, '', window.location.pathname)
      }
      const viewAs = viewAsToken()
      if (viewAs) {
        startViewAs(viewAs)
        try {
          useAuthStore.getState().setUser(await authApi.me())
        } catch {
          endViewAs()
        }
      } else {
        await refreshSession()
      }
      setSessionReady(true)
    })()
    return () => cleanup?.()
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  if (phase === 'checking') return <BootScreen text={t('boot.checkingVersion')} />

  if (phase === 'web-updating') {
    return (
      <div className="flex min-h-screen items-center justify-center p-4">
        <SystemWindow title={t('update.webTitle')}>
          <p className="text-center">{t('update.webBody', { version: info?.webVersion ?? '' })}</p>
        </SystemWindow>
      </div>
    )
  }

  // Mandatory native update: stay on the update screen, no login (spec §3).
  if (nativeRequirement === 'required') {
    return (
      <div className="min-h-screen">
        <NativeUpdateWindow />
      </div>
    )
  }

  if (!sessionReady) return <BootScreen text={t('boot.restoringSession')} />

  const adminBypass = hasRole(user, 'Admin')
  const onLogin = location.pathname.startsWith('/login')
  if (maintenance.active && !adminBypass && !onLogin) return <MaintenanceScreen onRetry={loadMaintenance} />

  return (
    <>
      {offline && (
        <div className="bg-amber-500/15 px-4 py-1 text-center text-xs text-amber-200" role="status">
          {t('boot.offline')}
        </div>
      )}
      {children}
      {nativeRequirement === 'optional' && !nativeDismissed && <NativeUpdateWindow />}
      <WhatsNewWindow />
    </>
  )
}
