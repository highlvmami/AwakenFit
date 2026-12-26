import { Glyph } from '../../system-ui/Glyph'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useNavigate } from 'react-router-dom'
import { create } from 'zustand'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { THEMES, prefersReducedMotion, useUiPrefs } from '../../system-ui/prefs'
import { playSound } from '../../system-ui/sound'
import { useAuthStore } from '../auth/authStore'
import { ErrorText } from '../admin/shared'
import { progressApi } from '../progress/progressApi'
import { rememberSettings, useSports, useUserSettings } from '../training/catalog'
import { trainingApi } from '../training/trainingApi'
import { loc } from '../training/types'
import { THEME_SWATCH } from './AppearancePage'
import { UI_KEY, useSavePreferences, useUiState } from './hooks'
import { onboardingStep, ONBOARDING_STEPS, type OnboardingStep } from './onboardingLogic'
import { QuickCreate } from '../character/QuickCreate'
import { uiApi } from './uiApi'

/** Lets the settings page replay the onboarding. */
export const useOnboardingStore = create<{ forced: boolean; open: () => void; close: () => void }>((set) => ({
  forced: false,
  open: () => set({ forced: true }),
  close: () => set({ forced: false }),
}))

/** Types a line letter by letter (instantly when motion is reduced). */
function useTyped(text: string, speed = 32) {
  const [n, setN] = useState(() => (prefersReducedMotion() ? text.length : 0))
  useEffect(() => {
    if (prefersReducedMotion()) return
    const id = window.setInterval(() => setN((x) => (x >= text.length ? (window.clearInterval(id), x) : x + 1)), speed)
    return () => window.clearInterval(id)
  }, [text, speed])
  return text.slice(0, n)
}

function Typed({ text, className }: { text: string; className?: string }) {
  const shown = useTyped(text)
  return <p className={className} aria-label={text}><span aria-hidden>{shown}<span className="animate-pulse">▌</span></span></p>
}

/**
 * G6 — first-run "Awakening": the System chooses the player, the health notice, a few choices that shape the hunter
 * (favourite sports, units, theme), how the System works, and the first quest: log a workout.
 */
