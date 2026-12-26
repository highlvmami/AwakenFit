import { useQuery } from '@tanstack/react-query'
import { api } from '../../lib/api'
import { useAuthStore } from '../auth/authStore'

/** O6 — feature flags evaluated by the server for the current user. */
export function useFeatures() {
  const userId = useAuthStore((s) => s.user?.id ?? 'anonymous')
  return useQuery({
    queryKey: ['features', userId],
    queryFn: () => api<Record<string, boolean>>('/api/features'),
    staleTime: 60_000,
  })
}

export function useFeature(key: string): boolean {
  return useFeatures().data?.[key] ?? false
}
