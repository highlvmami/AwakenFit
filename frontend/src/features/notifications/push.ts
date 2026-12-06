import { isNative } from '../../app/config'
import { notificationsApi } from './notificationsApi'

/** VAPID keys travel base64url; PushManager wants the raw bytes. */
export function urlBase64ToUint8Array(base64: string): Uint8Array<ArrayBuffer> {
  const padded = (base64 + '='.repeat((4 - (base64.length % 4)) % 4)).replace(/-/g, '+').replace(/_/g, '/')
  const raw = atob(padded)
  const out = new Uint8Array(new ArrayBuffer(raw.length))
  for (let i = 0; i < raw.length; i++) out[i] = raw.charCodeAt(i)
  return out
}

const b64url = (buf: ArrayBuffer | null) => {
  if (!buf) return ''
  let s = ''
  new Uint8Array(buf).forEach((b) => { s += String.fromCharCode(b) })
  return btoa(s).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '')
}

export const pushSupported = () =>
  !isNative() && typeof window !== 'undefined' && 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window

/** Asks for permission and registers this browser for Web Push. Returns false when the user said no. */
export async function enableWebPush(vapidPublicKey: string): Promise<boolean> {
  if (!pushSupported()) return false
  const permission = await Notification.requestPermission()
  if (permission !== 'granted') return false
  const reg = await navigator.serviceWorker.ready
  let sub = await reg.pushManager.getSubscription()
  if (!sub) sub = await reg.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: urlBase64ToUint8Array(vapidPublicKey) })
  await notificationsApi.subscribe(sub.endpoint, b64url(sub.getKey('p256dh')), b64url(sub.getKey('auth')))
  return true
}

export async function disableWebPush() {
  if (!pushSupported()) return
  const reg = await navigator.serviceWorker.getRegistration()
  const sub = await reg?.pushManager.getSubscription()
  if (!sub) return
  await notificationsApi.unsubscribe(sub.endpoint).catch(() => undefined)
  await sub.unsubscribe().catch(() => undefined)
}

export async function webPushActive(): Promise<boolean> {
  if (!pushSupported() || Notification.permission !== 'granted') return false
  const reg = await navigator.serviceWorker.getRegistration()
  return !!(await reg?.pushManager.getSubscription())
}

/** Ids 9000+ belong to these reminders (the rest timer uses small ids). */
export const LOCAL_ID_BASE = 9000

/** Stable numeric id per scheduled item, so re-scheduling replaces instead of duplicating. */
export const localId = (index: number) => LOCAL_ID_BASE + index

/**
 * APK — the phone has no push service, so the server computes the next reminders (streak, daily reminder, weekly summary)
 * and the app schedules them as local notifications. Called on start and when the app comes back to the foreground.
 */
export async function syncLocalNotifications() {
  if (!isNative()) return
  const { LocalNotifications } = await import('@capacitor/local-notifications')
  const perm = await LocalNotifications.checkPermissions()
  if (perm.display !== 'granted') {
    const asked = await LocalNotifications.requestPermissions()
    if (asked.display !== 'granted') return
  }
  const items = await notificationsApi.localSchedule()
  const pending = await LocalNotifications.getPending()
  const ours = pending.notifications.filter((n) => n.id >= LOCAL_ID_BASE)
  if (ours.length) await LocalNotifications.cancel({ notifications: ours.map((n) => ({ id: n.id })) })
  const now = Date.now()
  const future = items.filter((i) => Date.parse(i.at) > now)
  if (!future.length) return
  await LocalNotifications.schedule({
    notifications: future.map((i, idx) => ({
      id: localId(idx), title: i.title, body: i.body, schedule: { at: new Date(i.at), allowWhileIdle: true }, extra: { link: i.link },
    })),
  })
}
