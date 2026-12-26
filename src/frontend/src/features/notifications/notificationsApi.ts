import { api } from '../../lib/api'
import type { AdminNotifications, LocalScheduleItem, NotificationList, NotificationPreferences, NotificationPrefs } from './types'

const n = '/api/notifications'
export const notificationsApi = {
  list: (page = 1) => api<NotificationList>(`${n}?page=${page}`),
  unread: () => api<{ count: number }>(`${n}/unread`),
  read: (ids?: string[]) => api<void>(`${n}/read`, { method: 'POST', body: { ids: ids ?? null } }),
  prefs: () => api<NotificationPrefs>(`${n}/preferences`),
  savePrefs: (p: NotificationPreferences) => api<NotificationPrefs>(`${n}/preferences`, { method: 'PUT', body: p }),
  subscribe: (endpoint: string, p256dh: string, auth: string) => api<void>(`${n}/push`, { method: 'POST', body: { endpoint, p256dh, auth } }),
  unsubscribe: (endpoint: string) => api<void>(`${n}/push?endpoint=${encodeURIComponent(endpoint)}`, { method: 'DELETE' }),
  localSchedule: () => api<LocalScheduleItem[]>(`${n}/local-schedule`),
}

export const adminNotificationsApi = {
  get: () => api<AdminNotifications>('/api/admin/social/notifications'),
  save: (s: AdminNotifications['settings']) => api<AdminNotifications>('/api/admin/social/notifications', { method: 'PUT', body: s }),
  test: (userId: string, title: string, body: string) =>
    api<{ sent: boolean }>('/api/admin/social/notifications/test', { method: 'POST', body: { userId, title, body } }),
}
