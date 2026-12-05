import { create } from 'zustand'
import type { SystemVariant } from './SystemWindow'
import { playSound, type SoundEffect } from './sound'

export interface SystemNotification {
  id: number
  title: string
  message?: string
  variant: SystemVariant
  /** ms; 0 = stays until dismissed */
  duration: number
}

interface NotificationState {
  items: SystemNotification[]
  push: (n: Omit<SystemNotification, 'id' | 'duration' | 'variant'> & Partial<Pick<SystemNotification, 'duration' | 'variant'>>) => number
  dismiss: (id: number) => void
}

let nextId = 1

/** Queue of small System notifications (toasts). Use `notify()` from anywhere, including non-React code. */
export const useNotificationStore = create<NotificationState>((set) => ({
  items: [],
  push: (n) => {
    const id = nextId++
    set((s) => ({ items: [...s.items.slice(-3), { id, variant: 'info', duration: 4500, ...n }] }))
    return id
  },
  dismiss: (id) => set((s) => ({ items: s.items.filter((i) => i.id !== id) })),
}))

/** Shows a toast and plays the matching G5 sound (pass `false` for silence or another effect to override). */
export const notify = (n: Parameters<NotificationState['push']>[0], sound?: SoundEffect | false) => {
  if (sound !== false) playSound(sound ?? (n.variant && n.variant !== 'info' ? n.variant : 'notify'))
  return useNotificationStore.getState().push(n)
}
