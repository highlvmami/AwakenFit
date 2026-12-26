import { beforeEach, describe, expect, it } from 'vitest'
import { _resetForTests, enqueue, ensurePersisted, listQueue, markAttempt, queueCount, removeFromQueue } from './queue'

describe('offline queue (G1)', () => {
  beforeEach(async () => {
    await _resetForTests()
    indexedDB.deleteDatabase('awakenfit-offline')
  })

  it('stores items with idempotency keys in order', async () => {
    const a = await enqueue('workout', { reps: 10 })
    const b = await enqueue('workout', { reps: 20 })
    expect(a.idempotencyKey).not.toBe(b.idempotencyKey)
    const items = await listQueue()
    expect(items.map((i) => i.payload)).toEqual([{ reps: 10 }, { reps: 20 }])
  })

  it('same idempotency key replaces instead of duplicating', async () => {
    await enqueue('workout', { v: 1 }, 'fixed-key')
    await enqueue('workout', { v: 2 }, 'fixed-key')
    expect(await queueCount()).toBe(1)
  })

  it('ensurePersisted waits for writes that were not awaited', async () => {
    void enqueue('workout', { late: true })
    void enqueue('workout', { late: 2 })
    await ensurePersisted()
    expect(await queueCount()).toBe(2)
  })

  it('tracks attempts and removes items', async () => {
    const item = await enqueue('workout', {})
    await markAttempt(item.idempotencyKey)
    expect((await listQueue())[0].attempts).toBe(1)
    await removeFromQueue(item.idempotencyKey)
    expect(await queueCount()).toBe(0)
  })
})
