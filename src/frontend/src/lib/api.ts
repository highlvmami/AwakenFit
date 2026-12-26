import { API_BASE } from '../app/config'
import { useAuthStore, type AuthResponse } from '../features/auth/authStore'
import { useMaintenanceStore } from '../maintenance/maintenanceStore'
import { ApiError } from './apiError'
import { deviceHeaders } from './device'

type Method = 'GET' | 'POST' | 'PUT' | 'DELETE'

interface RequestOptions {
  method?: Method
  body?: unknown
  /** Skip the automatic refresh-and-retry on 401 (used by the auth endpoints themselves). */
  noRefresh?: boolean
  signal?: AbortSignal
}

let refreshing: Promise<boolean> | null = null

const VIEW_AS_KEY = 'af:view-as'

/**
 * P2 — "view as user": this tab uses a short read-only token instead of the cookie session (the refresh cookie belongs to the
 * staff member, so it must never be used here). Kept per tab in sessionStorage so a reload stays in the same mode.
 */
export function viewAsToken(): string | null {
  try { return sessionStorage.getItem(VIEW_AS_KEY) } catch { return null }
}

export function startViewAs(token: string) {
  try { sessionStorage.setItem(VIEW_AS_KEY, token) } catch { /* private mode: lasts until reload */ }
  useAuthStore.setState({ accessToken: token, sessionId: null })
}

export function endViewAs() {
  try { sessionStorage.removeItem(VIEW_AS_KEY) } catch { /* ignore */ }
  useAuthStore.getState().clear()
}

/**
 * Exchanges the HttpOnly refresh cookie for a new access token. Concurrent callers share one request
 * so a rotated refresh token is never presented twice (which the server treats as theft).
 */
export function refreshSession(): Promise<boolean> {
  if (viewAsToken()) {
    // The read-only token cannot be refreshed; when it expires the view simply ends.
    endViewAs()
    return Promise.resolve(false)
  }
  refreshing ??= (async () => {
    try {
      const res = await fetch(`${API_BASE}/api/auth/refresh`, {
        method: 'POST',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json', ...deviceHeaders() },
        body: '{}',
      })
      if (!res.ok) {
        useAuthStore.getState().clear()
        return false
      }
      useAuthStore.getState().setSession((await res.json()) as AuthResponse)
      return true
    } catch {
      return false
    } finally {
      refreshing = null
    }
  })()
  return refreshing
}

export async function api<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const isForm = typeof FormData !== 'undefined' && options.body instanceof FormData
  const send = () => {
    const token = useAuthStore.getState().accessToken
    return fetch(`${API_BASE}${path}`, {
      method: options.method ?? 'GET',
      credentials: 'include',
      signal: options.signal,
      headers: {
        Accept: 'application/json',
        ...(options.body !== undefined && !isForm ? { 'Content-Type': 'application/json' } : {}),
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
        ...deviceHeaders(),
      },
      body: isForm ? (options.body as FormData) : options.body !== undefined ? JSON.stringify(options.body) : undefined,
    })
  }

  let res: Response
  try {
    res = await send()
    if (res.status === 401 && !options.noRefresh && useAuthStore.getState().accessToken) {
      if (await refreshSession()) res = await send()
    }
  } catch (e) {
    if (e instanceof DOMException && e.name === 'AbortError') throw e
    throw new ApiError(0, 'NETWORK', 'Network error')
  }

  if (res.status === 204) return undefined as T
  const text = await res.text()
  const data = text ? safeJson(text) : undefined

  if (!res.ok) {
    const body = (data ?? {}) as { code?: string; message?: string; estimatedEndAt?: string | null; details?: Record<string, unknown> }
    if (res.status === 503 && body.code === 'MAINTENANCE') {
      useMaintenanceStore.getState().enter({ message: body.message ?? null, estimatedEndAt: body.estimatedEndAt ?? null })
    }
    throw new ApiError(res.status, body.code ?? `HTTP_${res.status}`, body.message ?? res.statusText, body.details ?? undefined)
  }
  return data as T
}

function safeJson(text: string): unknown {
  try {
    return JSON.parse(text)
  } catch {
    return undefined
  }
}

/** Authorized binary download (e.g. proof photos), returned as a Blob. */
export async function apiBlob(path: string): Promise<Blob> {
  const send = () => {
    const token = useAuthStore.getState().accessToken
    return fetch(`${API_BASE}${path}`, { credentials: 'include', headers: { ...(token ? { Authorization: `Bearer ${token}` } : {}), ...deviceHeaders() } })
  }
  let res = await send()
  if (res.status === 401 && (await refreshSession())) res = await send()
  if (!res.ok) {
    // Error bodies are JSON like every other endpoint (e.g. EXPORT_TOO_OFTEN, DEMO_LOCKED).
    const body = (safeJson(await res.text().catch(() => '')) ?? {}) as { code?: string; message?: string }
    throw new ApiError(res.status, body.code ?? `HTTP_${res.status}`, body.message ?? res.statusText)
  }
  return res.blob()
}
