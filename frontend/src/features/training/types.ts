export interface Localized { tr: string; en: string | null }
export type LoggingMode = 'ExerciseSets' | 'Session'
export type SportCategory = 'Strength' | 'Cardio' | 'Mobility' | 'Team' | 'Racket' | 'Combat'
export type Tracking = 'WeightReps' | 'BodyweightReps' | 'Duration' | 'DistanceDuration'
export type Intensity = 'Easy' | 'Moderate' | 'Hard'
export type GroupType = 'None' | 'Superset' | 'Circuit'
export type ReviewStatus = 'Approved' | 'PendingReview' | 'Rejected'
export type StatWeights = Record<string, number>

export const STATS = ['STR', 'END', 'AGI', 'PRE', 'FLX', 'INT', 'WIL', 'CHA', 'LUK'] as const
export const MUSCLES = ['chest', 'upper-back', 'lats', 'lower-back', 'shoulders', 'biceps', 'triceps', 'forearms', 'abs', 'obliques',
  'glutes', 'quads', 'hamstrings', 'adductors', 'calves', 'neck', 'full-body'] as const

export interface Sport {
  id: string; key: string; name: Localized; icon: string; category: SportCategory; loggingMode: LoggingMode
  tracksDistance: boolean; isOutdoor: boolean; requiresPhoto: boolean; statWeights: StatWeights; sortOrder: number; isActive: boolean
  muscles?: string[]; maxSpeedKmh?: number | null
}

export interface Exercise {
  id: string; sportId: string; key: string; name: Localized; description: Localized; tracking: Tracking
  primaryMuscles: string[]; secondaryMuscles: string[]; equipment: string | null; defaultRestSeconds: number
  formTips: Localized; commonMistakes: Localized; mediaUrl: string | null; statWeights: StatWeights; isActive: boolean
}

export interface SetEntry { reps: number | null; weightKg: number | null; durationSeconds: number | null; distanceMeters: number | null; rpe: number | null; isWarmup: boolean }
export interface WorkoutExercise {
  exerciseId: string; groupKey: string | null; groupType: GroupType; notes: string | null; sets: SetEntry[]
  /** B2 — reps the camera counted (the server marks the exercise verified when they match). */
  cameraReps?: number | null; cameraVerified?: boolean
}

/** B1 — one GPS fix: t = unix milliseconds. */
export interface GpsPoint { lat: number; lng: number; t: number; alt?: number | null; acc?: number | null }
export interface WeatherSnapshot { code: number; temperatureC: number; precipitationMm: number; windKmh: number; at: string }

export interface SaveWorkout {
  clientId: string; sportId: string; startedAt: string; durationSeconds: number; intensity: Intensity | null
  distanceMeters: number | null; rpe: number | null; notes: string | null; warmupDone: boolean; cooldownDone: boolean
  templateId: string | null; photoId: string | null; timeZoneId: string | null; exercises: WorkoutExercise[]
  /** B1 — the recorded route (null keeps the stored one when editing). */
  route?: GpsPoint[] | null
  /** I11 — where to look up the weather when there is no route (used once, never stored). */
  weatherAt?: { lat: number; lng: number } | null
}

export interface Workout extends SaveWorkout {
  id: string; reviewStatus: ReviewStatus; reviewReason: string | null; createdAt: string; deletedAt: string | null; volumeKg: number
  reward?: import('../progress/types').RewardSummary | null
  taggedFromWorkoutId?: string | null; weather?: WeatherSnapshot | null; weatherBonusKey?: string | null; hasRoute?: boolean; cameraVerified?: boolean
}

export interface TemplateItem {
  exerciseId: string; groupKey: string | null; groupType: GroupType; targetSets: number; targetReps: number | null
  targetWeightKg: number | null; targetDurationSeconds: number | null; targetDistanceMeters: number | null; restSeconds: number | null
}

export interface Template {
  id: string; isBuiltIn: boolean; sportId: string; name: Localized; description: Localized; programKey: string | null
  programName: Localized | null; dayOrder: number; isActive: boolean; items: TemplateItem[]
}

export interface SessionPoint { workoutId: string; date: string; bestE1rm: number; bestWeightKg: number; totalReps: number; volumeKg: number }
export interface ExerciseHistory { exerciseId: string; lastNote: string | null; lastSets: SetEntry[]; lastDate: string | null; bestE1rm: number; sessions: SessionPoint[] }
export interface QuickStart { recentSportIds: string[]; lastWorkout: Workout | null }

export type WeightUnit = 'Kg' | 'Lb'
export type DistanceUnit = 'Km' | 'Mi'
export interface UserSettings {
  weightUnit: WeightUnit; distanceUnit: DistanceUnit; barWeightKg: number; availablePlatesKg: number[]; defaultRestSeconds: number
  restOverrides: Record<string, number>; restSound: boolean; restVibration: boolean; timeZoneId: string | null
}

export interface WorkoutRules {
  maxWorkoutMinutes: number; maxExercisesPerWorkout: number; maxSetsPerExercise: number; maxRepsPerSet: number; maxWeightKg: number
  maxDistanceKm: number; maxBackdateDays: number; maxPhotoWorkoutsPerDay: number; reviewPhotoWorkoutLongerThanMinutes: number
  maxPhotoMegabytes: number; photoMaxDimension: number; photoJpegQuality: number; similarPhotoMaxDistance: number; restoreWindowHours: number
}

export interface PhotoInfo { id: string; width: number; height: number; sizeBytes: number; looksLikeEarlierPhoto: boolean }
export interface Paged<T> { items: T[]; page: number; pageSize: number; totalCount: number }

export const DEFAULT_SETTINGS: UserSettings = {
  weightUnit: 'Kg', distanceUnit: 'Km', barWeightKg: 20, availablePlatesKg: [25, 20, 15, 10, 5, 2.5, 1.25], defaultRestSeconds: 90,
  restOverrides: {}, restSound: true, restVibration: true, timeZoneId: null,
}

/** Picks the text in the current language; English falls back to Turkish (G4). */
export const loc = (text: Localized | null | undefined, lang: string) => (!text ? '' : lang.startsWith('en') ? text.en || text.tr : text.tr)
