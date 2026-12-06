export type ReminderMode = 'Smart' | 'Fixed' | 'Off'
export interface AppNotification { id: string; type: string; title: string; body: string; link: string | null; createdAt: string; read: boolean }
export interface NotificationList { items: AppNotification[]; unread: number; hasMore: boolean }
export interface NotificationPreferences {
  muted: string[]; quietHours: boolean; quietFrom: number; quietUntil: number; reminder: ReminderMode; reminderHour: number; push: boolean
}
export interface NotificationPrefs {
  preferences: NotificationPreferences; types: string[]; habitHour: number | null; reminderHour: number; vapidPublicKey: string | null; streakWarningHour: number
}
export interface LocalScheduleItem { type: string; title: string; body: string; at: string; link: string | null }
export interface NotificationText { lang: string; type: string; defaultTitle: string; defaultBody: string; title: string | null; body: string | null }
export interface AdminNotifications {
  settings: Record<string, unknown> & { texts: Record<string, string> }
  texts: NotificationText[]
  stats: { last24h: number; unread: number; pushPending: number; pushSent24h: number; subscriptions: number; byType: Record<string, number> }
  pushConfigured: boolean
}
