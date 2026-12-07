import { api, apiBlob } from '../../lib/api'
import type { AuthResponse, User } from '../auth/authStore'

// ------------------------------------------------------------------------------------------------ shared

export interface Localized { tr: string; en?: string | null }
export interface Paged<T> { items: T[]; page: number; pageSize: number; totalCount: number }
export type JobStatus = 'Scheduled' | 'Running' | 'Done' | 'Cancelled'

export interface Audience {
  minLevel?: number | null
  maxLevel?: number | null
  schoolId?: string | null
  cityId?: string | null
  language?: 'tr' | 'en' | null
  activeWithinDays?: number | null
  userIds?: string[]
}

// ------------------------------------------------------------------------------------------------ P1 announcements

export interface UserAnnouncement { id: string; title: string; body: string; link: string | null; sentAt: string; visibleUntil: string }

export interface Announcement {
  id: string; title: Localized; body: Localized; link: string | null; push: boolean; audience: Audience; status: JobStatus
  scheduledAt: string | null; visibleUntil: string; startedAt: string | null; completedAt: string | null; processed: number; recipients: number
  dismissed: number; createdBy: string; createdAt: string
}

export interface AnnouncementRequest {
  title: Localized; body: Localized; link: string | null; push: boolean; audience: Audience; scheduledAt: string | null; visibleUntil: string | null
}

export interface AudiencePreview { matching: number; checked: number; exact: boolean; sample: string[] }

// ------------------------------------------------------------------------------------------------ bulk grants, sanctions, stats

export interface BulkGrant {
  id: string; gold: number; diamonds: number; itemKey: string | null; itemQuantity: number; reason: string; notify: boolean; message: Localized | null
  audience: Audience; status: JobStatus; scheduledAt: string | null; startedAt: string | null; completedAt: string | null; processed: number
  recipients: number; createdBy: string; createdAt: string
}

export interface BulkGrantRequest {
  gold: number; diamonds: number; itemKey: string | null; quantity: number; reason: string; notify: boolean; message: Localized | null
  audience: Audience; scheduledAt: string | null
}

export type SanctionKind = 'Suspend' | 'Ban'
export interface Sanction {
  id: string; userId: string; kind: SanctionKind; reason: string; until: string | null; active: boolean; createdBy: string; createdAt: string
  liftedAt: string | null; liftedBy: string | null
}

export interface StatsDay { day: string; newUsers: number; trainers: number; workouts: number; minutes: number }
export interface PopularSport { sportId: string; key: string; name: Localized; icon: string; workouts: number; users: number; minutes: number }
export interface AdminStats {
  totalUsers: number; dailyActiveUsers: number; weeklyActiveUsers: number; monthlyActiveUsers: number; suspended: number; banned: number
  openTickets: number; days: StatsDay[]; popularSports: PopularSport[]; languages: Record<string, number>
}

export interface BackupStatus {
  mode: 'directory' | 'external' | string; retentionDays: number; schedule: string; lastBackupAt: string | null; healthy: boolean | null
  files: { name: string; sizeBytes: number; createdAt: string }[]
}

export interface ViewAs { accessToken: string; expiresAt: string; userId: string; userName: string; readOnly: boolean }
export interface ViewAsStatus { active: boolean; viewerId: string | null; viewerName: string | null; userId: string | null; userName: string | null; expiresAt: string | null }

export interface AdminDeletion {
  id: string; userId: string; userName: string | null; requestedAt: string; scheduledFor: string; cancelledAt: string | null; completedAt: string | null
  reason: string | null
}

export interface DemoStatus { enabled: boolean; ready: boolean; userName: string; createdAt: string | null; workouts: number; level: number }

// ------------------------------------------------------------------------------------------------ P4 support

export type TicketKind = 'Bug' | 'Suggestion' | 'Other'
export type TicketStatus = 'Open' | 'InReview' | 'Solved'
export interface TicketSummary {
  id: string; kind: TicketKind; subject: string; status: TicketStatus; unread: boolean; hasScreenshot: boolean; messages: number; createdAt: string
  updatedAt: string; userId: string; userName: string
}
export interface TicketMessage { id: string; fromStaff: boolean; author: string; body: string; createdAt: string }
export interface Ticket {
  id: string; kind: TicketKind; subject: string; status: TicketStatus; hasScreenshot: boolean; page: string | null; appVersion: string | null
  platform: string | null; createdAt: string; updatedAt: string; userId: string; userName: string; messages: TicketMessage[]
}

// ------------------------------------------------------------------------------------------------ G8

export interface DeletionStatus { pending: boolean; requestedAt: string | null; scheduledFor: string | null; graceDays: number }

/** Admin-ops settings (key "admin-ops"); edited as JSON in the admin panel. */
export type AdminOpsSettings = Record<string, unknown>

const qs = (o: Record<string, string | number | boolean | null | undefined>) =>
  Object.entries(o).filter(([, v]) => v !== undefined && v !== null && v !== '').map(([k, v]) => `${k}=${encodeURIComponent(String(v))}`).join('&')

