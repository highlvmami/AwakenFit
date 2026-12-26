import { create } from 'zustand'
import i18n from '../../i18n'
import { persist } from 'zustand/middleware'
import { newIdempotencyKey } from '../../offline/queue'
import type { GpsPoint, GroupType, Intensity, SaveWorkout, SetEntry, Sport, Template, Workout, WorkoutExercise } from './types'

/**
 * The workout being logged. Persisted to localStorage on every change so closing the app, a reload
 * or an update never loses a half-logged session. Weights are kept in kg (I10 converts in the UI).
 */
export interface DraftSet {
  uid: string
  reps: number | null
  weightKg: number | null
  durationSeconds: number | null
  distanceMeters: number | null
  rpe: number | null
  isWarmup: boolean
  done: boolean
}

export interface DraftExercise {
  uid: string
  exerciseId: string
  /** I6 — link to the next exercise: consecutive links form one superset/circuit. */
  linkNext: GroupType
  notes: string
  restSeconds: number | null
  sets: DraftSet[]
  /** B2 — reps the camera counter saw. */
  cameraReps?: number | null
}

export interface Draft {
  clientId: string
  sportId: string
  templateId: string | null
  startedAt: string
  exercises: DraftExercise[]
  notes: string
  intensity: Intensity | null
  durationMinutes: number | null
  distanceMeters: number | null
  rpe: number | null
  warmupDone: boolean
  cooldownDone: boolean
  /** B1 — GPS points recorded while the session ran. */
  route?: GpsPoint[]
  /** I11 — a one-off location for the weather bonus. */
  weatherAt?: { lat: number; lng: number } | null
  /** Sport-specific session numbers (matches, points, rounds…); written into the notes on save. */
  stats?: Record<string, number | null>
}

const uid = () => Math.random().toString(36).slice(2, 10)

export const emptySet = (prev?: Partial<DraftSet>): DraftSet => ({
  uid: uid(), reps: prev?.reps ?? null, weightKg: prev?.weightKg ?? null, durationSeconds: prev?.durationSeconds ?? null,
  distanceMeters: prev?.distanceMeters ?? null, rpe: null, isWarmup: false, done: false,
})

export function newDraft(sport: Sport, now = new Date()): Draft {
  return {
    clientId: newIdempotencyKey(), sportId: sport.id, templateId: null, startedAt: now.toISOString(), exercises: [], notes: '',
    intensity: null, durationMinutes: null, distanceMeters: null, rpe: null, warmupDone: false, cooldownDone: false,
  }
}

export function newExercise(exerciseId: string, restSeconds: number | null = null, sets = 1): DraftExercise {
  return { uid: uid(), exerciseId, linkNext: 'None', notes: '', restSeconds, sets: Array.from({ length: sets }, () => emptySet()) }
}

/** B4 — start from a template: target sets/reps/weight prefilled. */
export function draftFromTemplate(template: Template, sport: Sport, now = new Date()): Draft {
  const draft = { ...newDraft(sport, now), templateId: template.id }
  draft.exercises = template.items.map((item, i) => {
    const next = template.items[i + 1]
    const linked = item.groupKey != null && next?.groupKey === item.groupKey
    return {
      uid: uid(), exerciseId: item.exerciseId, linkNext: linked ? item.groupType : 'None', notes: '', restSeconds: item.restSeconds,
      sets: Array.from({ length: Math.max(1, item.targetSets) }, () => emptySet({
        reps: item.targetReps, weightKg: item.targetWeightKg, durationSeconds: item.targetDurationSeconds, distanceMeters: item.targetDistanceMeters,
      })),
    }
  })
  return draft
}

/** I2 — repeat the last workout: same exercises and numbers, new date and id. */
export function draftFromWorkout(w: Workout, sport: Sport, now = new Date()): Draft {
  const draft = newDraft(sport, now)
  draft.intensity = w.intensity
  draft.durationMinutes = sport.loggingMode === 'Session' ? Math.round(w.durationSeconds / 60) : null
  draft.distanceMeters = w.distanceMeters
  draft.exercises = w.exercises.map((e, i) => {
    const next = w.exercises[i + 1]
    const linked = e.groupKey != null && next?.groupKey === e.groupKey
    return {
      uid: uid(), exerciseId: e.exerciseId, linkNext: linked ? e.groupType : 'None', notes: '', restSeconds: null,
      sets: e.sets.map((s) => ({ ...emptySet(s), isWarmup: s.isWarmup, rpe: s.rpe })),
    }
  })
  return draft
}

