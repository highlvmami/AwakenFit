import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { adminCharacterApi } from '../character/characterApi'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { notify } from '../../system-ui/notificationStore'
import { adminProgressApi } from '../progress/progressApi'
import { STAT_CODES, type GameBalance } from '../progress/types'
import { ErrorText, PageTitle } from './shared'
import { adminUiApi } from '../ui/uiApi'

/** Stage 3 — edit one user's level/XP, training stats and bonus points; temporary password; reset. Everything is audited. */
export function AdminUserProgressPanel({ userId, userName, onClose }: { userId: string; userName: string; onClose: () => void }) {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const q = useQuery({ queryKey: ['admin', 'progress', userId], queryFn: () => adminProgressApi.progress(userId) })
  const [xp, setXp] = useState(0)
  const [bonus, setBonus] = useState(0)
  const [stats, setStats] = useState<Record<string, number>>({})
  const [reason, setReason] = useState('')
  const [temp, setTemp] = useState<string | null>(null)
  const [confirmReset, setConfirmReset] = useState(false)

  useEffect(() => {
    if (!q.data) return
    setXp(q.data.totalXp)
    setStats(Object.fromEntries(q.data.stats.map((s) => [s.code, s.training])))
    setBonus(Math.max(0, q.data.freePoints + q.data.stats.reduce((a, s) => a + s.allocated, 0) - (q.data.level - 1) * q.data.pointsPerLevel))
  }, [q.data])

  const onDone = (title: string) => {
    void qc.invalidateQueries({ queryKey: ['admin', 'progress', userId] })
    notify({ variant: 'success', title })
  }
  const save = useMutation({
    mutationFn: () => adminProgressApi.update(userId, { totalXp: xp, trainingStats: stats, bonusPoints: bonus, reason: reason || 'admin edit' }),
    onSuccess: () => onDone(t('common.saved')),
  })
  const reset = useMutation({ mutationFn: () => adminProgressApi.reset(userId), onSuccess: () => { setConfirmReset(false); onDone(t('admin.progress.resetDone')) } })
  const tempPw = useMutation({ mutationFn: () => adminProgressApi.temporaryPassword(userId), onSuccess: (r) => setTemp(r.password) })
  const characterReset = useMutation({ mutationFn: () => adminCharacterApi.reset(userId), onSuccess: () => notify({ variant: 'success', title: t('admin.character.resetDone') }) })
  const onboarding = useMutation({ mutationFn: () => adminUiApi.resetOnboarding(userId), onSuccess: () => notify({ variant: 'success', title: t('admin.interface.onboardingReset') }) })

  return (
    <section className="system-card mt-4" aria-label={t('admin.progress.title', { name: userName })}>
      <div className="mb-3 flex items-center justify-between">
        <h2 className="font-semibold text-sky-200">{t('admin.progress.title', { name: userName })}</h2>
        <button type="button" className="system-button-ghost px-2 py-1 text-xs" onClick={onClose}>{t('common.close')}</button>
      </div>
      <ErrorText error={q.error ?? save.error ?? reset.error ?? tempPw.error ?? onboarding.error} />
      {q.data && (
        <form className="grid gap-3" onSubmit={(e) => { e.preventDefault(); save.mutate() }}>
          <p className="text-sm text-slate-300">{t('admin.progress.summary', { level: q.data.level, xp: q.data.totalXp, free: q.data.freePoints })}</p>
          <div className="grid gap-3 sm:grid-cols-2">
            <label className="text-sm">{t('admin.progress.totalXp')}<input className="system-input" type="number" min={0} value={xp} onChange={(e) => setXp(Number(e.target.value))} /></label>
            <label className="text-sm">{t('admin.progress.bonusPoints')}<input className="system-input" type="number" min={0} value={bonus} onChange={(e) => setBonus(Number(e.target.value))} /></label>
          </div>
          <fieldset className="grid grid-cols-3 gap-2 sm:grid-cols-9">
            <legend className="mb-1 text-sm">{t('admin.progress.trainingStats')}</legend>
            {STAT_CODES.map((c) => (
              <label key={c} className="text-xs">{c}<input className="system-input px-1" type="number" min={0} max={999} value={stats[c] ?? 0} onChange={(e) => setStats({ ...stats, [c]: Number(e.target.value) })} /></label>
            ))}
          </fieldset>
          <label className="text-sm">{t('admin.progress.reason')}<input className="system-input" value={reason} maxLength={200} onChange={(e) => setReason(e.target.value)} /></label>
          <div className="flex flex-wrap gap-2">
            <button type="submit" className="system-button" disabled={save.isPending}>{t('common.save')}</button>
            <button type="button" className="system-button-ghost" onClick={() => tempPw.mutate()} disabled={tempPw.isPending}>{t('admin.progress.tempPassword')}</button>
            <button type="button" className="system-button-ghost" onClick={() => onboarding.mutate()} disabled={onboarding.isPending}>{t('admin.interface.resetOnboarding')}</button>
            <button type="button" className="system-button-ghost" onClick={() => characterReset.mutate()} disabled={characterReset.isPending}>{t('admin.character.reset')}</button>
            <button type="button" className="system-button-danger" onClick={() => setConfirmReset(true)}>{t('admin.progress.reset')}</button>
          </div>
        </form>
      )}
      {temp && (
        <SystemWindow modal variant="warning" title={t('admin.progress.tempPassword')} onClose={() => setTemp(null)}
          actions={<button type="button" className="system-button" onClick={() => setTemp(null)}>{t('common.close')}</button>}>
          <p className="text-sm">{t('admin.progress.tempHelp')}</p>
          <p className="mt-2 select-all rounded bg-slate-900 p-2 text-center font-mono text-lg tracking-widest text-amber-200">{temp}</p>
        </SystemWindow>
      )}
      {confirmReset && (
        <SystemWindow modal variant="danger" title={t('admin.progress.reset')} onClose={() => setConfirmReset(false)}
          actions={<>
            <button type="button" className="system-button-danger" disabled={reset.isPending} onClick={() => reset.mutate()}>{t('common.confirm')}</button>
            <button type="button" className="system-button-ghost" onClick={() => setConfirmReset(false)}>{t('common.cancel')}</button>
          </>}>
          <p>{t('admin.progress.resetConfirm', { name: userName })}</p>
        </SystemWindow>
      )}
    </section>
  )
}

