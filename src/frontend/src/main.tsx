import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import './index.css'
import './i18n'
import { App } from './app/App'
import { installErrorReporter } from './lib/errorReporter'
import { applyPreferences, useUiPrefs } from './system-ui/prefs'

installErrorReporter()
// G4/M10 — paint the saved theme and text size before the first render (no flash of the default theme).
applyPreferences(useUiPrefs.getState().prefs)

// PWA service worker (Workbox). Updates are applied by src/update/webUpdater.ts, not by auto-reload.
if (import.meta.env.PROD && 'serviceWorker' in navigator) {
  void import('virtual:pwa-register').then(({ registerSW }) => registerSW({ immediate: true }))
}

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App />
  </StrictMode>,
)
