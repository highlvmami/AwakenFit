import { useQuery } from '@tanstack/react-query'
import { NOTIFICATIONS_KEY } from '../social/realtime'
import { notificationsApi } from './notificationsApi'

export const useUnreadNotifications = (enabled = true) =>
  useQuery({ queryKey: [...NOTIFICATIONS_KEY, 'unread'], queryFn: notificationsApi.unread, staleTime: 30_000, refetchInterval: 120_000, enabled })
export const useNotificationPrefs = () => useQuery({ queryKey: [...NOTIFICATIONS_KEY, 'prefs'], queryFn: notificationsApi.prefs })
