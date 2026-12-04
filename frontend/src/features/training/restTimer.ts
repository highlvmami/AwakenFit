import { create } from 'zustand'

/**
 * I1 — rest timer. Stores an absolute end time, so it stays correct when the screen locks or the tab
 * sleeps; the UI just renders `endsAt - now`. Native builds also schedule a local notification.
 */
interface RestTimerState {
  endsAt: number | null
  durationSeconds: number
  label: string | null
  start: (seconds: number, label?: string | null, now?: number) => void
  add: (seconds: number) => void
  stop: () => void
}

export const useRestTimer = create<RestTimerState>((set, get) => ({
  endsAt: null,
  durationSeconds: 0,
  label: null,
  start: (seconds, label = null, now = Date.now()) => {
    const s = Math.max(0, Math.min(900, Math.round(seconds)))
    set({ endsAt: now + s * 1000, durationSeconds: s, label })
    void scheduleNotification(s, label)
  },
  add: (seconds) => {
    const { endsAt, durationSeconds, label } = get()
    if (endsAt == null) return
    const next = Math.max(Date.now(), endsAt + seconds * 1000)
    set({ endsAt: next, durationSeconds: Math.max(0, durationSeconds + seconds) })
    void scheduleNotification(Math.round((next - Date.now()) / 1000), label)
  },
  stop: () => {
    set({ endsAt: null, durationSeconds: 0, label: null })
    void cancelNotification()
  },
}))

export function remainingSeconds(endsAt: number | null, now = Date.now()): number {
  if (endsAt == null) return 0
  return Math.max(0, Math.ceil((endsAt - now) / 1000))
}

/** Rest for an exercise: personal override > exercise default > personal default. */
export function restFor(exerciseId: string, exerciseDefault: number | undefined, overrides: Record<string, number>, personalDefault: number) {
  return overrides[exerciseId] ?? exerciseDefault ?? personalDefault
}

const NOTIFICATION_ID = 4101

async function native() {
  const { Capacitor } = await import('@capacitor/core')
  if (!Capacitor.isNativePlatform()) return null
  const { LocalNotifications } = await import('@capacitor/local-notifications')
  return LocalNotifications
}

async function scheduleNotification(seconds: number, label: string | null) {
  try {
    const ln = await native()
    if (!ln || seconds <= 0) return
    if ((await ln.checkPermissions()).display !== 'granted' && (await ln.requestPermissions()).display !== 'granted') return
    await ln.cancel({ notifications: [{ id: NOTIFICATION_ID }] })
    const { default: i18n } = await import('../../i18n')
    await ln.schedule({
      notifications: [{
        id: NOTIFICATION_ID,
        title: i18n.t('training.rest.doneTitle'),
        body: label ? i18n.t('training.rest.doneBodyFor', { name: label }) : i18n.t('training.rest.doneBody'),
        schedule: { at: new Date(Date.now() + seconds * 1000), allowWhileIdle: true },
      }],
    })
  } catch {
    /* notifications are a convenience; the in-app timer still works */
  }
}

async function cancelNotification() {
  try {
    await (await native())?.cancel({ notifications: [{ id: NOTIFICATION_ID }] })
  } catch {
    /* ignore */
  }
}

/** In-app signal when time is up: vibration + short beep (respects user settings). */
export function signalRestDone(opts: { sound: boolean; vibration: boolean }) {
  if (opts.vibration) navigator.vibrate?.([200, 100, 200])
  if (!opts.sound) return
  try {
    const Ctx = window.AudioContext ?? (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext
    if (!Ctx) return
    const ctx = new Ctx()
    const osc = ctx.createOscillator()
    const gain = ctx.createGain()
    osc.frequency.value = 880
    gain.gain.setValueAtTime(0.15, ctx.currentTime)
    gain.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + 0.6)
    osc.connect(gain).connect(ctx.destination)
    osc.start()
    osc.stop(ctx.currentTime + 0.6)
    osc.onended = () => void ctx.close()
  } catch {
    /* audio blocked */
  }
}
