import { api } from '../../lib/api'
import type { Localized } from '../training/types'
import type { UiPreferences } from '../../system-ui/prefs'

export interface UiState {
  preferences: UiPreferences; customized: boolean; onboardingCompletedAt: string | null; healthNoticeAcceptedAt: string | null
  onboardingEnabled: boolean; healthNotice: Localized
}
export interface UiDefaults { preferences: UiPreferences; onboardingEnabled: boolean; healthNotice: Localized }

export const uiApi = {
  state: () => api<UiState>('/api/me/ui'),
  save: (p: UiPreferences) => api<UiState>('/api/me/ui/preferences', { method: 'PUT', body: p }),
  completeOnboarding: () => api<UiState>('/api/me/ui/onboarding', { method: 'POST' }),
  acceptHealthNotice: () => api<UiState>('/api/me/ui/health-notice', { method: 'POST' }),
  publicDefaults: () => api<{ preferences: UiPreferences; healthNotice: Localized }>('/api/ui/defaults'),
}

export const adminUiApi = {
  get: () => api<UiDefaults>('/api/admin/settings/ui-defaults'),
  factory: () => api<UiDefaults>('/api/admin/settings/ui-defaults/defaults'),
  save: (d: UiDefaults) => api<UiDefaults>('/api/admin/settings/ui-defaults', { method: 'PUT', body: d }),
  resetOnboarding: (userId: string) => api<void>(`/api/admin/users/${userId}/reset-onboarding`, { method: 'POST' }),
}
