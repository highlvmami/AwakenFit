import { api } from '../../lib/api'

export interface Paged<T> { items: T[]; page: number; pageSize: number; totalCount: number }
export interface Dashboard { totalUsers: number; newUsersLast7Days: number; activeSessions: number; errorsLast24Hours: number; maintenanceEnabled: boolean; webVersion: string; latestNativeVersion: string }
export interface AdminUser {
  id: string; userName: string; email: string; roles: string[]; createdAt: string; lockoutEnd: string | null; activeSessions: number
  /** Stage 13 — active suspension or ban. */
  sanction?: 'Suspend' | 'Ban' | null; sanctionUntil?: string | null
}
export interface AuditEntry { id: number; createdAt: string; actorUserId: string | null; actorName: string; action: string; entityType: string; entityId: string | null; oldValue: string | null; newValue: string | null; ipAddress: string | null }
export interface FeatureFlag { id: string; key: string; description: string; enabled: boolean; rolloutPercent: number; allowedRoles: string[]; allowedUserIds: string[]; updatedAt: string }
export type FlagInput = Omit<FeatureFlag, 'id' | 'updatedAt'>
export interface VersionInfoInput { webVersion: string; minNativeVersion: string; latestNativeVersion: string; apkUrl: string | null; apkSha256: string | null; changelog: string }
export interface Maintenance { enabled: boolean; message: string | null; estimatedEndAt: string | null; updatedAt?: string }
export interface ErrorEntry { id: number; createdAt: string; source: string; message: string; stackTrace: string | null; path: string | null; traceId: string | null; userId: string | null; appVersion: string | null; userAgent: string | null }

const qs = (params: Record<string, string | number | undefined>) =>
  new URLSearchParams(Object.entries(params).filter(([, v]) => v !== undefined && v !== '').map(([k, v]) => [k, String(v)])).toString()

export const adminApi = {
  dashboard: () => api<Dashboard>('/api/admin/dashboard'),
  users: (p: { search?: string; page: number }) => api<Paged<AdminUser>>(`/api/admin/users?${qs({ ...p, pageSize: 20 })}`),
  setRoles: (id: string, roles: string[]) => api<AdminUser>(`/api/admin/users/${id}/roles`, { method: 'PUT', body: { roles } }),
  revokeUserSessions: (id: string) => api<{ revoked: number }>(`/api/admin/users/${id}/sessions`, { method: 'DELETE' }),
  audit: (p: { action?: string; page: number }) => api<Paged<AuditEntry>>(`/api/admin/audit-logs?${qs({ ...p, pageSize: 25 })}`),
  flags: () => api<FeatureFlag[]>('/api/admin/feature-flags'),
  createFlag: (f: FlagInput) => api<FeatureFlag>('/api/admin/feature-flags', { method: 'POST', body: f }),
  updateFlag: (f: FlagInput) => api<FeatureFlag>(`/api/admin/feature-flags/${encodeURIComponent(f.key)}`, { method: 'PUT', body: f }),
  deleteFlag: (key: string) => api<void>(`/api/admin/feature-flags/${encodeURIComponent(key)}`, { method: 'DELETE' }),
  version: () => api<VersionInfoInput>('/api/admin/version'),
  updateVersion: (v: VersionInfoInput) => api<VersionInfoInput>('/api/admin/version', { method: 'PUT', body: v }),
  maintenance: () => api<Maintenance>('/api/admin/maintenance'),
  setMaintenance: (m: Maintenance) => api<Maintenance>('/api/admin/maintenance', { method: 'PUT', body: m }),
  errors: (p: { source?: string; page: number }) => api<Paged<ErrorEntry>>(`/api/admin/errors?${qs({ ...p, pageSize: 25 })}`),
}
