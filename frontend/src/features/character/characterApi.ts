import { api } from '../../lib/api'
import type { Character, CharacterAppearance, CharacterVisualSettings, Showcase } from './types'

export const characterApi = {
  get: () => api<Character>('/api/me/character'),
  save: (appearance: CharacterAppearance) => api<Character>('/api/me/character', { method: 'PUT', body: appearance }),
  saveLook: (slot: number, name: string) => api<Character>(`/api/me/character/looks/${slot}`, { method: 'PUT', body: { name } }),
  applyLook: (slot: number) => api<Character>(`/api/me/character/looks/${slot}/apply`, { method: 'POST' }),
  deleteLook: (slot: number) => api<Character>(`/api/me/character/looks/${slot}`, { method: 'DELETE' }),
  showcase: (userName: string) => api<Showcase>(`/api/characters/${encodeURIComponent(userName)}`),
}

export const adminCharacterApi = {
  settings: () => api<CharacterVisualSettings>('/api/admin/settings/character-visuals'),
  factory: () => api<CharacterVisualSettings>('/api/admin/settings/character-visuals/defaults'),
  save: (s: CharacterVisualSettings) => api<CharacterVisualSettings>('/api/admin/settings/character-visuals', { method: 'PUT', body: s }),
  user: (id: string) => api<Character>(`/api/admin/users/${id}/character`),
  reset: (id: string) => api<void>(`/api/admin/users/${id}/character/reset`, { method: 'POST' }),
}
