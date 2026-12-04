import { readFileSync } from 'node:fs'
import type { CapacitorConfig } from '@capacitor/cli'

const app = JSON.parse(readFileSync(new URL('./app.config.json', import.meta.url), 'utf-8'))

/**
 * The APK is a thin shell around the SAME web UI (spec §1, §3).
 * CAP_SERVER_URL (e.g. https://awakenfit.example.com) makes the WebView load the deployed site, so every
 * web release reaches the APK without reinstalling. Without it, the bundled dist/ is used (local testing).
 */
const serverUrl = process.env.CAP_SERVER_URL?.trim()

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
