import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from './api'
import { ApiError } from './apiError'
import { useAuthStore } from '../features/auth/authStore'
import { useMaintenanceStore } from '../maintenance/maintenanceStore'

const user = { id: '1', userName: 'jinwoo', email: 'j@x.com', roles: ['User'], emailConfirmed: false, mustChangePassword: false, preferredLanguage: 'tr', createdAt: '' }
const json = (status: number, body: unknown) => new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

describe('api client', () => {
  beforeEach(() => {
    useAuthStore.setState({ accessToken: 'old', sessionId: 's', user })
    useMaintenanceStore.getState().exit()
  })

  it('refreshes once on 401 and retries with the new token', async () => {
    const calls: string[] = []
    vi.stubGlobal('fetch', vi.fn(async (url: string, init: RequestInit) => {
      calls.push(`${url} ${(init.headers as Record<string, string>).Authorization ?? ''}`)
      if (url.endsWith('/api/auth/refresh')) return json(200, { accessToken: 'new', sessionId: 's', user })
      return (init.headers as Record<string, string>).Authorization === 'Bearer new' ? json(200, { ok: true }) : json(401, { code: 'UNAUTHORIZED' })
    }))

    await expect(api('/api/sessions')).resolves.toEqual({ ok: true })
    expect(calls).toEqual(['/api/sessions Bearer old', '/api/auth/refresh ', '/api/sessions Bearer new'])
    expect(useAuthStore.getState().accessToken).toBe('new')
  })

  it('signs out locally when refresh fails', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => json(401, { code: 'INVALID_REFRESH_TOKEN' })))
    await expect(api('/api/sessions')).rejects.toBeInstanceOf(ApiError)
    expect(useAuthStore.getState().user).toBeNull()
  })

  it('switches to maintenance mode on 503 MAINTENANCE', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => json(503, { code: 'MAINTENANCE', message: 'Bakım', estimatedEndAt: null })))
    await expect(api('/api/sessions')).rejects.toMatchObject({ code: 'MAINTENANCE', status: 503 })
    expect(useMaintenanceStore.getState()).toMatchObject({ active: true, message: 'Bakım' })
  })

  it('maps network failures to NETWORK', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => { throw new TypeError('Failed to fetch') }))
    await expect(api('/api/version')).rejects.toMatchObject({ code: 'NETWORK' })
  })
})
