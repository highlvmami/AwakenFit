import { Glyph } from '../../system-ui/Glyph'
import { useQueryClient } from '@tanstack/react-query'
import { useEffect } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate } from 'react-router-dom'
import { isNative } from '../../app/config'
import { notify } from '../../system-ui/notificationStore'
import { useAuthStore } from '../auth/authStore'
import { useUnreadNotifications } from '../notifications/hooks'
import { syncLocalNotifications } from '../notifications/push'
import { useChatInfo } from './hooks'
import { onLiveNotification, startRealtime, stopRealtime } from './realtime'

/** Keeps the realtime connection, live toasts and (in the APK) the local reminder schedule running while signed in. */
export function SocialRuntime() {
  const qc = useQueryClient()
  const navigate = useNavigate()
  const signedIn = useAuthStore((s) => !!s.user && !s.user.mustChangePassword)
  useEffect(() => {
    if (!signedIn) return
    void startRealtime(qc)
    return () => { void stopRealtime() }
  }, [signedIn, qc])
  useEffect(() => onLiveNotification((n) => notify({ title: n.title, message: n.body, variant: n.type === 'streak-danger' || n.type === 'penalty' ? 'warning' : 'info' })), [])
  useEffect(() => {
    if (!signedIn || !isNative()) return
    let remove: (() => void) | undefined
    void syncLocalNotifications().catch(() => undefined)
    void (async () => {
      const { App } = await import('@capacitor/app')
      const { LocalNotifications } = await import('@capacitor/local-notifications')
      const a = await App.addListener('resume', () => void syncLocalNotifications().catch(() => undefined))
      const b = await LocalNotifications.addListener('localNotificationActionPerformed', (e) => {
        const link = (e.notification.extra as { link?: string } | undefined)?.link
        if (link) navigate(link)
      })
      remove = () => { void a.remove(); void b.remove() }
    })()
    return () => remove?.()
  }, [signedIn, navigate])
  return null
}

/** Header icons: notification bell and chat with unread counts. */
export function SocialBadges() {
  const { t } = useTranslation()
  const notes = useUnreadNotifications().data?.count ?? 0
  const chat = useChatInfo().data?.unread ?? 0
  const badge = (n: number) => n > 0 && (
    <span className="absolute -top-1.5 -right-2 min-w-4 rounded-full bg-red-500 px-1 text-center text-[10px] leading-4 font-bold text-white">{n > 99 ? '99+' : n}</span>
  )
  return (
    <span className="flex items-center gap-3">
      <Link to="/chat" className="relative text-lg" aria-label={t('social.badges.chat', { count: chat })}><Glyph e="💬" />{badge(chat)}</Link>
      <Link to="/notifications" className="relative text-lg" aria-label={t('social.badges.notifications', { count: notes })}><Glyph e="🔔" />{badge(notes)}</Link>
    </span>
  )
}
