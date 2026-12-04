import { beforeEach, describe, expect, it, vi } from 'vitest'
import { _resetForTests, enqueue, queueCount } from '../offline/queue'
import { alreadyTriedVersion, applyWebUpdate } from './webUpdater'

describe('applyWebUpdate (spec §3)', () => {
  beforeEach(async () => {
    await _resetForTests()
    indexedDB.deleteDatabase('awakenfit-offline')
  })

  it('clears Cache Storage, keeps the offline queue, then reloads once', async () => {
    const deleted: string[] = []
    vi.stubGlobal('caches', {
      keys: async () => ['workbox-precache-v2', 'runtime'],
      delete: async (k: string) => { deleted.push(k); return true },
    })
    void enqueue('workout', { pending: true }) // not awaited on purpose
    const reload = vi.fn()

    await applyWebUpdate('0.2.0', reload)

    expect(reload).toHaveBeenCalledOnce()
    expect(deleted).toEqual(['workbox-precache-v2', 'runtime'])
    expect(await queueCount()).toBe(1)
    expect(alreadyTriedVersion('0.2.0')).toBe(true)
    expect(alreadyTriedVersion('0.3.0')).toBe(false)
    vi.unstubAllGlobals()
  })
})
