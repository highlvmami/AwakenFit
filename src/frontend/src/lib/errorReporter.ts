import { API_BASE, WEB_VERSION } from '../app/config'

/**
 * O4 — sends uncaught frontend errors to the server's error list. Never sends request bodies,
 * tokens or message content; the server scrubs again before storing. Throttled to avoid floods.
 */
const MAX_PER_MINUTE = 5
let sent: number[] = []

export function reportError(message: string, stack?: string) {
  const now = Date.now()
  sent = sent.filter((t) => now - t < 60_000)
  if (sent.length >= MAX_PER_MINUTE) return
  sent.push(now)

  const body = JSON.stringify({
    message: message.slice(0, 2000),
    stack: stack?.slice(0, 8000),
    url: location.pathname,
    appVersion: WEB_VERSION,
  })
  void fetch(`${API_BASE}/api/client-errors`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body,
    keepalive: true,
  }).catch(() => undefined)
}

export function installErrorReporter() {
  window.addEventListener('error', (e) => reportError(e.message || 'Unknown error', e.error?.stack))
  window.addEventListener('unhandledrejection', (e) => {
    const reason = e.reason
    if (reason?.name === 'ApiError') return // API errors are already handled and logged server-side
    reportError(reason instanceof Error ? reason.message : String(reason), reason?.stack)
  })
}
