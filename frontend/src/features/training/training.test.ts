import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { _resetForTests, listQueue } from '../../offline/queue'
import { computeGroups, draftFromTemplate, draftFromWorkout, newDraft, newExercise, toSaveWorkout } from './draft'
import { estimateOneRepMax } from './oneRepMax'
import { calculatePlates } from './plates'
import { remainingSeconds, restFor, useRestTimer } from './restTimer'
import { flushQueue, submitWorkout, useSyncStore } from './sync'
import type { Sport, Template, Workout } from './types'
import { formatDuration, fromDisplayDistance, fromDisplayWeight, pace, toDisplayDistance, toDisplayWeight } from './units'

const gym: Sport = { id: 'gym', key: 'fitness', name: { tr: 'Fitness', en: null }, icon: '', category: 'Strength', loggingMode: 'ExerciseSets', tracksDistance: false, isOutdoor: false, requiresPhoto: false, statWeights: {}, sortOrder: 1, isActive: true }
const run: Sport = { ...gym, id: 'run', key: 'running', loggingMode: 'Session', tracksDistance: true }

describe('units (I10)', () => {
  it('converts weight both ways', () => {
    expect(toDisplayWeight(100, 'Lb')).toBe(220.5)
    expect(fromDisplayWeight(225, 'Lb')).toBe(102.06)
    expect(toDisplayWeight(82.5, 'Kg')).toBe(82.5)
    expect(fromDisplayWeight(null, 'Kg')).toBeNull()
  })
  it('converts distance and formats pace', () => {
    expect(toDisplayDistance(5000, 'Km')).toBe(5)
    expect(toDisplayDistance(1609.344, 'Mi')).toBe(1)
    expect(fromDisplayDistance(3.1, 'Mi')).toBe(4989)
    expect(formatDuration(3909)).toBe('1:05:09')
    expect(formatDuration(270)).toBe('4:30')
    expect(pace(1500, 5000, 'Km')).toBe('5:00')
    expect(pace(1500, null, 'Km')).toBeNull()
  })
})

describe('plate calculator (I3)', () => {
  const plates = [25, 20, 15, 10, 5, 2.5, 1.25]
  it('loads each side greedily', () => {
    expect(calculatePlates(100, 20, plates)).toEqual({ perSide: [25, 15], achieved: 100, remainder: 0 })
    expect(calculatePlates(142.5, 20, plates).perSide).toEqual([25, 25, 10, 1.25])
  })
  it('reports what cannot be loaded', () => {
    const r = calculatePlates(101, 20, plates)
    expect(r.achieved).toBe(100)
    expect(r.remainder).toBe(1)
  })
  it('handles bar-only targets', () => {
    expect(calculatePlates(20, 20, plates).perSide).toEqual([])
    expect(calculatePlates(10, 20, plates).achieved).toBe(20)
  })
})

describe('one rep max (I4)', () => {
  it('matches the server formula', () => {
    expect(estimateOneRepMax(100, 5)).toBe(114.6)
    expect(estimateOneRepMax(100, 1)).toBe(100)
    expect(estimateOneRepMax(0, 5)).toBe(0)
  })
})

describe('rest timer (I1)', () => {
  it('counts down from an absolute end time', () => {
    useRestTimer.getState().start(90, 'Bench', 1_000_000)
    const endsAt = useRestTimer.getState().endsAt!
    expect(remainingSeconds(endsAt, 1_000_000 + 30_500)).toBe(60)
    expect(remainingSeconds(endsAt, 1_000_000 + 200_000)).toBe(0)
    useRestTimer.getState().stop()
    expect(useRestTimer.getState().endsAt).toBeNull()
  })
  it('prefers personal override, then exercise default', () => {
    expect(restFor('a', 120, { a: 45 }, 90)).toBe(45)
    expect(restFor('b', 120, { a: 45 }, 90)).toBe(120)
    expect(restFor('c', undefined, {}, 90)).toBe(90)
  })
})