export const opsApi = {
  announcements: () => api<UserAnnouncement[]>('/api/announcements'),
  dismiss: (id: string) => api<void>(`/api/announcements/${id}/dismiss`, { method: 'POST' }),
  viewAs: () => api<ViewAsStatus>('/api/view-as'),

  tickets: () => api<TicketSummary[]>('/api/support/tickets'),
  ticket: (id: string) => api<Ticket>(`/api/support/tickets/${id}`),
  createTicket: (form: FormData) => api<Ticket>('/api/support/tickets', { method: 'POST', body: form }),
  replyTicket: (id: string, body: string) => api<Ticket>(`/api/support/tickets/${id}/reply`, { method: 'POST', body: { body } }),
  screenshot: (id: string) => apiBlob(`/api/support/tickets/${id}/screenshot`),

  googleConfig: () => api<{ clientId: string | null }>('/api/auth/google/config'),
  googleLogin: (body: { idToken: string; acceptPrivacy?: boolean; language?: string }) =>
    api<AuthResponse>('/api/auth/google', { method: 'POST', body, noRefresh: true }),
  demoAvailable: () => api<{ enabled: boolean }>('/api/auth/demo', { noRefresh: true }),
  demoLogin: () => api<AuthResponse>('/api/auth/demo', { method: 'POST', noRefresh: true }),
  linkGoogle: (idToken: string) => api<User>('/api/me/google', { method: 'POST', body: { idToken } }),
  unlinkGoogle: () => api<User>('/api/me/google', { method: 'DELETE' }),
  setPassword: (newPassword: string) => api<User>('/api/me/password/set', { method: 'POST', body: { newPassword } }),
  chooseUserName: (userName: string) => api<User>('/api/me/username', { method: 'PUT', body: { userName } }),
  exportData: () => apiBlob('/api/me/export'),
  deletion: () => api<DeletionStatus>('/api/me/deletion'),
  requestDeletion: (body: { password?: string; confirmUserName?: string; reason?: string }) =>
    api<DeletionStatus>('/api/me/deletion', { method: 'POST', body }),
  cancelDeletion: () => api<DeletionStatus>('/api/me/deletion', { method: 'DELETE' }),
}

export const adminOpsApi = {
  stats: (days: number) => api<AdminStats>(`/api/admin/stats?days=${days}`),
  settings: () => api<AdminOpsSettings>('/api/admin/settings/admin-ops'),
  settingsDefaults: () => api<AdminOpsSettings>('/api/admin/settings/admin-ops/defaults'),
  saveSettings: (s: AdminOpsSettings) => api<AdminOpsSettings>('/api/admin/settings/admin-ops', { method: 'PUT', body: s }),

  announcements: (page: number) => api<Paged<Announcement>>(`/api/admin/announcements?page=${page}`),
  createAnnouncement: (r: AnnouncementRequest) => api<Announcement>('/api/admin/announcements', { method: 'POST', body: r }),
  updateAnnouncement: (id: string, r: AnnouncementRequest) => api<Announcement>(`/api/admin/announcements/${id}`, { method: 'PUT', body: r }),
  cancelAnnouncement: (id: string) => api<Announcement>(`/api/admin/announcements/${id}/cancel`, { method: 'POST' }),
  preview: (a: Audience) => api<AudiencePreview>('/api/admin/audience/preview', { method: 'POST', body: a }),

  grants: (page: number) => api<Paged<BulkGrant>>(`/api/admin/bulk-grants?page=${page}`),
  createGrant: (r: BulkGrantRequest) => api<BulkGrant>('/api/admin/bulk-grants', { method: 'POST', body: r }),
  cancelGrant: (id: string) => api<BulkGrant>(`/api/admin/bulk-grants/${id}/cancel`, { method: 'POST' }),

  sanctions: (userId: string) => api<Sanction[]>(`/api/admin/users/${userId}/sanctions`),
  sanction: (userId: string, body: { kind: SanctionKind; reason: string; days?: number | null; until?: string | null }) =>
    api<Sanction>(`/api/admin/users/${userId}/sanctions`, { method: 'POST', body }),
  lift: (userId: string) => api<Sanction | null>(`/api/admin/users/${userId}/sanctions`, { method: 'DELETE' }),
  viewAs: (userId: string, reason: string) => api<ViewAs>(`/api/admin/users/${userId}/view-as`, { method: 'POST', body: { reason } }),

  tickets: (q: { status?: TicketStatus | ''; kind?: TicketKind | ''; search?: string; page: number }) =>
    api<Paged<TicketSummary>>(`/api/admin/support?${qs(q)}`),
  ticket: (id: string) => api<Ticket>(`/api/admin/support/${id}`),
  reply: (id: string, body: string) => api<Ticket>(`/api/admin/support/${id}/reply`, { method: 'POST', body: { body } }),
  setStatus: (id: string, status: TicketStatus) => api<Ticket>(`/api/admin/support/${id}/status`, { method: 'PUT', body: { status } }),
  screenshot: (id: string) => apiBlob(`/api/admin/support/${id}/screenshot`),

  backups: () => api<BackupStatus>('/api/admin/backups'),
  deletions: (pendingOnly: boolean, page: number) => api<Paged<AdminDeletion>>(`/api/admin/deletions?pendingOnly=${pendingOnly}&page=${page}`),
  demo: () => api<DemoStatus>('/api/admin/demo'),
  resetDemo: () => api<DemoStatus>('/api/admin/demo/reset', { method: 'POST' }),
}
