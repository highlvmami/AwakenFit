import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect } from 'react'
import { useAuthStore } from '../auth/authStore'
import { applyPreferences, useUiPrefs, type UiPreferences } from '../../system-ui/prefs'
import { installAudioUnlock } from '../../system-ui/sound'
import { uiApi, type UiState } from './uiApi'

export const UI_KEY = ['ui'] as const

/** Server copy of the user's appearance and onboarding state. */
export function useUiState() {
  const user = useAuthStore((s) => s.user)
  return useQuery({ queryKey: UI_KEY, queryFn: uiApi.state, enabled: !!user && !user.mustChangePassword, staleTime: 60_000 })
}

/** Applies preferences to <html>, loads the signed-in user's copy and unlocks audio. Mount once. */
export function useUiPrefsSync() {
  const prefs = useUiPrefs((s) => s.prefs)
  const replace = useUiPrefs((s) => s.replace)
  const state = useUiState()
  useEffect(() => { applyPreferences(prefs) }, [prefs])
  useEffect(() => { if (state.data) replace(state.data.preferences) }, [state.data, replace])
  useEffect(() => { installAudioUnlock() }, [])
}

/** Changes one or more preferences now and saves them to the account. */
export function useSavePreferences() {
  const qc = useQueryClient()
  const set = useUiPrefs((s) => s.set)
  const m = useMutation({
    mutationFn: (p: UiPreferences) => uiApi.save(p),
    onSuccess: (d: UiState) => qc.setQueryData(UI_KEY, d),
  })
  return {
    save: (patch: Partial<UiPreferences>) => {
      set(patch)
      m.mutate(useUiPrefs.getState().prefs)
    },
    error: m.error,
    pending: m.isPending,
  }
}