describe('workout draft', () => {
  it('turns link flags into server groups (I6)', () => {
    expect(computeGroups([{ linkNext: 'Superset' }, { linkNext: 'None' }, { linkNext: 'None' }, { linkNext: 'Circuit' }, { linkNext: 'Circuit' }, { linkNext: 'None' }]))
      .toEqual([
        { groupKey: 'g1', groupType: 'Superset' }, { groupKey: 'g1', groupType: 'Superset' }, { groupKey: null, groupType: 'None' },
        { groupKey: 'g2', groupType: 'Circuit' }, { groupKey: 'g2', groupType: 'Circuit' }, { groupKey: 'g2', groupType: 'Circuit' },
      ])
    // A dangling link on the last exercise is ignored.
    expect(computeGroups([{ linkNext: 'None' }, { linkNext: 'Superset' }])).toEqual([{ groupKey: null, groupType: 'None' }, { groupKey: null, groupType: 'None' }])
  })

  it('drops empty sets and computes elapsed duration', () => {
    const d = newDraft(gym, new Date('2026-12-04T10:00:00Z'))
    const ex = newExercise('bench', null, 3)
    ex.sets[0] = { ...ex.sets[0], reps: 5, weightKg: 100 }
    d.exercises = [ex, newExercise('empty')]
    const w = toSaveWorkout(d, 'ExerciseSets', new Date('2026-12-04T11:00:00Z'), 'Europe/Istanbul')
    expect(w.durationSeconds).toBe(3600)
    expect(w.exercises).toHaveLength(1)
    expect(w.exercises[0].sets).toHaveLength(1)
    expect(w.intensity).toBeNull()
  })

  it('session sports send duration and no exercises', () => {
    const d = { ...newDraft(run), durationMinutes: 30, intensity: 'Moderate' as const, distanceMeters: 5000 }
    const w = toSaveWorkout(d, 'Session')
    expect(w.durationSeconds).toBe(1800)
    expect(w.exercises).toEqual([])
  })

  it('prefills from template (B4) and last workout (I2)', () => {
    const t: Template = { id: 't', isBuiltIn: true, sportId: 'gym', name: { tr: 'Push', en: null }, description: { tr: '', en: null }, programKey: 'ppl', programName: null, dayOrder: 1, isActive: true,
      items: [
        { exerciseId: 'a', groupKey: 'x', groupType: 'Superset', targetSets: 3, targetReps: 10, targetWeightKg: 40, targetDurationSeconds: null, targetDistanceMeters: null, restSeconds: 60 },
        { exerciseId: 'b', groupKey: 'x', groupType: 'Superset', targetSets: 3, targetReps: 12, targetWeightKg: null, targetDurationSeconds: null, targetDistanceMeters: null, restSeconds: 60 },
      ] }
    const d = draftFromTemplate(t, gym)
    expect(d.templateId).toBe('t')
    expect(d.exercises[0].linkNext).toBe('Superset')
    expect(d.exercises[1].linkNext).toBe('None')
    expect(d.exercises[0].sets).toHaveLength(3)
    expect(d.exercises[0].sets[0]).toMatchObject({ reps: 10, weightKg: 40, done: false })

    const last = { exercises: [{ exerciseId: 'a', groupKey: null, groupType: 'None', notes: 'x', sets: [{ reps: 5, weightKg: 100, durationSeconds: null, distanceMeters: null, rpe: 8, isWarmup: false }] }], intensity: null, durationSeconds: 3000, distanceMeters: null } as unknown as Workout
    const r = draftFromWorkout(last, gym)
    expect(r.exercises[0].sets[0]).toMatchObject({ reps: 5, weightKg: 100, rpe: 8 })
    expect(r.clientId).not.toBe(d.clientId)
  })
})

describe('offline sync (G1)', () => {
  beforeEach(async () => {
    await _resetForTests()
    indexedDB.deleteDatabase('awakenfit-offline')
    useSyncStore.setState({ pending: 0, failed: [] })
  })
  afterEach(() => vi.unstubAllGlobals())

  const workout = { ...toSaveWorkout({ ...newDraft(run), durationMinutes: 20, intensity: 'Easy' }, 'Session'), clientId: 'cid-1' }

  it('queues on network failure and flushes later with the same client id', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => { throw new TypeError('offline') }))
    expect((await submitWorkout(workout)).status).toBe('queued')
    expect(useSyncStore.getState().pending).toBe(1)

    const bodies: string[] = []
    vi.stubGlobal('fetch', vi.fn(async (_url: string, init: RequestInit) => {
      bodies.push(String(init.body))
      return new Response(JSON.stringify({ id: 'w1', ...workout }), { status: 201, headers: { 'Content-Type': 'application/json' } })
    }))
    expect(await flushQueue()).toBe(1)
    expect(JSON.parse(bodies[0]).clientId).toBe('cid-1')
    expect(await listQueue()).toHaveLength(0)
    expect(useSyncStore.getState().pending).toBe(0)
  })

  it('uploads the queued photo first and drops rejected items', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => { throw new TypeError('offline') }))
    await submitWorkout({ ...workout, clientId: 'cid-photo' }, new Blob(['jpeg-bytes'], { type: 'image/jpeg' }))

    const urls: string[] = []
    vi.stubGlobal('fetch', vi.fn(async (url: string, init: RequestInit) => {
      urls.push(url)
      if (url.endsWith('/api/photos')) return new Response(JSON.stringify({ id: 'p1' }), { status: 200, headers: { 'Content-Type': 'application/json' } })
      expect(JSON.parse(String(init.body)).photoId).toBe('p1')
      return new Response(JSON.stringify({ code: 'PHOTO_DAILY_LIMIT', message: 'limit' }), { status: 400, headers: { 'Content-Type': 'application/json' } })
    }))
    expect(await flushQueue()).toBe(0)
    expect(urls.map((u) => u.replace(/^.*\/api/, '/api'))).toEqual(['/api/photos', '/api/workouts'])
    expect(useSyncStore.getState().failed[0].code).toBe('PHOTO_DAILY_LIMIT')
    expect(await listQueue()).toHaveLength(0)
  })
})

describe('session sport fields', () => {
  it('writes team stats into the notes and sends no RPE', async () => {
    const { newDraft, toSaveWorkout } = await import('./draft')
    const sport = { id: 's', loggingMode: 'Session', category: 'Team' } as never
    const d = { ...newDraft(sport), durationMinutes: 60, intensity: 'Hard' as const, rpe: 7, stats: { matches: 2, points: 18, x: null } }
    const w = toSaveWorkout(d, 'Session')
    expect(w.notes).toMatch(/2 · .*: 18/)
    expect(w.rpe).toBeNull()
  })
})
