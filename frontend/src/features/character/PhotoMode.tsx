import { Glyph } from '../../system-ui/Glyph'
import { useCallback, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { notify } from '../../system-ui/notificationStore'
import type { CaptureFn } from '../../three/CharacterScene'
import { loc } from '../training/types'
import { CharacterView } from './CharacterView'
import { CAMERA_PRESETS, PHOTO_SIZES, partsOf, type CameraPreset, type PhotoSize, type Quality } from './logic'
import type { Character, CharacterAppearance } from './types'

async function dataUrlToFile(url: string, name: string) {
  const blob = await (await fetch(url)).blob()
  return new File([blob], name, { type: 'image/png' })
}

/**
 * K6 — photo mode: background, pose, expression and camera angle, then a high-resolution PNG to save or share.
 * Rendering happens in the browser; the image is not uploaded.
 */
export function PhotoMode({ appearance, character, quality, onClose }: {
  appearance: CharacterAppearance; character: Character; quality: Quality; onClose: () => void
}) {
  const { t, i18n } = useTranslation()
  const unlocked = (slot: 'background' | 'pose' | 'expression') => partsOf(character.parts, slot).filter((p) => p.unlocked)
  const [background, setBackground] = useState(appearance.parts.background ?? unlocked('background')[0]?.key ?? '')
  const [pose, setPose] = useState(character.parts.find((p) => p.key === appearance.parts.pose)?.shape ?? 'stand')
  const [expression, setExpression] = useState(character.parts.find((p) => p.key === appearance.parts.expression)?.shape ?? 'neutral')
  const [camera, setCamera] = useState<CameraPreset>('threeQuarter')
  const [size, setSize] = useState<PhotoSize>('post')
  const [shot, setShot] = useState<string | null>(null)
  const capture = useRef<CaptureFn | null>(null)
  const onCapture = useCallback((fn: CaptureFn) => { capture.current = fn }, [])

  const take = () => {
    if (!capture.current) return
    const [w, h] = PHOTO_SIZES[size]
    setShot(capture.current(w, h))
  }

  const fileName = `awakenfit-${Date.now()}.png`
  const share = async () => {
    if (!shot) return
    try {
      const file = await dataUrlToFile(shot, fileName)
      if (navigator.canShare?.({ files: [file] })) await navigator.share({ files: [file], title: 'AwakenFit' })
      else notify({ variant: 'info', title: t('character.photo.shareUnsupported') })
    } catch {
      /* the user closed the share sheet */
    }
  }

  const select = <T extends string>(label: string, value: T, options: { value: T; label: string }[], onChange: (v: T) => void) => (
    <label className="text-sm text-slate-300">{label}
      <select className="system-input mt-1" value={value} onChange={(e) => onChange(e.target.value as T)}>
        {options.map((o) => <option key={o.value} value={o.value}>{o.label}</option>)}
      </select>
    </label>
  )

  return (
    <SystemWindow modal title={t('character.photo.title')} onClose={onClose} className="max-w-4xl!">
      <div className="grid gap-4 md:grid-cols-[minmax(0,3fr)_minmax(0,2fr)]">
        <div>
          {shot ? (
            <img src={shot} alt={t('character.photo.result')} className="max-h-[60vh] w-full rounded-sm object-contain" />
          ) : (
            <CharacterView className="aspect-[4/5] max-h-[60vh] w-full overflow-hidden rounded-sm border border-sky-900/60" appearance={appearance}
              parts={character.parts} visual={character.visual} quality={quality} gear={character.gear} companion={character.companion} camera={camera} pose={pose} expression={expression}
              background={background} onCapture={onCapture} label={t('character.previewLabel')} />
          )}
        </div>
        <div className="grid content-start gap-3">
          {!shot && (
            <>
              {select(t('character.slots.background'), background, unlocked('background').map((p) => ({ value: p.key, label: loc(p.name, i18n.language) })), setBackground)}
              {select(t('character.slots.pose'), pose, unlocked('pose').map((p) => ({ value: p.shape, label: loc(p.name, i18n.language) })), setPose)}
              {select(t('character.slots.expression'), expression, unlocked('expression').map((p) => ({ value: p.shape, label: loc(p.name, i18n.language) })), setExpression)}
              {select(t('character.photo.camera'), camera, (Object.keys(CAMERA_PRESETS) as CameraPreset[]).map((c) => ({ value: c, label: t(`character.cameras.${c}`) })), setCamera)}
              {select(t('character.photo.size'), size, (Object.keys(PHOTO_SIZES) as PhotoSize[]).map((s) => ({ value: s, label: `${t(`character.photo.sizes.${s}`)} · ${PHOTO_SIZES[s].join('×')}` })), setSize)}
              <button type="button" className="system-button" onClick={take}><Glyph e="📸" /> {t('character.photo.take')}</button>
            </>
          )}
          {shot && (
            <>
              <a className="system-button text-center" href={shot} download={fileName}>{t('character.photo.download')}</a>
              {'share' in navigator && <button type="button" className="system-button-ghost" onClick={share}>{t('character.photo.share')}</button>}
              <button type="button" className="system-button-ghost" onClick={() => setShot(null)}>{t('character.photo.again')}</button>
            </>
          )}
          <p className="text-xs text-slate-500">{t('character.photo.privacy')}</p>
        </div>
      </div>
    </SystemWindow>
  )
}
