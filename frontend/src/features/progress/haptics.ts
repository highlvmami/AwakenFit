import { Capacitor } from '@capacitor/core'
import { create } from 'zustand'
import { persist } from 'zustand/middleware'

/** M1 — haptic feedback, a different pattern per event. Can be turned off in settings. */
export type HapticEvent = 'levelUp' | 'quest' | 'crit' | 'chest' | 'tap' | 'record'

const PATTERNS: Record<HapticEvent, number[]> = {
  levelUp: [80, 60, 80, 60, 300],
  quest: [60, 40, 120],
  record: [40, 40, 40, 40, 200],
  crit: [150],
  chest: [30, 30, 30, 30, 30, 30, 250],
  tap: [15],
}

interface PrefsState { haptics: boolean; setHaptics: (on: boolean) => void }

export const usePrefsStore = create<PrefsState>()(persist((set) => ({
  haptics: true,
  setHaptics: (haptics) => set({ haptics }),
}), { name: 'af.prefs' }))

export async function haptic(event: HapticEvent): Promise<void> {
  if (!usePrefsStore.getState().haptics) return
  const pattern = PATTERNS[event]
  try {
    if (Capacitor.isNativePlatform()) {
      // Native: the Haptics plugin works even where WebView vibration is blocked.
      const { Haptics } = await import('@capacitor/haptics')
      await Haptics.vibrate({ duration: pattern.reduce((a, b, i) => (i % 2 === 0 ? a + b : a), 0) })
      return
    }
    navigator.vibrate?.(pattern)
  } catch {
    /* haptics are best effort */
  }
}

export const hapticPattern = (event: HapticEvent) => PATTERNS[event]
