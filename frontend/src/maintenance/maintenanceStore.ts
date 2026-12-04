import { create } from 'zustand'

interface MaintenanceState {
  active: boolean
  message: string | null
  estimatedEndAt: string | null
  enter: (info: { message: string | null; estimatedEndAt: string | null }) => void
  exit: () => void
}

/** O5 — set when the server answers 503 MAINTENANCE or /api/system/status reports it. */
export const useMaintenanceStore = create<MaintenanceState>((set) => ({
  active: false,
  message: null,
  estimatedEndAt: null,
  enter: ({ message, estimatedEndAt }) => set({ active: true, message, estimatedEndAt }),
  exit: () => set({ active: false, message: null, estimatedEndAt: null }),
}))

/** Reads /api/system/status (always reachable, even during maintenance). */
export async function fetchMaintenanceStatus(apiBase: string) {
  const res = await fetch(`${apiBase}/api/system/status`, { cache: 'no-store' })
  if (!res.ok) throw new Error('status failed')
  const body = (await res.json()) as { maintenance: { enabled: boolean; message: string | null; estimatedEndAt: string | null } }
  return body.maintenance
}
