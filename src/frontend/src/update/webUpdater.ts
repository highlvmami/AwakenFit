import { ensurePersisted } from '../offline/queue'

const RELOAD_GUARD_KEY = 'af:reloadedForVersion'

/**
 * True if we already reloaded once for this server version. If the server announces a version the
 * deployed bundle does not have yet, reloading again would loop forever, so we stop after one try.
 */
export function alreadyTriedVersion(version: string): boolean {
  return sessionStorage.getItem(RELOAD_GUARD_KEY) === version
}

/**
 * Spec §3 web update: keep the offline queue safe, drop the old service worker and Cache Storage,
 * then restart the app. IndexedDB (offline queue) is intentionally left untouched.
 */
export async function applyWebUpdate(version: string, reload: () => void = () => window.location.reload()) {
  sessionStorage.setItem(RELOAD_GUARD_KEY, version)
  await ensurePersisted()

  if ('serviceWorker' in navigator) {
    const registrations = await navigator.serviceWorker.getRegistrations().catch(() => [])
    await Promise.all(registrations.map((r) => r.unregister().catch(() => false)))
  }
  if ('caches' in window) {
    const keys = await caches.keys().catch(() => [] as string[])
    await Promise.all(keys.map((k) => caches.delete(k)))
  }
  reload()
}
