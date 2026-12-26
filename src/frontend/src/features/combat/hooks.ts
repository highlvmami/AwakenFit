import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { notify } from '../../system-ui/notificationStore'
import { translateError } from '../../lib/apiError'
import { CHARACTER_KEY } from '../character/hooks'
import { INVENTORY_KEY } from '../economy/hooks'
import { PROGRESS_KEY } from '../progress/hooks'
import { combatApi } from './combatApi'

export const COMBAT_KEY = ['combat'] as const

export const useCombatOverview = () => useQuery({ queryKey: [...COMBAT_KEY, 'overview'], queryFn: combatApi.overview, staleTime: 15_000 })
export const useClasses = () => useQuery({ queryKey: [...COMBAT_KEY, 'classes'], queryFn: combatApi.classes })
export const useSkills = () => useQuery({ queryKey: [...COMBAT_KEY, 'skills'], queryFn: combatApi.skills })
export const useTitles = () => useQuery({ queryKey: [...COMBAT_KEY, 'titles'], queryFn: combatApi.titles })
export const useCodex = () => useQuery({ queryKey: [...COMBAT_KEY, 'codex'], queryFn: combatApi.codex })
export const useBattles = () => useQuery({ queryKey: [...COMBAT_KEY, 'battles'], queryFn: combatApi.battles })
/** J2 — polled so an event that starts while the app is open still shows up. */
export const useCombatEvent = () => useQuery({ queryKey: [...COMBAT_KEY, 'event'], queryFn: combatApi.event, staleTime: 60_000, refetchInterval: 5 * 60_000 })

/** After a fight or a change: combat screens, stats (class / title / passives), wallet, potions and the aura follow. */
export function useCombatRefresh() {
  const qc = useQueryClient()
  return () => {
    void qc.invalidateQueries({ queryKey: COMBAT_KEY })
    void qc.invalidateQueries({ queryKey: PROGRESS_KEY })
    void qc.invalidateQueries({ queryKey: INVENTORY_KEY })
    void qc.invalidateQueries({ queryKey: CHARACTER_KEY })
    void qc.invalidateQueries({ queryKey: ['profile'] })
  }
}

export function useCombatMutation<A, R>(fn: (arg: A) => Promise<R>, onDone?: (r: R) => void) {
  const refresh = useCombatRefresh()
  return useMutation({
    mutationFn: fn,
    onSuccess: (r) => { refresh(); onDone?.(r) },
    onError: (e) => notify({ variant: 'danger', title: translateError(e) }, 'danger'),
  })
}