/** Turns link flags into group keys the server understands (every group has 2+ members, one type). */
export function computeGroups(exercises: Pick<DraftExercise, 'linkNext'>[]): { groupKey: string | null; groupType: GroupType }[] {
  const out: { groupKey: string | null; groupType: GroupType }[] = exercises.map(() => ({ groupKey: null, groupType: 'None' }))
  let group = 0
  let i = 0
  while (i < exercises.length) {
    if (exercises[i].linkNext !== 'None' && i + 1 < exercises.length) {
      group++
      const type = exercises[i].linkNext
      let j = i
      while (j < exercises.length) {
        out[j] = { groupKey: `g${group}`, groupType: type }
        if (exercises[j].linkNext === 'None' || j + 1 >= exercises.length) break
        j++
      }
      i = j + 1
    } else i++
  }
  return out
}

const hasValue = (s: DraftSet) => (s.reps ?? 0) > 0 || (s.durationSeconds ?? 0) > 0 || (s.distanceMeters ?? 0) > 0

export function setsLogged(d: Draft) {
  return d.exercises.reduce((n, e) => n + e.sets.filter(hasValue).length, 0)
}

/** Sport-specific fields of a session, by category. Labels live under training.session.fields.<key>. */
export const SESSION_FIELDS: Record<string, string[]> = {
  Team: ['matches', 'points'],
  Racket: ['sets', 'points'],
  Combat: ['rounds', 'sparring'],
  Cardio: [], Mobility: [], Strength: [],
}

function composeNotes(d: Draft, sportMode: Sport['loggingMode']): string | null {
  const text = d.notes.trim()
  if (sportMode !== 'Session' || !d.stats) return text || null
  const parts = Object.entries(d.stats).filter(([, v]) => v != null && v > 0).map(([k, v]) => `${i18n.t(`training.session.fields.${k}`, { defaultValue: k })}: ${v}`)
  return [parts.join(' · '), text].filter(Boolean).join('\n') || null
}

/** Builds the API payload. Empty sets and exercises are dropped; strength duration = elapsed time. */
export function toSaveWorkout(d: Draft, sportMode: Sport['loggingMode'], now = new Date(), timeZoneId = currentTimeZone()): SaveWorkout {
  const kept = d.exercises.map((e) => ({ ...e, sets: e.sets.filter(hasValue) })).filter((e) => e.sets.length > 0)
  const groups = computeGroups(kept)
  const exercises: WorkoutExercise[] = kept.map((e, i) => ({
    exerciseId: e.exerciseId, groupKey: groups[i].groupKey, groupType: groups[i].groupType, notes: e.notes.trim() || null, cameraReps: e.cameraReps ?? null,
    sets: e.sets.map<SetEntry>((s) => ({ reps: s.reps, weightKg: s.weightKg, durationSeconds: s.durationSeconds, distanceMeters: s.distanceMeters, rpe: s.rpe, isWarmup: s.isWarmup })),
  }))
  const elapsed = Math.max(60, Math.round((now.getTime() - new Date(d.startedAt).getTime()) / 1000))
  return {
    clientId: d.clientId, sportId: d.sportId, startedAt: d.startedAt,
    durationSeconds: sportMode === 'Session' ? Math.round((d.durationMinutes ?? 0) * 60) : Math.min(elapsed, 600 * 60),
    intensity: sportMode === 'Session' ? d.intensity : null, distanceMeters: d.distanceMeters, rpe: sportMode === 'Session' ? null : d.rpe,
    notes: composeNotes(d, sportMode), warmupDone: d.warmupDone, cooldownDone: d.cooldownDone, templateId: d.templateId, photoId: null,
    timeZoneId, exercises: sportMode === 'Session' ? [] : exercises,
    route: d.route && d.route.length >= 2 ? d.route : null, weatherAt: d.weatherAt ?? null,
  }
}

export function currentTimeZone(): string | null {
  try {
    return Intl.DateTimeFormat().resolvedOptions().timeZone ?? null
  } catch {
    return null
  }
}

interface DraftState {
  draft: Draft | null
  set: (draft: Draft | null) => void
  update: (fn: (d: Draft) => Draft) => void
}

export const useDraftStore = create<DraftState>()(persist((set) => ({
  draft: null,
  set: (draft) => set({ draft }),
  update: (fn) => set((s) => (s.draft ? { draft: fn(s.draft) } : s)),
}), { name: 'af-workout-draft', version: 1 }))
