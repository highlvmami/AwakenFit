import { readFileSync } from 'node:fs'
import type { CapacitorConfig } from '@capacitor/cli'

const app = JSON.parse(readFileSync(new URL('./app.config.json', import.meta.url), 'utf-8'))

/**
 * The APK is a thin shell around the SAME web UI (spec §1, §3).
 * The WebView loads the deployed site (app.config.json "serverUrl", or CAP_SERVER_URL to override), so every
 * web release reaches the APK without reinstalling. CAP_SERVER_URL=bundled uses the local dist/ instead (testing).
 */
const fromEnv = process.env.CAP_SERVER_URL?.trim()
const serverUrl = fromEnv === 'bundled' ? undefined : fromEnv || (app.serverUrl as string | undefined)?.trim() || undefined

const config: CapacitorConfig = {
  appId: app.appId,
  appName: app.appName,
  webDir: 'dist',
  server: serverUrl
    ? {
        url: serverUrl,
        cleartext: serverUrl.startsWith('http://'),
        // Bundled page shown when the server cannot be reached at launch.
        errorPath: 'offline.html',
      }
    : { androidScheme: 'https' },
  android: {
    allowMixedContent: false,
  },
}

export default config
