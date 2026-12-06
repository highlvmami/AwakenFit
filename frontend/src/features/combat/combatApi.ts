import { api } from '../../lib/api'
import type {
  AdminCombat, AdminCombatUpdate, Battle, BattleSummary, Classes, Codex, CombatBalance, CombatDashboard, CombatEventInfo, CombatOverview,
  SimulateRequest, Simulation, SkillTree, Titles,
} from './types'

const c = '/api/combat'

export const combatApi = {
  overview: () => api<CombatOverview>(`${c}/overview`),
  enterGate: (key: string) => api<Battle>(`${c}/gates/${encodeURIComponent(key)}/enter`, { method: 'POST' }),
  fightBoss: () => api<Battle>(`${c}/boss/fight`, { method: 'POST' }),
  exam: () => api<Battle>(`${c}/exam`, { method: 'POST' }),
  battles: () => api<BattleSummary[]>(`${c}/battles`),
  battle: (id: string) => api<Battle>(`${c}/battles/${id}`),
  classes: () => api<Classes>(`${c}/classes`),
  awaken: (classKey: string) => api<Classes>(`${c}/awaken`, { method: 'POST', body: { classKey } }),
  skills: () => api<SkillTree>(`${c}/skills`),
  learn: (key: string) => api<SkillTree>(`${c}/skills/${encodeURIComponent(key)}/learn`, { method: 'POST' }),
  equip: (skills: string[]) => api<SkillTree>(`${c}/skills/equipped`, { method: 'PUT', body: { skills } }),
  titles: () => api<Titles>(`${c}/titles`),
  setTitle: (key: string | null) => api<Titles>(`${c}/title`, { method: 'PUT', body: { key } }),
  codex: () => api<Codex>(`${c}/codex`),
  event: () => api<CombatEventInfo | null>(`${c}/event`),
  eventSeen: () => api<CombatEventInfo | null>(`${c}/event/seen`, { method: 'POST' }),
}

export const adminCombatApi = {
  dashboard: () => api<CombatDashboard>('/api/admin/combat/dashboard'),
  balance: () => api<CombatBalance>('/api/admin/combat/balance'),
  factory: () => api<CombatBalance>('/api/admin/combat/balance/defaults'),
  save: (b: CombatBalance) => api<CombatBalance>('/api/admin/combat/balance', { method: 'PUT', body: b }),
  simulate: (r: SimulateRequest) => api<Simulation>('/api/admin/combat/simulate', { method: 'POST', body: r }),
  user: (id: string) => api<AdminCombat>(`/api/admin/users/${id}/combat`),
  update: (id: string, r: AdminCombatUpdate) => api<AdminCombat>(`/api/admin/users/${id}/combat`, { method: 'PUT', body: r }),
}
