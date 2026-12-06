import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { notify } from '../../system-ui/notificationStore'
import { translateError } from '../../lib/apiError'
import { CHARACTER_KEY } from '../character/hooks'
import { PROGRESS_KEY } from '../progress/hooks'
import { economyApi } from './economyApi'
import type { Inventory } from './types'

export const INVENTORY_KEY = ['inventory'] as const
export const MARKET_KEY = ['market'] as const

export function useInventory() {
  return useQuery({ queryKey: INVENTORY_KEY, queryFn: economyApi.inventory, staleTime: 15_000 })
}

export function useMarket() {
  return useQuery({ queryKey: MARKET_KEY, queryFn: economyApi.market, staleTime: 15_000 })
}

/** After any inventory change: the wallet (progress), gear stats, the 3D look and the market's "owned" flags follow. */
export function useEconomyRefresh() {
  const qc = useQueryClient()
  return (inv?: Inventory) => {
    if (inv) qc.setQueryData(INVENTORY_KEY, inv)
    void qc.invalidateQueries({ queryKey: PROGRESS_KEY })
    void qc.invalidateQueries({ queryKey: CHARACTER_KEY })
    void qc.invalidateQueries({ queryKey: MARKET_KEY })
    void qc.invalidateQueries({ queryKey: ['profile'] })
  }
}

/** Mutation that returns the whole inventory; errors are shown as a system notification. */
export function useInventoryMutation<T>(fn: (arg: T) => Promise<Inventory>, onDone?: (inv: Inventory) => void) {
  const refresh = useEconomyRefresh()
  return useMutation({
    mutationFn: fn,
    onSuccess: (inv) => { refresh(inv); onDone?.(inv) },
    onError: (e) => notify({ variant: 'danger', title: translateError(e) }, 'danger'),
  })
}
