import { Glyph } from '../../system-ui/Glyph'
import { useTranslation } from 'react-i18next'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { GRAPHICS_MODES, MOTION_MODES, PALETTES, TEXT_SIZES, THEMES, useUiPrefs } from '../../system-ui/prefs'
import { playSound } from '../../system-ui/sound'
import { ErrorText } from '../admin/shared'
import { usePrefsStore } from '../progress/haptics'
import { loc } from '../training/types'
import { useOnboardingStore } from './Onboarding'
import { useSavePreferences, useUiState } from './hooks'

/** Swatch colours for the theme picker (the real theme is CSS). */
export const THEME_SWATCH: Record<(typeof THEMES)[number], [string, string]> = {
  system: ['#050b1a', '#38bdf8'],
  crimson: ['#1a0509', '#fb7185'],
  shadow: ['#0c0518', '#a78bfa'],
  emerald: ['#03130d', '#34d399'],
}

function Choice<T extends string>({ name, value, options, label, onChange }: {
  name: string; value: T; options: readonly T[]; label: (o: T) => string; onChange: (v: T) => void
}) {
  return (
    <div role="radiogroup" className="flex flex-wrap gap-2">
      {options.map((o) => (
        <label key={o} className={`cursor-pointer rounded-sm border px-3 py-1.5 text-sm ${value === o ? 'border-sky-300 bg-sky-400/15 text-sky-100' : 'border-slate-600 text-slate-300 hover:border-sky-400/60'}`}>
          <input type="radio" name={name} className="sr-only" checked={value === o} onChange={() => onChange(o)} />
          {label(o)}
        </label>
      ))}
    </div>
  )
}

