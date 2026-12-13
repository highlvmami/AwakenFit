import { api } from '../../lib/api'
import type { ChestOdds, ChestResult, EconomyBalance, EconomyDashboard, EnhanceResult, Inventory, Market, Preview } from './types'

const inv = '/api/me/inventory'

export const economyApi = {
  inventory: () => api<Inventory>(inv),
  collection: () => api<unknown>('/api/me/collection'),
  equip: (itemId: string) => api<Inventory>(`${inv}/equip`, { method: 'POST', body: { itemId } }),
  unequip: (slot: string, cosmetic: boolean) => api<Inventory>(`${inv}/unequip`, { method: 'POST', body: { slot, cosmetic } }),
  companion: (itemId: string | null) => api<Inventory>(`${inv}/companion`, { method: 'PUT', body: { itemId } }),
  showGear: (show: boolean) => api<Inventory>(`${inv}/show-gear`, { method: 'PUT', body: { show } }),
  use: (id: string) => api<Inventory>(`${inv}/${id}/use`, { method: 'POST' }),
  sell: (id: string, quantity: number) => api<Inventory>(`${inv}/${id}/sell`, { method: 'POST', body: { quantity } }),
  open: (id: string) => api<ChestResult>(`${inv}/${id}/open`, { method: 'POST' }),
  enhance: (id: string) => api<EnhanceResult>(`${inv}/${id}/enhance`, { method: 'POST' }),
  preview: (itemKey: string, enhancement = 0) => api<Preview>(`${inv}/preview`, { method: 'POST', body: { itemKey, enhancement } }),
  odds: (itemKey: string) => api<ChestOdds>(`/api/chests/${encodeURIComponent(itemKey)}/odds`),
  market: () => api<Market>('/api/market'),
  buy: (offerKey: string, count = 1) => api<Inventory>(`/api/market/${encodeURIComponent(offerKey)}/buy`, { method: 'POST', body: { count } }),
}

export const adminEconomyApi = {
  dashboard: () => api<EconomyDashboard>('/api/admin/economy/dashboard'),
  balance: () => api<EconomyBalance>('/api/admin/economy/balance'),
  factory: () => api<EconomyBalance>('/api/admin/economy/balance/defaults'),
  save: (b: EconomyBalance) => api<EconomyBalance>('/api/admin/economy/balance', { method: 'PUT', body: b }),
  inventory: (userId: string) => api<Inventory>(`/api/admin/users/${userId}/inventory`),
  give: (userId: string, itemKey: string, quantity: number, reason: string) =>
    api<Inventory>(`/api/admin/users/${userId}/inventory`, { method: 'POST', body: { itemKey, quantity, reason } }),
  remove: (userId: string, itemId: string) => api<Inventory>(`/api/admin/users/${userId}/inventory/${itemId}`, { method: 'DELETE' }),
  wallet: (userId: string, gold: number, diamonds: number, reason: string) =>
    api<Inventory>(`/api/admin/users/${userId}/wallet`, { method: 'POST', body: { gold, diamonds, reason } }),
}