export function Onboarding({ startAt, onDone }: { startAt: OnboardingStep; onDone: () => void }) {
  const { t, i18n } = useTranslation()
  const navigate = useNavigate()
  const qc = useQueryClient()
  const user = useAuthStore((s) => s.user)
  const state = useUiState()
  const sports = useSports()
  const { settings } = useUserSettings()
  const prefs = useUiPrefs((s) => s.prefs)
  const { save: savePrefs } = useSavePreferences()
  const [step, setStep] = useState<OnboardingStep>(startAt)
  const [refused, setRefused] = useState(false)
  const [skipping, setSkipping] = useState(false)
  const [agree, setAgree] = useState(false)
  const [favorites, setFavorites] = useState<string[]>([])
  const [unit, setUnit] = useState(settings.weightUnit)

  const go = (s: OnboardingStep) => { playSound('open'); setStep(s) }
  const finish = useMutation({
    mutationFn: uiApi.completeOnboarding,
    onSuccess: (d) => { qc.setQueryData(UI_KEY, d); playSound('quest'); onDone() },
  })
  const accept = useMutation({
    mutationFn: uiApi.acceptHealthNotice,
    onSuccess: (d) => {
      qc.setQueryData(UI_KEY, d)
      if (startAt === 'health') go('done')
      else if (skipping) finish.mutate()
      else go('hunter')
    },
  })
  const saveHunter = useMutation({
    mutationFn: async () => {
      if (favorites.length > 0) {
        const p = await progressApi.profile()
        await progressApi.saveProfile({ bio: p.bio, favoriteSportIds: favorites, visibility: p.visibility })
      }
      if (unit !== settings.weightUnit) rememberSettings(await trainingApi.saveSettings({ ...settings, weightUnit: unit }))
    },
    onSuccess: () => { void qc.invalidateQueries({ queryKey: ['profile'] }); void qc.invalidateQueries({ queryKey: ['user-settings'] }); go('character') },
  })
  useEffect(() => { if (step === 'done') onDone() }, [step, onDone])

  const index = ONBOARDING_STEPS.indexOf(step as (typeof ONBOARDING_STEPS)[number])
  const skip = () => {
    if (state.data?.healthNoticeAcceptedAt) finish.mutate()
    else { setSkipping(true); go('health') }
  }

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center overflow-y-auto bg-black/95 p-4" role="dialog" aria-modal="true" aria-label={t('onboarding.title')}>
      <div className="pointer-events-none absolute top-1/2 left-1/2 h-[70vmin] w-[70vmin] -translate-x-1/2 -translate-y-1/2 rounded-full bg-[radial-gradient(circle,color-mix(in_srgb,var(--glow)_35%,transparent),transparent_65%)] animate-awaken-pulse" aria-hidden />
      <div className={`relative w-full ${step === 'character' ? 'max-w-3xl' : 'max-w-lg'}`}>
        <ol className="mb-4 flex justify-center gap-2" aria-label={t('onboarding.progress', { n: index + 1, total: ONBOARDING_STEPS.length })}>
          {ONBOARDING_STEPS.map((s, i) => <li key={s} className={`h-1.5 w-8 rounded-full ${i <= index ? 'bg-sky-400 shadow-[0_0_8px_var(--glow)]' : 'bg-slate-700'}`} />)}
        </ol>

        {step === 'awaken' && (
          <SystemWindow title={t('onboarding.awaken.title')} className="max-w-none! animate-awaken-rise"
            actions={<>
              <button type="button" className="system-button" onClick={() => go('health')}>{t('onboarding.awaken.accept')}</button>
              <button type="button" className="system-button-ghost" onClick={() => { playSound('warning'); setRefused(true) }}>{t('onboarding.awaken.refuse')}</button>
            </>}>
            <Typed className="min-h-12 text-center text-sky-100" text={t('onboarding.awaken.line1', { name: user?.userName })} />
            <p className="mt-3 text-center text-sm text-slate-300">{t('onboarding.awaken.line2')}</p>
            {refused && <p role="alert" className="mt-3 text-center text-sm text-amber-300">{t('onboarding.awaken.refused')}</p>}
          </SystemWindow>
        )}

        {step === 'health' && (
          <SystemWindow variant="warning" title={t('onboarding.health.title')} className="max-w-none! animate-awaken-rise"
            actions={<button type="button" className="system-button" disabled={!agree || accept.isPending} onClick={() => accept.mutate()}>{t('onboarding.health.accept')}</button>}>
            <p className="text-sm leading-relaxed">{state.data ? loc(state.data.healthNotice, i18n.language) : t('onboarding.healthFallback')}</p>
            <label className="mt-3 flex items-start gap-2 text-sm">
              <input type="checkbox" className="mt-1" checked={agree} onChange={(e) => setAgree(e.target.checked)} />{t('onboarding.health.agree')}
            </label>
            <ErrorText error={accept.error} />
          </SystemWindow>
        )}

        {step === 'hunter' && (
          <SystemWindow title={t('onboarding.hunter.title')} className="max-w-none! animate-awaken-rise"
            actions={<button type="button" className="system-button" disabled={saveHunter.isPending} onClick={() => saveHunter.mutate()}>{t('common.next')}</button>}>
            <p className="mb-2 text-sm text-slate-300">{t('onboarding.hunter.sports')}</p>
            <div className="mb-4 flex flex-wrap gap-2">
              {sports.data?.map((s) => {
                const on = favorites.includes(s.id)
                return (
                  <button key={s.id} type="button" aria-pressed={on} disabled={!on && favorites.length >= 5}
                    onClick={() => setFavorites(on ? favorites.filter((x) => x !== s.id) : [...favorites, s.id])}
                    className={`rounded-sm border px-2 py-1 text-sm ${on ? 'border-sky-300 bg-sky-400/15 text-sky-100' : 'border-slate-600 text-slate-300'} disabled:opacity-40`}>
                    <Glyph e={s.icon} /> {loc(s.name, i18n.language)}
                  </button>
                )
              })}
            </div>
            <p className="mb-2 text-sm text-slate-300">{t('onboarding.hunter.unit')}</p>
            <div className="mb-4 flex gap-2">
              {(['Kg', 'Lb'] as const).map((u) => (
                <button key={u} type="button" aria-pressed={unit === u} onClick={() => setUnit(u)}
                  className={`rounded-sm border px-3 py-1 text-sm ${unit === u ? 'border-sky-300 bg-sky-400/15' : 'border-slate-600 text-slate-300'}`}>{u.toLowerCase()}</button>
              ))}
            </div>
            <p className="mb-2 text-sm text-slate-300">{t('onboarding.hunter.theme')}</p>
            <div className="grid grid-cols-4 gap-2">
              {THEMES.map((th) => (
                <button key={th} type="button" aria-pressed={prefs.theme === th} onClick={() => savePrefs({ theme: th })}
                  className={`rounded-sm border-2 p-1 text-xs ${prefs.theme === th ? 'border-sky-300' : 'border-slate-700'}`}>
                  <span className="mb-1 block h-8 rounded-sm" aria-hidden style={{ background: `radial-gradient(circle at 50% 0%, ${THEME_SWATCH[th][1]}88, ${THEME_SWATCH[th][0]} 70%)` }} />
                  {t(`appearance.themes.${th}`)}
                </button>
              ))}
            </div>
            <ErrorText error={saveHunter.error} />
          </SystemWindow>
        )}

        {step === 'character' && (
          <SystemWindow title={t('onboarding.character.title')} className="max-w-none! animate-awaken-rise">
            <QuickCreate onDone={() => go('system')}
              action={(submit, pending) => <button type="button" className="system-button" disabled={pending} onClick={submit}>{t('common.next')}</button>} />
          </SystemWindow>
        )}

        {step === 'system' && (
          <SystemWindow title={t('onboarding.system.title')} className="max-w-none! animate-awaken-rise"
            actions={<button type="button" className="system-button" onClick={() => go('quest')}>{t('common.next')}</button>}>
            <ul className="grid gap-3">
              {(['train', 'stats', 'quests', 'level'] as const).map((k, i) => (
                <li key={k} className="flex gap-3 animate-awaken-rise" style={{ animationDelay: `${i * 150}ms` }}>
                  <span className="text-2xl" aria-hidden><Glyph e={({ train: '🏋', stats: '📈', quests: '📜', level: '⬆' } as const)[k]} /></span>
                  <span>
                    <span className="block font-semibold text-sky-100">{t(`onboarding.system.${k}.title`)}</span>
                    <span className="text-sm text-slate-400">{t(`onboarding.system.${k}.body`)}</span>
                  </span>
                </li>
              ))}
            </ul>
          </SystemWindow>
        )}

        {step === 'quest' && (
          <SystemWindow variant="success" title={t('onboarding.quest.title')} className="max-w-none! animate-awaken-rise"
            actions={<>
              <button type="button" className="system-button" disabled={finish.isPending}
                onClick={() => finish.mutate(undefined, { onSuccess: () => navigate('/train') })}>{t('onboarding.quest.start')}</button>
              <button type="button" className="system-button-ghost" disabled={finish.isPending} onClick={() => finish.mutate()}>{t('onboarding.quest.later')}</button>
            </>}>
            <Typed className="min-h-12 text-center text-emerald-100" text={t('onboarding.quest.line')} />
            <p className="mt-2 text-center text-sm text-slate-300">{t('onboarding.quest.body')}</p>
            <ErrorText error={finish.error} />
          </SystemWindow>
        )}

        {step !== 'health' && step !== 'quest' && (
          <p className="mt-4 text-center">
            <button type="button" className="text-xs text-slate-500 underline hover:text-slate-300" onClick={skip}>{t('onboarding.skip')}</button>
          </p>
        )}
      </div>
    </div>
  )
}

/** Shows the onboarding to new hunters, or only the health notice when the onboarding is turned off. */
export function OnboardingGate() {
  const state = useUiState()
  const forced = useOnboardingStore((s) => s.forced)
  const close = useOnboardingStore((s) => s.close)
  if (!state.data) return null
  const start = onboardingStep(state.data, forced)
  if (!start) return null
  return <Onboarding key={start + String(forced)} startAt={start} onDone={close} />
}
