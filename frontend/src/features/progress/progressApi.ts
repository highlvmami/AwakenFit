import { api } from '../../lib/api'
import type { BodyStatus, GameBalance, PersonalRecord, Profile, ProfileVisibility, Progress, StatDetail } from './types'

export const progressApi = {
  progress: () => api<Progress>('/api/me/progress'),
  allocate: (points: Record<string, number>) => api<Progress>('/api/me/progress/allocate', { method: 'POST', body: { points } }),
  acknowledgeLevel: (level: number) => api<Progress>('/api/me/progress/acknowledge-level', { method: 'POST', body: { level } }),
  stat: (code: string) => api<StatDetail>(`/api/me/progress/stats/${code}`),
  records: () => api<PersonalRecord[]>('/api/me/records'),
  body: () => api<BodyStatus>('/api/me/body'),
  reset: (mode: 'GameOnly' | 'Everything', confirmUserName: string) =>
    api<void>('/api/me/progress/reset', { method: 'POST', body: { mode, confirmUserName } }),
  profile: () => api<Profile>('/api/me/profile'),
  saveProfile: (p: { bio: string | null; favoriteSportIds: string[]; visibility: ProfileVisibility }) =>
    api<Profile>('/api/me/profile', { method: 'PUT', body: p }),
  uploadAvatar: (blob: Blob) => {
    const form = new FormData()
    form.append('file', blob, 'avatar.jpg')
    return api<Profile>('/api/me/profile/avatar', { method: 'POST', body: form })
  },
  removeAvatar: () => api<Profile>('/api/me/profile/avatar', { method: 'DELETE' }),
  changePassword: (currentPassword: string, newPassword: string) =>
    api<void>('/api/me/password', { method: 'POST', body: { currentPassword, newPassword } }),
}

export const adminProgressApi = {
  progress: (userId: string) => api<Progress>(`/api/admin/users/${userId}/progress`),
  update: (userId: string, body: { totalXp?: number; trainingStats?: Record<string, number>; bonusPoints?: number; reason: string }) =>
    api<Progress>(`/api/admin/users/${userId}/progress`, { method: 'PUT', body }),
  reset: (userId: string) => api<Progress>(`/api/admin/users/${userId}/reset-progress`, { method: 'POST' }),
  temporaryPassword: (userId: string) => api<{ password: string }>(`/api/admin/users/${userId}/temporary-password`, { method: 'POST' }),
  balance: () => api<GameBalance>('/api/admin/settings/game-balance'),
  balanceDefaults: () => api<GameBalance>('/api/admin/settings/game-balance/defaults'),
  saveBalance: (b: GameBalance) => api<GameBalance>('/api/admin/settings/game-balance', { method: 'PUT', body: b }),
}
