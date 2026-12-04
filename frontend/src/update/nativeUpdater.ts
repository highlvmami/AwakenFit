import { registerPlugin, type PluginListenerHandle } from '@capacitor/core'

/**
 * Bridge to the native ApkUpdater plugin (frontend/android/app/src/main/java/com/awakenfit/app/ApkUpdaterPlugin.java).
 * Android never installs an APK silently: we download + verify, then open the system installer and the user taps "Install".
 */
export interface DownloadProgress {
  downloaded: number
  total: number
  percent: number
}

interface ApkUpdaterPlugin {
  canInstallPackages(): Promise<{ allowed: boolean }>
  openInstallSettings(): Promise<void>
  download(options: { url: string; sha256: string }): Promise<{ path: string }>
  install(options: { path: string }): Promise<void>
  addListener(event: 'downloadProgress', cb: (p: DownloadProgress) => void): Promise<PluginListenerHandle>
}

export const ApkUpdater = registerPlugin<ApkUpdaterPlugin>('ApkUpdater')

export async function getNativeVersion(): Promise<string | null> {
  try {
    const { App } = await import('@capacitor/app')
    return (await App.getInfo()).version
  } catch {
    return null
  }
}
