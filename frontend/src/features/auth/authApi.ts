import { api } from '../../lib/api'
import type { AuthResponse, User } from './authStore'

export const authApi = {
  login: (login: string, password: string) =>
    api<AuthResponse>('/api/auth/login', { method: 'POST', body: { login, password }, noRefresh: true }),
  register: (body: { email: string; userName: string; password: string; inviteCode?: string | null; acceptPrivacy: boolean; language: string }) =>
    api<AuthResponse>('/api/auth/register', { method: 'POST', body, noRefresh: true }),
  logout: () => api<void>('/api/auth/logout', { method: 'POST', body: {}, noRefresh: true }),
  me: () => api<User>('/api/auth/me'),
}
