/// <reference types="vite/client" />

declare const __APP_VERSION__: string
declare const __APP_NAME__: string
declare const __BUILD_TIME__: string

interface ImportMetaEnv {
  /** Absolute API origin. Leave empty when the API serves the frontend (same origin), which is the default. */
  readonly VITE_API_BASE?: string
}
