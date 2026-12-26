import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { SystemWindow } from '../system-ui/SystemWindow'
import { ApkUpdater } from './nativeUpdater'
import { useUpdateStore } from './updateStore'

type Step = 'prompt' | 'permission' | 'downloading' | 'verifying' | 'install' | 'error'

/**
 * Spec §3 native shell update: "[New System Version Available]" with changelog → download with progress →
 * SHA-256 check (in the native plugin) → Android installer. Mandatory updates cannot be dismissed.
 */
export function NativeUpdateWindow() {
  const { t } = useTranslation()
  const { info, nativeVersion, nativeRequirement, set } = useUpdateStore()
  const [step, setStep] = useState<Step>('prompt')
  const [percent, setPercent] = useState(0)
  const [error, setError] = useState<string | null>(null)
  const [apkPath, setApkPath] = useState<string | null>(null)
  const required = nativeRequirement === 'required'

  useEffect(() => {
    // Returning from the "install unknown apps" settings screen: re-check the permission.
    const onVisible = async () => {
      if (document.visibilityState === 'visible' && step === 'permission') {
        const { allowed } = await ApkUpdater.canInstallPackages()
        if (allowed) setStep(apkPath ? 'install' : 'prompt')
      }
    }
    document.addEventListener('visibilitychange', onVisible)
    return () => document.removeEventListener('visibilitychange', onVisible)
  }, [step, apkPath])

  if (!info) return null

  const start = async () => {
    setError(null)
    if (!info.apkUrl || !info.apkSha256) {
      setError(t('update.noApk'))
      setStep('error')
      return
    }
    const { allowed } = await ApkUpdater.canInstallPackages()
    if (!allowed) {
      setStep('permission')
      return
    }
    setStep('downloading')
    setPercent(0)
    const handle = await ApkUpdater.addListener('downloadProgress', (p) => {
      setPercent(p.percent)
      if (p.percent >= 100) setStep('verifying')
    })
    try {
      const { path } = await ApkUpdater.download({ url: info.apkUrl, sha256: info.apkSha256 })
      setApkPath(path)
      setStep('install')
    } catch (e) {
      const message = e instanceof Error ? e.message : String(e)
      setError(message.includes('CHECKSUM') ? t('update.checksumFailed') : t('update.downloadFailed', { reason: message }))
      setStep('error')
    } finally {
      void handle.remove()
    }
  }

  const install = async () => {
    if (!apkPath) return
    const { allowed } = await ApkUpdater.canInstallPackages()
    if (!allowed) {
      setStep('permission')
      return
    }
    await ApkUpdater.install({ path: apkPath })
  }

  const later = required ? undefined : () => set({ nativeDismissed: true })

  return (
    <SystemWindow
      modal
      variant={required ? 'danger' : 'info'}
      title={required ? t('update.nativeRequiredTitle') : t('update.nativeTitle')}
      onClose={later}
      actions={
        <>
          {(step === 'prompt' || step === 'error') && (
            <button type="button" className="system-button" onClick={start}>
              {step === 'error' ? t('common.retry') : t('update.download')}
            </button>
          )}
          {step === 'permission' && (
            <button type="button" className="system-button" onClick={() => ApkUpdater.openInstallSettings()}>
              {t('update.openSettings')}
            </button>
          )}
          {step === 'install' && (
            <button type="button" className="system-button" onClick={install}>
              {t('update.openInstaller')}
            </button>
          )}
          {later && step !== 'downloading' && step !== 'verifying' && (
            <button type="button" className="system-button-ghost" onClick={later}>
              {t('common.later')}
            </button>
          )}
        </>
      }
    >
      <p className="text-center text-sm text-slate-300">
        {t('update.nativeBody', { current: nativeVersion ?? '?', latest: info.latestNativeVersion })}
      </p>
      {required && <p className="text-center text-red-200">{t('update.nativeRequiredBody')}</p>}

      {info.changelog && (step === 'prompt' || step === 'error') && (
        <div>
          <p className="mt-3 text-xs tracking-widest text-sky-300 uppercase">{t('update.changelog')}</p>
          <pre className="mt-1 max-h-40 overflow-auto font-sans text-sm whitespace-pre-wrap text-slate-300">{info.changelog}</pre>
        </div>
      )}

      {step === 'permission' && (
        <div>
          <p className="font-semibold text-amber-200">{t('update.permissionTitle')}</p>
          <p className="text-sm">{t('update.permissionBody')}</p>
        </div>
      )}

      {(step === 'downloading' || step === 'verifying') && (
        <div aria-live="polite">
          <p className="text-sm">{step === 'verifying' ? t('update.verifying') : t('update.downloading', { percent })}</p>
          <div className="mt-2 h-2 w-full overflow-hidden rounded-sm bg-slate-800" role="progressbar" aria-valuemin={0} aria-valuemax={100} aria-valuenow={percent}>
            <div className="h-full bg-sky-400 shadow-[0_0_12px_var(--glow)] transition-[width]" style={{ width: `${percent}%` }} />
          </div>
        </div>
      )}

      {step === 'install' && <p className="text-sm text-amber-100">{t('update.installHint')}</p>}
      {step === 'error' && error && <p className="text-sm text-red-300">{error}</p>}
    </SystemWindow>
  )
}
