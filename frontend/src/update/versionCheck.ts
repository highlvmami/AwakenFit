import { API_BASE, WEB_VERSION, isNative } from '../app/config'
import { notify } from '../system-ui/notificationStore'
import i18n from '../i18n'
import { getNativeVersion } from './nativeUpdater'
import { useUpdateStore, type VersionInfo } from './updateStore'
import { evaluateNative, isWebUpdateAvailable } from './versionPolicy'
import { alreadyTriedVersion, applyWebUpdate } from './webUpdater'

/** Last answer from the server, kept so a mandatory update is enforced even when offline (spec §3). */
const LAST_INFO_KEY = 'af:lastVersionInfo'
const CHECK_TIMEOUT_MS = 6000

export async function fetchVersionInfo(signal?: AbortSignal): Promise<VersionInfo> {
  const res = await fetch(`${API_BASE}/api/version`, { cache: 'no-store', signal })
  if (!res.ok) throw new Error(`version check failed: ${res.status}`)
  return (await res.json()) as VersionInfo
}

function readCachedInfo(): VersionInfo | null {
  try {
    return JSON.parse(localStorage.getItem(LAST_INFO_KEY) ?? 'null') as VersionInfo | null
  } catch {
    return null
  }
}

/**
 * Runs on every launch (before login), on resume after 30 min and when the connection returns.
 * Never blocks the app when the server is unreachable, except for a mandatory native update that was
 * already known from an earlier check.
 */
export async function checkForUpdates(deps: { reload?: () => void } = {}): Promise<void> {
  const store = useUpdateStore.getState()
  const native = isNative()
  const nativeVersion = native ? (store.nativeVersion ?? (await getNativeVersion())) : null

  let info: VersionInfo | null = null
  let offline = false
  const controller = new AbortController()
  const timer = setTimeout(() => controller.abort(), CHECK_TIMEOUT_MS)
  try {
    info = await fetchVersionInfo(controller.signal)
    localStorage.setItem(LAST_INFO_KEY, JSON.stringify(info))
  } catch {
    offline = true
    info = readCachedInfo()
  } finally {
    clearTimeout(timer)
  }

  const nativeRequirement = native && nativeVersion && info
    ? evaluateNative(nativeVersion, info.minNativeVersion, info.latestNativeVersion)
    : 'none'

  store.set({
    info,
    nativeVersion,
    offline,
    lastCheckedAt: Date.now(),
    // Offline: only a previously known *mandatory* update is enforced; optional prompts wait for the network.
    nativeRequirement: offline && nativeRequirement === 'optional' ? 'none' : nativeRequirement,
  })

  if (!offline && info && isWebUpdateAvailable(WEB_VERSION, info.webVersion)) {
    if (alreadyTriedVersion(info.webVersion)) {
      notify({ title: i18n.t('update.webTitle'), message: i18n.t('update.webStuck', { version: info.webVersion }), variant: 'warning' })
    } else {
      store.set({ phase: 'web-updating' })
      // Give the "[System Update Detected]" window a moment on screen before restarting.
      await new Promise((r) => setTimeout(r, 1200))
      await applyWebUpdate(info.webVersion, deps.reload)
      return
    }
  }

  store.set({ phase: 'ready' })
}

/** Re-check when the app comes back to the foreground after VERSION_RECHECK_MS, and when going online. */
export async function installUpdateTriggers(recheckAfterMs: number): Promise<() => void> {
  const maybeRecheck = () => {
    const { lastCheckedAt, offline } = useUpdateStore.getState()
    if (offline || Date.now() - lastCheckedAt > recheckAfterMs) void checkForUpdates()
  }
  const onVisible = () => document.visibilityState === 'visible' && maybeRecheck()
  const onOnline = () => void checkForUpdates()

  document.addEventListener('visibilitychange', onVisible)
  window.addEventListener('online', onOnline)
  const interval = window.setInterval(maybeRecheck, recheckAfterMs)

  let removeNative: (() => void) | undefined
  if (isNative()) {
    const { App } = await import('@capacitor/app')
    const handle = await App.addListener('appStateChange', ({ isActive }) => isActive && maybeRecheck())
    removeNative = () => void handle.remove()
  }

  return () => {
    document.removeEventListener('visibilitychange', onVisible)
    window.removeEventListener('online', onOnline)
    window.clearInterval(interval)
    removeNative?.()
  }
}
