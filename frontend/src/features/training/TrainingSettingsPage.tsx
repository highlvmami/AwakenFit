import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { translateError } from '../../lib/apiError'
import { notify } from '../../system-ui/notificationStore'
import { rememberSettings, useUserSettings } from './catalog'
import { NumberField, WeightField } from './components'
import { currentTimeZone } from './draft'
import { trainingApi } from './trainingApi'
import type { UserSettings } from './types'
import { toDisplayWeight, weightLabel } from './units'

/** I10 units, I3 bar/plates, I1 rest defaults. */
export function TrainingSettingsPage() {
  const { t } = useTranslation()
  const queryClient = useQueryClient()
  const { settings, isFetching } = useUserSettings()
  const [form, setForm] = useState<UserSettings>(settings)
  const [plates, setPlates] = useState('')
  useEffect(() => {
    if (isFetching) return
    setForm(settings)
    setPlates(settings.availablePlatesKg.map((p) => toDisplayWeight(p, settings.weightUnit)).join(', '))
  }, [settings, isFetching])

  const save = useMutation({
    mutationFn: () => {
      const unit = form.weightUnit
      const parsed = plates.split(/[,;\s]+/).map((p) => Number(p.replace(',', '.'))).filter((n) => n > 0)
        .map((n) => (unit === 'Kg' ? n : Math.round(n * 0.45359237 * 1000) / 1000))
      return trainingApi.saveSettings({ ...form, availablePlatesKg: parsed, timeZoneId: form.timeZoneId ?? currentTimeZone() })
    },
    onSuccess: (s) => {
      rememberSettings(s)
      queryClient.setQueryData(['user-settings'], s)
      notify({ title: t('common.saved'), variant: 'success' })
    },
    onError: (e) => notify({ title: translateError(e), variant: 'danger' }),
  })

  return (
    <form className="system-card mx-auto max-w-xl space-y-4" onSubmit={(e) => { e.preventDefault(); save.mutate() }}>
      <h1 className="text-lg font-bold tracking-[0.2em] text-sky-200 uppercase">{t('training.settings.title')}</h1>
      <fieldset className="grid grid-cols-2 gap-3">
        <label className="text-sm">{t('training.settings.weightUnit')}
          <select className="system-input" value={form.weightUnit} onChange={(e) => {
            const unit = e.target.value as UserSettings['weightUnit']
            setPlates(form.availablePlatesKg.map((p) => toDisplayWeight(p, unit)).join(', '))
            setForm({ ...form, weightUnit: unit })
          }}>
            <option value="Kg">kg</option><option value="Lb">lb</option>
          </select>
        </label>
        <label className="text-sm">{t('training.settings.distanceUnit')}
          <select className="system-input" value={form.distanceUnit} onChange={(e) => setForm({ ...form, distanceUnit: e.target.value as UserSettings['distanceUnit'] })}>
            <option value="Km">km</option><option value="Mi">mi</option>
          </select>
        </label>
      </fieldset>
      <label className="block text-sm">{t('training.settings.bar', { unit: weightLabel(form.weightUnit) })}
        <WeightField label={t('training.settings.bar', { unit: weightLabel(form.weightUnit) })} kg={form.barWeightKg} unit={form.weightUnit} onChange={(v) => setForm({ ...form, barWeightKg: v ?? 0 })} />
      </label>
      <label className="block text-sm">{t('training.settings.plates', { unit: weightLabel(form.weightUnit) })}
        <input className="system-input" value={plates} onChange={(e) => setPlates(e.target.value)} />
        <span className="text-xs text-slate-500">{t('training.settings.platesHint')}</span>
      </label>
      <label className="block text-sm">{t('training.settings.rest')}
        <NumberField label={t('training.settings.rest')} value={form.defaultRestSeconds} onChange={(v) => setForm({ ...form, defaultRestSeconds: Math.round(v ?? 0) })} />
      </label>
      <div className="flex gap-4 text-sm">
        <label className="flex items-center gap-2"><input type="checkbox" checked={form.restSound} onChange={(e) => setForm({ ...form, restSound: e.target.checked })} />{t('training.settings.sound')}</label>
        <label className="flex items-center gap-2"><input type="checkbox" checked={form.restVibration} onChange={(e) => setForm({ ...form, restVibration: e.target.checked })} />{t('training.settings.vibration')}</label>
      </div>
      <button type="submit" className="system-button" disabled={save.isPending}>{t('common.save')}</button>
    </form>
  )
}
