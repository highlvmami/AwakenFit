import { create } from 'zustand'

export interface User {
  id: string
  userName: string
  email: string
  roles: string[]
  emailConfirmed: boolean
  mustChangePassword: boolean
  preferredLanguage: string
  createdAt: string
  /** Stage 14 — G7/G8/R1 account state. */
  hasPassword?: boolean
  googleLinked?: boolean
  needsUserName?: boolean
  deletionScheduledFor?: string | null
  isDemo?: boolean
}

export interface AuthResponse {
  accessToken: string
  accessTokenExpiresAt: string
  refreshToken: string
  refreshTokenExpiresAt: string
  sessionId: string
  user: User
}

interface AuthState {
  /** Kept in memory only. The refresh token lives in an HttpOnly cookie the page cannot read. */
  accessToken: string | null
  sessionId: string | null
  user: User | null
  setSession: (auth: AuthResponse) => void
  setUser: (user: User) => void
  clear: () => void
}

export const useAuthStore = create<AuthState>((set) => ({
  accessToken: null,
  sessionId: null,
  user: null,
  setSession: (auth) => set({ accessToken: auth.accessToken, sessionId: auth.sessionId, user: auth.user }),
  setUser: (user) => set({ user }),
  clear: () => set({ accessToken: null, sessionId: null, user: null }),
}))

export const hasRole = (user: User | null, role: string) => !!user?.roles.includes(role)
export const isStaff = (user: User | null) => hasRole(user, 'Admin') || hasRole(user, 'Moderator')
