/// <reference types="vitest/config" />
import { readFileSync } from 'node:fs'
import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'
import { defineConfig } from 'vite'
import { VitePWA } from 'vite-plugin-pwa'

// Single source of truth for the app name/id (shared with capacitor.config.ts and Android gradle).
const appConfig = JSON.parse(readFileSync(new URL('./app.config.json', import.meta.url), 'utf-8'))
// The web bundle version compared against the server's webVersion (spec §3).
const pkg = JSON.parse(readFileSync(new URL('./package.json', import.meta.url), 'utf-8'))
const apiTarget = process.env.VITE_DEV_API ?? 'http://localhost:5080'

export default defineConfig({
  define: {
    __APP_VERSION__: JSON.stringify(pkg.version),
    __APP_NAME__: JSON.stringify(appConfig.appName),
    __BUILD_TIME__: JSON.stringify(new Date().toISOString()),
  },
  plugins: [
    react(),
    tailwindcss(),
    {
      // The server reads this at startup and announces the version, so stale clients update themselves.
      name: 'awakenfit-version-file',
      generateBundle() {
        this.emitFile({ type: 'asset', fileName: 'version.json', source: JSON.stringify({ webVersion: pkg.version }) })
      },
    },
    {
      name: 'awakenfit-html-title',
      transformIndexHtml: (html) => html.replaceAll('%APP_NAME%', appConfig.appName),
    },
    VitePWA({
      // We drive updates ourselves (src/update/webUpdater.ts) so the offline queue is safe before reloading.
      registerType: 'prompt',
      injectRegister: false,
      includeAssets: ['favicon.svg', 'offline.html'],
      manifest: {
        name: appConfig.appName,
        short_name: appConfig.appName,
        description: appConfig.description,
        theme_color: appConfig.themeColor,
        background_color: appConfig.themeColor,
        display: 'standalone',
        orientation: 'portrait',
        start_url: '/',
        icons: [{ src: '/favicon.svg', sizes: 'any', type: 'image/svg+xml', purpose: 'any maskable' }],
      },
      workbox: {
        navigateFallback: '/index.html',
        navigateFallbackDenylist: [/^\/api\//, /^\/swagger/, /^\/health/, /^\/hubs\//],
        cleanupOutdatedCaches: true,
        // G2 — push and notification-click handlers live in a plain file next to the generated worker.
        importScripts: ['/push-sw.js'],
        globPatterns: ['**/*.{js,css,html,svg,png,woff2,json}'],
      },
    }),
  ],
  server: {
    port: 5173,
    proxy: {
      '/api': apiTarget,
      '/swagger': apiTarget,
      '/hubs': { target: apiTarget, ws: true },
    },
  },
  test: {
    environment: 'jsdom',
    globals: true,
    setupFiles: ['./src/test/setup.ts'],
    css: false,
  },
})
