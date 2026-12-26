import { api } from '../../lib/api'
import type {
  Exercise, ExerciseHistory, Paged, PhotoInfo, QuickStart, SaveWorkout, Sport, Template, TemplateItem, UserSettings, Workout, WorkoutRules, Localized,
} from './types'

export interface TemplateInput {
  sportId: string; name: Localized; description: Localized | null; programKey: string | null; programName: Localized | null
  dayOrder: number; items: TemplateItem[]; isActive: boolean
}

const qs = (params: Record<string, string | number | undefined | null>) =>
  new URLSearchParams(Object.entries(params).filter(([, v]) => v != null && v !== '').map(([k, v]) => [k, String(v)])).toString()

export const trainingApi = {
  sports: () => api<Sport[]>('/api/sports'),
  exercises: (p: { sportId?: string; muscle?: string; search?: string } = {}) => api<Exercise[]>(`/api/exercises?${qs(p)}`),
  exercise: (id: string) => api<Exercise>(`/api/exercises/${id}`),
  exerciseHistory: (id: string) => api<ExerciseHistory>(`/api/exercises/${id}/history`),
  workouts: (p: { sportId?: string; page: number }) => api<Paged<Workout>>(`/api/workouts?${qs({ ...p, pageSize: 20 })}`),
  workout: (id: string) => api<Workout>(`/api/workouts/${id}`),
  createWorkout: (w: SaveWorkout) => api<Workout>('/api/workouts', { method: 'POST', body: w }),
  updateWorkout: (id: string, w: SaveWorkout) => api<Workout>(`/api/workouts/${id}`, { method: 'PUT', body: w }),
  deleteWorkout: (id: string) => api<void>(`/api/workouts/${id}`, { method: 'DELETE' }),
  restoreWorkout: (id: string) => api<Workout>(`/api/workouts/${id}/restore`, { method: 'POST' }),
  lastWorkout: (sportId: string) => api<Workout | undefined>(`/api/workouts/last?sportId=${sportId}`),
  quickStart: () => api<QuickStart>('/api/workouts/quick-start'),
  templates: () => api<Template[]>('/api/templates'),
  createTemplate: (t: TemplateInput) => api<Template>('/api/templates', { method: 'POST', body: t }),
  deleteTemplate: (id: string) => api<void>(`/api/templates/${id}`, { method: 'DELETE' }),
  settings: () => api<UserSettings>('/api/me/settings'),
  saveSettings: (s: UserSettings) => api<UserSettings>('/api/me/settings', { method: 'PUT', body: s }),
  rules: () => api<WorkoutRules>('/api/workout-rules'),
  uploadPhoto: (blob: Blob) => {
    const form = new FormData()
    form.append('file', blob, 'photo.jpg')
    return api<PhotoInfo>('/api/photos', { method: 'POST', body: form })
  },
}
