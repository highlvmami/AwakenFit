import { encode } from 'uqr'
import { useEffect, useMemo, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { SystemWindow } from '../../system-ui/SystemWindow'

/** D1 / L7 — a QR code drawn as SVG (one path, crisp at any size). */
export function QrCode({ value, size = 180, label }: { value: string; size?: number; label: string }) {
  const path = useMemo(() => {
    const { data } = encode(value, { ecc: 'M', border: 2 })
    let d = ''
    data.forEach((row, y) => row.forEach((on, x) => { if (on) d += `M${x} ${y}h1v1h-1z` }))
    return { d, n: data.length }
  }, [value])
  return (
    <svg viewBox={`0 0 ${path.n} ${path.n}`} width={size} height={size} role="img" aria-label={label} className="rounded-sm bg-white" shapeRendering="crispEdges">
      <path d={path.d} fill="#0b1220" />
    </svg>
  )
}

interface Detector { detect: (src: CanvasImageSource) => Promise<{ rawValue: string }[]> }
type DetectorCtor = new (o: { formats: string[] }) => Detector

/** True when the browser can read QR codes from the camera (Chrome on Android does; desktop Safari does not). */
export const canScan = () => typeof window !== 'undefined' && 'BarcodeDetector' in window && !!navigator.mediaDevices?.getUserMedia

/** Opens the camera and calls onResult with the first QR text it sees. */
export function QrScanner({ onResult, onClose }: { onResult: (text: string) => void; onClose: () => void }) {
  const { t } = useTranslation()
  const video = useRef<HTMLVideoElement>(null)
  const [error, setError] = useState<string | null>(null)
  useEffect(() => {
    let stream: MediaStream | null = null
    let timer = 0
    let stopped = false
    const Ctor = (window as unknown as { BarcodeDetector: DetectorCtor }).BarcodeDetector
    const detector = new Ctor({ formats: ['qr_code'] })
    void (async () => {
      try {
        stream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: 'environment' } })
        if (stopped || !video.current) return
        video.current.srcObject = stream
        await video.current.play()
        const tick = async () => {
          if (stopped || !video.current) return
          try {
            const found = await detector.detect(video.current)
            if (found[0]?.rawValue) { onResult(found[0].rawValue); return }
          } catch { /* frame not ready */ }
          timer = window.setTimeout(() => void tick(), 300)
        }
        void tick()
      } catch {
        setError(t('social.qr.cameraError'))
      }
    })()
    return () => { stopped = true; window.clearTimeout(timer); stream?.getTracks().forEach((tr) => tr.stop()) }
  }, [onResult, t])
  return (
    <SystemWindow modal title={t('social.qr.scanTitle')} onClose={onClose}
      actions={<button type="button" className="system-button-ghost" onClick={onClose}>{t('common.close')}</button>}>
      {error ? <p role="alert" className="text-sm text-red-300">{error}</p>
        : <video ref={video} className="aspect-square w-full rounded-sm bg-black object-cover" muted playsInline />}
      <p className="mt-2 text-xs text-slate-400">{t('social.qr.scanHelp')}</p>
    </SystemWindow>
  )
}
