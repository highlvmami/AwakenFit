import { create } from 'zustand'
import type { NativeRequirement } from './versionPolicy'

export interface VersionInfo {
  webVersion: string
  minNativeVersion: string
  latestNativeVersion: string
  apkUrl: string | null
  apkSha256: string | null
  changelog: string
  updatedAt: string
}

export type UpdatePhase = 'checking' | 'ready' | 'web-updating'

interface UpdateState {
  phase: UpdatePhase
  info: VersionInfo | null
  nativeVersion: string | null
  nativeRequirement: NativeRequirement
  /** User pressed "Later" on an optional native update (asked again on next launch). */
  nativeDismissed: boolean
  offline: boolean
  lastCheckedAt: number
  set: (patch: Partial<Omit<UpdateState, 'set'>>) => void
}

export const useUpdateStore = create<UpdateState>((set) => ({
  phase: 'checking',
  info: null,
  nativeVersion: null,
  nativeRequirement: 'none',
  nativeDismissed: false,
  offline: false,
  lastCheckedAt: 0,
  set: (patch) => set(patch),
}))