/** G4 themes, G5 sound and music, M10 accessibility, M1 haptics and the health notice. */
export function AppearancePage() {
  const { t, i18n } = useTranslation()
  const prefs = useUiPrefs((s) => s.prefs)
  const { save, error } = useSavePreferences()
  const state = useUiState()
  const { haptics, setHaptics } = usePrefsStore()
  const replay = useOnboardingStore((s) => s.open)

  return (
    <div className="mx-auto flex max-w-2xl flex-col gap-4">
      <ErrorText error={error ?? state.error} />
      <SystemWindow title={t('appearance.theme')} className="max-w-none!">
        <div role="radiogroup" aria-label={t('appearance.theme')} className="grid grid-cols-2 gap-3 sm:grid-cols-4">
          {THEMES.map((th) => (
            <label key={th} className={`cursor-pointer rounded-sm border-2 p-2 text-center text-sm ${prefs.theme === th ? 'border-sky-300' : 'border-slate-700 hover:border-slate-500'}`}>
              <input type="radio" name="theme" className="sr-only" checked={prefs.theme === th} onChange={() => save({ theme: th })} />
              <span className="mb-2 block h-12 rounded-sm" aria-hidden
                style={{ background: `radial-gradient(circle at 50% 0%, ${THEME_SWATCH[th][1]}88, ${THEME_SWATCH[th][0]} 70%)`, boxShadow: `inset 0 0 0 1px ${THEME_SWATCH[th][1]}` }} />
              {t(`appearance.themes.${th}`)}
            </label>
          ))}
        </div>
      </SystemWindow>

      <section className="system-card grid gap-4" aria-label={t('appearance.accessibility')}>
        <h2 className="text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('appearance.accessibility')}</h2>
        <div>
          <p className="mb-1 text-sm text-slate-300">{t('appearance.textSize')}</p>
          <Choice name="text-size" value={prefs.textSize} options={TEXT_SIZES} label={(o) => t(`appearance.textSizes.${o}`)} onChange={(v) => save({ textSize: v })} />
        </div>
        <div>
          <p className="mb-1 text-sm text-slate-300">{t('appearance.palette')}</p>
          <Choice name="palette" value={prefs.palette} options={PALETTES} label={(o) => t(`appearance.palettes.${o}`)} onChange={(v) => save({ palette: v })} />
          <p className="mt-1 flex gap-3 text-xs">
            <span className="text-emerald-300">● {t('appearance.sampleSuccess')}</span>
            <span className="text-red-300">● {t('appearance.sampleDanger')}</span>
          </p>
        </div>
        <div>
          <p className="mb-1 text-sm text-slate-300">{t('appearance.motion')}</p>
          <Choice name="motion" value={prefs.motion} options={MOTION_MODES} label={(o) => t(`appearance.motions.${o}`)} onChange={(v) => save({ motion: v })} />
        </div>
        <div>
          <p className="mb-1 text-sm text-slate-300">{t('appearance.graphics')}</p>
          <Choice name="graphics" value={prefs.graphics} options={GRAPHICS_MODES} label={(o) => t(`appearance.graphicsModes.${o}`)} onChange={(v) => save({ graphics: v })} />
          <p className="mt-1 text-xs text-slate-500">{t('appearance.graphicsHelp')}</p>
        </div>
        <label className="flex items-center gap-2 text-sm">
          <input type="checkbox" checked={haptics} onChange={(e) => setHaptics(e.target.checked)} />{t('account.haptics')}
        </label>
      </section>

      <section className="system-card grid gap-3" aria-label={t('appearance.sound')}>
        <h2 className="text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('appearance.sound')}</h2>
        <label className="flex items-center gap-2 text-sm">
          <input type="checkbox" checked={prefs.soundOn} onChange={(e) => save({ soundOn: e.target.checked })} />{t('appearance.effects')}
        </label>
        <label className="flex items-center gap-3 text-sm text-slate-300">
          <span className="w-28">{t('appearance.effectsVolume')}</span>
          <input type="range" min={0} max={1} step={0.05} value={prefs.effectsVolume} disabled={!prefs.soundOn} className="flex-1 accent-sky-400"
            onChange={(e) => useUiPrefs.getState().set({ effectsVolume: Number(e.target.value) })}
            onPointerUp={() => { save({}); playSound('success') }} onKeyUp={() => save({})} />
          <span className="w-10 text-right">{Math.round(prefs.effectsVolume * 100)}%</span>
        </label>
        <div className="flex flex-wrap gap-2">
          {(['notify', 'quest', 'levelUp', 'slash', 'magic', 'gate'] as const).map((s) => (
            <button key={s} type="button" className="system-button-ghost px-2 py-1 text-xs" disabled={!prefs.soundOn} onClick={() => playSound(s)}>▶ {t(`appearance.sounds.${s}`)}</button>
          ))}
        </div>
        <label className="flex items-center gap-2 text-sm">
          <input type="checkbox" checked={prefs.musicOn} onChange={(e) => save({ musicOn: e.target.checked })} />{t('appearance.music')}
        </label>
        <label className="flex items-center gap-3 text-sm text-slate-300">
          <span className="w-28">{t('appearance.musicVolume')}</span>
          <input type="range" min={0} max={1} step={0.05} value={prefs.musicVolume} disabled={!prefs.musicOn} className="flex-1 accent-sky-400"
            onChange={(e) => useUiPrefs.getState().set({ musicVolume: Number(e.target.value) })}
            onPointerUp={() => save({})} onKeyUp={() => save({})} />
          <span className="w-10 text-right">{Math.round(prefs.musicVolume * 100)}%</span>
        </label>
      </section>

      <section className="system-card" aria-label={t('appearance.health')}>
        <h2 className="mb-2 text-sm font-semibold tracking-widest text-amber-300 uppercase"><Glyph e="⚠" /> {t('appearance.health')}</h2>
        <p className="text-sm text-slate-300">{state.data ? loc(state.data.healthNotice, i18n.language) : t('onboarding.healthFallback')}</p>
        <button type="button" className="system-button-ghost mt-3 px-3 py-1 text-sm" onClick={replay}>{t('appearance.replayOnboarding')}</button>
      </section>
    </div>
  )
}
