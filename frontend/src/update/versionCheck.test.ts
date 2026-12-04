import { beforeEach, describe, expect, it, vi } from 'vitest'

vi.mock('./webUpdater', () => ({
  alreadyTriedVersion: vi.fn(() => false),
  applyWebUpdate: vi.fn(async () => undefined),
}))

import { checkForUpdates } from './versionCheck'
import { useUpdateStore } from './updateStore'
import { alreadyTriedVersion, applyWebUpdate } from './webUpdater'
import { useNotificationStore } from '../system-ui/notificationStore'

const info = (webVersion: string) => ({
  webVersion, minNativeVersion: '0.1.0', latestNativeVersion: '0.1.0', apkUrl: null, apkSha256: null, changelog: '', updatedAt: '',
})

describe('checkForUpdates', () => {
  beforeEach(() => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    useUpdateStore.setState({ phase: 'checking', info: null, offline: false })
    vi.mocked(applyWebUpdate).mockClear()
    vi.mocked(alreadyTriedVersion).mockReturnValue(false)
    useNotificationStore.setState({ items: [] })
  })

  it('restarts the app when the server has a newer webVersion', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => new Response(JSON.stringify(info('99.0.0')))))
    await checkForUpdates()
    expect(applyWebUpdate).toHaveBeenCalledWith('99.0.0', undefined)
    expect(useUpdateStore.getState().phase).toBe('web-updating')
  })

  it('does nothing when versions match', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => new Response(JSON.stringify(info(__APP_VERSION__)))))
    await checkForUpdates()
    expect(applyWebUpdate).not.toHaveBeenCalled()
    expect(useUpdateStore.getState().phase).toBe('ready')
  })

  it('does not loop when the newer bundle is not deployed yet', async () => {
    vi.mocked(alreadyTriedVersion).mockReturnValue(true)
    vi.stubGlobal('fetch', vi.fn(async () => new Response(JSON.stringify(info('99.0.0')))))
    await checkForUpdates()
    expect(applyWebUpdate).not.toHaveBeenCalled()
    expect(useUpdateStore.getState().phase).toBe('ready')
    expect(useNotificationStore.getState().items).toHaveLength(1)
  })

  it('opens the app offline when the server is unreachable', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => { throw new TypeError('network') }))
    await checkForUpdates()
    expect(useUpdateStore.getState()).toMatchObject({ phase: 'ready', offline: true })
  })
})
