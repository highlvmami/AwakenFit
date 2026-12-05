import { api } from '../../lib/api'
import type {
  Achievement, ActivityCalendar, AdminMotivation, Chain, ClaimBonusResult, ContentItem, ContentType, CreateGoal, Goal, MotivationBalance, SaveContent,
  Today, WeeklyReport,
} from './types'

const base = '/api/motivation'

export const questsApi = {
  today: () => api<Today>(`${base}/today`),
  claimBonus: () => api<ClaimBonusResult>(`${base}/daily-bonus`, { method: 'POST' }),
  restDay: () => api<Today>(`${base}/rest-day`, { method: 'POST' }),
  sleep: (hours: number) => api<Today>(`${base}/sleep`, { method: 'PUT', body: { hours } }),
  achievements: () => api<Achievement[]>(`${base}/achievements`),
  chains: () => api<Chain[]>(`${base}/chains`),
  goals: () => api<Goal[]>(`${base}/goals`),
  createGoal: (g: CreateGoal) => api<Goal>(`${base}/goals`, { method: 'POST', body: g }),
  cancelGoal: (id: string) => api<void>(`${base}/goals/${id}`, { method: 'DELETE' }),
  report: (week?: string) => api<WeeklyReport>(`${base}/report${week ? `?week=${week}` : ''}`),
  calendar: (days = 365) => api<ActivityCalendar>(`${base}/calendar?days=${days}`),
}

export const adminQuestsApi = {
  content: (type: ContentType) => api<ContentItem[]>(`/api/admin/content/${type}`),
  createContent: (type: ContentType, body: SaveContent) => api<ContentItem>(`/api/admin/content/${type}`, { method: 'POST', body }),
  updateContent: (type: ContentType, id: string, body: SaveContent) => api<ContentItem>(`/api/admin/content/${type}/${id}`, { method: 'PUT', body }),
  deleteContent: (type: ContentType, id: string) => api<void>(`/api/admin/content/${type}/${id}`, { method: 'DELETE' }),
  balance: () => api<MotivationBalance>('/api/admin/settings/motivation-balance'),
  balanceDefaults: () => api<MotivationBalance>('/api/admin/settings/motivation-balance/defaults'),
  saveBalance: (b: MotivationBalance) => api<MotivationBalance>('/api/admin/settings/motivation-balance', { method: 'PUT', body: b }),
  user: (id: string) => api<AdminMotivation>(`/api/admin/users/${id}/motivation`),
  clearPenalty: (id: string) => api<AdminMotivation>(`/api/admin/users/${id}/motivation/clear-penalty`, { method: 'POST' }),
  reroll: (id: string) => api<AdminMotivation>(`/api/admin/users/${id}/motivation/reroll`, { method: 'POST' }),
  grant: (id: string, body: { xp: number; gold: number; diamonds: number; reason: string | null }) =>
    api<AdminMotivation>(`/api/admin/users/${id}/motivation/grant`, { method: 'POST', body }),
  difficulty: (id: string, difficulty: number) => api<AdminMotivation>(`/api/admin/users/${id}/motivation/difficulty`, { method: 'PUT', body: { difficulty } }),
}
