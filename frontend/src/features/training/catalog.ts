import { useQuery } from '@tanstack/react-query'
import { trainingApi } from './trainingApi'
import { DEFAULT_SETTINGS, type Exercise, type Sport, type Template, type UserSettings } from './types'

/**
 * The catalog is cached in localStorage so workouts can be logged with no connection (G1):
 * the last good copy is the initial data and the network refreshes it.
 */
function cached<T>(key: string) {
  const storageKey = `af-cache:${key}`
  return {
    read: (): T | undefined => {
      try {
        const raw = localStorage.getItem(storageKey)
        return raw ? (JSON.parse(raw) as T) : undefined
      } catch {
        return undefined
      }
    },
    write: (value: T) => {
      try {
        localStorage.setItem(storageKey, JSON.stringify(value))
      } catch {
        /* storage full: the cache is optional */
      }
      return value
    },
  }
}

const sportsCache = cached<Sport[]>('sports')
const exercisesCache = cached<Exercise[]>('exercises')
const templatesCache = cached<Template[]>('templates')
const settingsCache = cached<UserSettings>('settings')

const day = 24 * 60 * 60 * 1000

export const useSports = () =>
  useQuery({ queryKey: ['sports'], queryFn: async () => sportsCache.write(await trainingApi.sports()), initialData: sportsCache.read, initialDataUpdatedAt: 0, staleTime: 10 * 60 * 1000, gcTime: day })

export const useExercises = () =>
  useQuery({ queryKey: ['exercises'], queryFn: async () => exercisesCache.write(await trainingApi.exercises()), initialData: exercisesCache.read, initialDataUpdatedAt: 0, staleTime: 10 * 60 * 1000, gcTime: day })

export const useTemplates = () =>
  useQuery({ queryKey: ['templates'], queryFn: async () => templatesCache.write(await trainingApi.templates()), initialData: templatesCache.read, initialDataUpdatedAt: 0, staleTime: 5 * 60 * 1000 })

export const useUserSettings = () => {
  const q = useQuery({ queryKey: ['user-settings'], queryFn: async () => settingsCache.write(await trainingApi.settings()), initialData: settingsCache.read, initialDataUpdatedAt: 0, staleTime: 5 * 60 * 1000 })
  return { ...q, settings: q.data ?? DEFAULT_SETTINGS }
}

export const rememberSettings = (s: UserSettings) => settingsCache.write(s)

export function useExerciseMap() {
  const q = useExercises()
  const map = new Map((q.data ?? []).map((e) => [e.id, e]))
  return { ...q, map }
}