/** Stage 3 — every number of the progression system (spec §4), grouped by section. */
export function AdminBalance() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const q = useQuery({ queryKey: ['admin', 'balance'], queryFn: adminProgressApi.balance })
  const [form, setForm] = useState<GameBalance | null>(null)
  useEffect(() => { if (q.data) setForm(q.data) }, [q.data])
  const save = useMutation({
    mutationFn: () => adminProgressApi.saveBalance(form!),
    onSuccess: (b) => { qc.setQueryData(['admin', 'balance'], b); notify({ variant: 'success', title: t('common.saved') }) },
  })
  const defaults = useMutation({ mutationFn: adminProgressApi.balanceDefaults, onSuccess: (b) => setForm(b) })

  return (
    <div className="max-w-4xl">
      <PageTitle>{t('admin.balance')}</PageTitle>
      <p className="mb-3 text-sm text-slate-400">{t('admin.balanceHelp')}</p>
      <ErrorText error={q.error ?? save.error} />
      {form && (
        <form className="flex flex-col gap-4" onSubmit={(e) => { e.preventDefault(); save.mutate() }}>
          {Object.entries(form).map(([section, values]) => (
            <fieldset key={section} className="system-card">
              <legend className="px-1 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t(`admin.balanceSections.${section}`, { defaultValue: section })}</legend>
              <div className="grid gap-2 sm:grid-cols-3">
                {Object.entries(values).map(([key, value]) => (
                  <label key={key} className="text-xs text-slate-300">{t(`admin.balanceKeys.${key}`, { defaultValue: key })}
                    <input className="system-input" type="number" step="any" value={value}
                      onChange={(e) => setForm({ ...form, [section]: { ...values, [key]: Number(e.target.value) } })} />
                  </label>
                ))}
              </div>
            </fieldset>
          ))}
          <div className="flex gap-2">
            <button type="submit" className="system-button" disabled={save.isPending}>{t('common.save')}</button>
            <button type="button" className="system-button-ghost" onClick={() => defaults.mutate()}>{t('admin.balanceDefaults')}</button>
          </div>
        </form>
      )}
    </div>
  )
}
