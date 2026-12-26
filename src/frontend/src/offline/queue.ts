import { openDB, type DBSchema, type IDBPDatabase } from 'idb'

/**
 * G1 — offline write queue in IndexedDB. Stage 2 (workout logging) puts records here when there is
 * no connection and syncs them later. Every item carries a client-generated idempotency key so the
 * server can drop duplicates.
 *
 * Update safety (spec §3): IndexedDB is never cleared by the updater (only Cache Storage is), and
 * `ensurePersisted()` is awaited before any automatic reload so in-flight writes are not lost.
 */
export interface QueueItem<T = unknown> {
  idempotencyKey: string
  type: string
  payload: T
  createdAt: string
  attempts: number
}

interface OfflineDb extends DBSchema {
  queue: { key: string; value: QueueItem; indexes: { byCreatedAt: string } }
}

const DB_NAME = 'awakenfit-offline'
let dbPromise: Promise<IDBPDatabase<OfflineDb>> | null = null
const pendingWrites = new Set<Promise<unknown>>()

function db() {
  dbPromise ??= openDB<OfflineDb>(DB_NAME, 1, {
    upgrade(database) {
      const store = database.createObjectStore('queue', { keyPath: 'idempotencyKey' })
      store.createIndex('byCreatedAt', 'createdAt')
    },
  })
  return dbPromise
}

function track<T>(p: Promise<T>): Promise<T> {
  pendingWrites.add(p)
  void p.finally(() => pendingWrites.delete(p)).catch(() => undefined)
  return p
}

export function newIdempotencyKey(): string {
  return crypto.randomUUID()
}

export function enqueue<T>(type: string, payload: T, idempotencyKey = newIdempotencyKey()): Promise<QueueItem<T>> {
  const item: QueueItem<T> = { idempotencyKey, type, payload, createdAt: new Date().toISOString(), attempts: 0 }
  return track((async () => {
    await (await db()).put('queue', item as QueueItem)
    return item
  })())
}

export async function listQueue(): Promise<QueueItem[]> {
  return (await db()).getAllFromIndex('queue', 'byCreatedAt')
}

export async function queueCount(): Promise<number> {
  return (await db()).count('queue')
}

export function removeFromQueue(idempotencyKey: string): Promise<void> {
  return track((async () => (await db()).delete('queue', idempotencyKey))())
}

export function markAttempt(idempotencyKey: string): Promise<void> {
  return track((async () => {
    const database = await db()
    const item = await database.get('queue', idempotencyKey)
    if (item) await database.put('queue', { ...item, attempts: item.attempts + 1 })
  })())
}

/** Resolves once every queued write has reached IndexedDB. Call before reloading the app. */
export async function ensurePersisted(): Promise<void> {
  while (pendingWrites.size > 0) {
    await Promise.allSettled([...pendingWrites])
  }
  // Ask the browser not to evict our storage under pressure (best effort).
  await navigator.storage?.persist?.().catch(() => false)
}

/** Test helper. */
export async function _resetForTests() {
  if (dbPromise) (await dbPromise).close()
  dbPromise = null
  pendingWrites.clear()
}
