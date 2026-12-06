import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useMemo } from 'react'
import { useUiPrefs } from '../../system-ui/prefs'
import { browserQualityEnv, detectQuality } from './logic'
import { characterApi } from './characterApi'
import type { Character, CharacterAppearance } from './types'

export const CHARACTER_KEY = ['character'] as const

export function useCharacter() {
  return useQuery({ queryKey: CHARACTER_KEY, queryFn: characterApi.get, staleTime: 30_000 })
}

/** Mutations return the whole character, so the cache is replaced instead of refetched. */
export function useCharacterMutation<T>(fn: (arg: T) => Promise<Character>) {
  const qc = useQueryClient()
  return useMutation({ mutationFn: fn, onSuccess: (c) => qc.setQueryData(CHARACTER_KEY, c) })
}

export function useSaveCharacter() {
  return useCharacterMutation((a: CharacterAppearance) => characterApi.save(a))
}

/** Light mode decision for this device (Appearance → 3D quality). */
export function useQuality() {
  const pref = useUiPrefs((s) => s.prefs.graphics ?? 'auto')
  return useMemo(() => detectQuality(pref, browserQualityEnv()), [pref])
}
