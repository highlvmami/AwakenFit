import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { notify } from '../../system-ui/notificationStore'
import { GRAPHICS_MODES, MOTION_MODES, PALETTES, TEXT_SIZES, THEMES } from '../../system-ui/prefs'
import { adminUiApi, type UiDefaults } from '../ui/uiApi'
import { ErrorText, PageTitle } from './shared'

/** Stage 5 — defaults for new users (theme, text size, palette, motion, sound), the onboarding switch and the health notice. */
export function AdminInterface() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const q = useQuery({ queryKey: ['admin', 'ui-defaults'], queryFn: adminUiApi.get })
  const [form, setForm] = useState<UiDefaults | null>(null)
  useEffect(() => { if (q.data) setForm(q.data) }, [q.data])
  const save = useMutation({
    mutationFn: () => adminUiApi.save(form!),
    onSuccess: (d) => { qc.setQueryData(['admin', 'ui-defaults'], d); notify({ variant: 'success', title: t('common.saved') }) },
  })
  const factory = useMutation({ mutationFn: adminUiApi.factory, onSuccess: (d) => setForm(d) })
  if (!form) return <div><PageTitle>{t('admin.interface.title')}</PageTitle><ErrorText error={q.error} /></div>
  const p = form.preferences
  const setP = (patch: Partial<UiDefaults['preferences']>) => setForm({ ...form, preferences: { ...p, ...patch } })
  const select = <T extends string>(label: string, value: T, options: readonly T[], prefix: string, on: (v: T) => void) => (
    <label className="text-sm">{label}
      <select className="system-input" value={value} onChange={(e) => on(e.target.value as T)}>
        {options.map((o) => <option key={o} value={o}>{t(`${prefix}.${o}` as string)}</option>)}
      </select>
    </label>
  )

  return (
    <div className="max-w-3xl">
      <PageTitle>{t('admin.interface.title')}</PageTitle>
      <p className="mb-3 text-sm text-slate-400">{t('admin.interface.help')}</p>
      <ErrorText error={save.error} />
      <form className="flex flex-col gap-4" onSubmit={(e) => { e.preventDefault(); save.mutate() }}>
        <fieldset className="system-card grid gap-3 sm:grid-cols-2">
          <legend className="px-1 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('admin.interface.defaults')}</legend>
          {select(t('appearance.theme'), p.theme, THEMES, 'appearance.themes', (v) => setP({ theme: v }))}
          {select(t('appearance.textSize'), p.textSize, TEXT_SIZES, 'appearance.textSizes', (v) => setP({ textSize: v }))}
          {select(t('appearance.palette'), p.palette, PALETTES, 'appearance.palettes', (v) => setP({ palette: v }))}
          {select(t('appearance.motion'), p.motion, MOTION_MODES, 'appearance.motions', (v) => setP({ motion: v }))}
          {select(t('appearance.graphics'), p.graphics, GRAPHICS_MODES, 'appearance.graphicsModes', (v) => setP({ graphics: v }))}
          <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={p.soundOn} onChange={(e) => setP({ soundOn: e.target.checked })} />{t('appearance.effects')}</label>
          <label className="text-sm">{t('appearance.effectsVolume')}
            <input className="system-input" type="number" min={0} max={1} step={0.05} value={p.effectsVolume} onChange={(e) => setP({ effectsVolume: Number(e.target.value) })} />
          </label>
          <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={p.musicOn} onChange={(e) => setP({ musicOn: e.target.checked })} />{t('appearance.music')}</label>
          <label className="text-sm">{t('appearance.musicVolume')}
            <input className="system-input" type="number" min={0} max={1} step={0.05} value={p.musicVolume} onChange={(e) => setP({ musicVolume: Number(e.target.value) })} />
          </label>
        </fieldset>
        <fieldset className="system-card grid gap-3">
          <legend className="px-1 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('admin.interface.onboarding')}</legend>
          <label className="flex items-center gap-2 text-sm">
            <input type="checkbox" checked={form.onboardingEnabled} onChange={(e) => setForm({ ...form, onboardingEnabled: e.target.checked })} />{t('admin.interface.onboardingEnabled')}
          </label>
          <p className="text-xs text-slate-400">{t('admin.interface.onboardingHelp')}</p>
          <label className="text-sm">{t('admin.interface.healthTr')}
            <textarea className="system-input h-24" maxLength={1000} value={form.healthNotice.tr} onChange={(e) => setForm({ ...form, healthNotice: { ...form.healthNotice, tr: e.target.value } })} />
          </label>
          <label className="text-sm">{t('admin.interface.healthEn')}
            <textarea className="system-input h-24" maxLength={1000} value={form.healthNotice.en ?? ''} onChange={(e) => setForm({ ...form, healthNotice: { ...form.healthNotice, en: e.target.value || null } })} />
          </label>
        </fieldset>
        <div className="flex gap-2">
          <button type="submit" className="system-button" disabled={save.isPending}>{t('common.save')}</button>
          <button type="button" className="system-button-ghost" onClick={() => factory.mutate()}>{t('admin.balanceDefaults')}</button>
        </div>
      </form>
    </div>
  )
}
