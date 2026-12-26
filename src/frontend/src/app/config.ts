import { Capacitor } from '@capacitor/core'

/** App-wide constants. The name comes from app.config.json (single configuration point). */
export const APP_NAME = __APP_NAME__
export const WEB_VERSION = __APP_VERSION__
export const BUILD_TIME = __BUILD_TIME__
export const API_BASE = (import.meta.env.VITE_API_BASE ?? '').replace(/\/$/, '')

export const isNative = () => Capacitor.isNativePlatform()
export const platform = () => Capacitor.getPlatform() as 'web' | 'android' | 'ios'

/** How long after the last check a resumed app re-checks the version (spec §3: e.g. 30 min). */
export const VERSION_RECHECK_MS = 30 * 60 * 1000
