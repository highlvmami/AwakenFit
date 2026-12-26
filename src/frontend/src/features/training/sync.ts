import { create } from 'zustand'
import { ApiError } from '../../lib/apiError'
import { enqueue, listQueue, markAttempt, queueCount, removeFromQueue } from '../../offline/queue'
import { trainingApi } from './trainingApi'
import type { SaveWorkout, Workout } from './types'

/**
 * G1 — offline-first workout saving. A workout is sent right away when possible; on a network failure
 * it goes to the IndexedDB queue (with its proof photo) and is flushed when the connection returns.
 * The server is idempotent on `clientId`, so a retry can never create a duplicate.
 */
export const WORKOUT_QUEUE_TYPE = 'workout'

export interface QueuedWorkout {
  workout: SaveWorkout
  photo?: { data: ArrayBuffer; type: string } | null
}

export interface FailedSync { clientId: string; code: string; message: string; at: string }

interface SyncState {
  pending: number
  syncing: boolean
  failed: FailedSync[]
  setPending: (n: number) => void
  setSyncing: (b: boolean) => void
  addFailed: (f: FailedSync) => void
  clearFailed: () => void
}

export const useSyncStore = create<SyncState>((set) => ({
  pending: 0,
  syncing: false,
  failed: [],
  setPending: (pending) => set({ pending }),
  setSyncing: (syncing) => set({ syncing }),
  addFailed: (f) => set((s) => ({ failed: [...s.failed.slice(-9), f] })),
  clearFailed: () => set({ failed: [] }),
}))

const isNetworkError = (e: unknown) => e instanceof ApiError && (e.status === 0 || e.status === 503 || e.status === 502 || e.status === 504)

async function send(item: QueuedWorkout): Promise<Workout> {
  const workout = { ...item.workout }
  if (item.photo && !workout.photoId) {
    const info = await trainingApi.uploadPhoto(new Blob([item.photo.data], { type: item.photo.type }))
    workout.photoId = info.id
  }
  return trainingApi.createWorkout(workout)
}

export type SubmitResult = { status: 'saved'; workout: Workout } | { status: 'queued' }

export async function submitWorkout(workout: SaveWorkout, photo?: Blob | null): Promise<SubmitResult> {
  const item: QueuedWorkout = { workout, photo: photo ? { data: await photo.arrayBuffer(), type: photo.type || 'image/jpeg' } : null }
  if (typeof navigator !== 'undefined' && navigator.onLine === false) return queue(item)
  try {
    return { status: 'saved', workout: await send(item) }
  } catch (e) {
    if (isNetworkError(e)) return queue(item)
    throw e
  }
}

async function queue(item: QueuedWorkout): Promise<SubmitResult> {
  await enqueue(WORKOUT_QUEUE_TYPE, item, item.workout.clientId)
  await refreshPending()
  return { status: 'queued' }
}

export async function refreshPending() {
  useSyncStore.getState().setPending(await queueCount())
}

let flushing: Promise<number> | null = null

/** Sends queued workouts in order. Returns how many were synced. Rejected items are dropped and reported. */
export function flushQueue(): Promise<number> {
  flushing ??= (async () => {
    const store = useSyncStore.getState()
    store.setSyncing(true)
    let synced = 0
    try {
      for (const entry of await listQueue()) {
        if (entry.type !== WORKOUT_QUEUE_TYPE) continue
        try {
          await send(entry.payload as QueuedWorkout)
          await removeFromQueue(entry.idempotencyKey)
          synced++
        } catch (e) {
          if (isNetworkError(e)) {
            await markAttempt(entry.idempotencyKey)
            break // still offline: keep order, try later
          }
          const err = e instanceof ApiError ? e : new ApiError(0, 'generic', String(e))
          store.addFailed({ clientId: entry.idempotencyKey, code: err.code, message: err.message, at: new Date().toISOString() })
          await removeFromQueue(entry.idempotencyKey)
        }
      }
    } finally {
      await refreshPending()
      store.setSyncing(false)
      flushing = null
    }
    return synced
  })()
  return flushing
}

/** Flush on start, when the connection returns, and every 2 minutes. Returns a cleanup function. */
export function startSyncLoop(onSynced?: (count: number) => void): () => void {
  const run = () => void flushQueue().then((n) => n > 0 && onSynced?.(n)).catch(() => undefined)
  run()
  window.addEventListener('online', run)
  const timer = window.setInterval(run, 120_000)
  return () => {
    window.removeEventListener('online', run)
    window.clearInterval(timer)
  }
}
