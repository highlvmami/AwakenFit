import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { notify } from '../../system-ui/notificationStore'
import { adminApi, type VersionInfoInput } from './adminApi'
import { ErrorText, PageTitle } from './shared'

/** Spec §3 — edit webVersion / native versions / APK URL + SHA-256 / changelog. Every save is audited. */
export function AdminVersion() {
  const { t } = useTranslation()
  const queryClient = useQueryClient()
  const q = useQuery({ queryKey: ['admin', 'version'], queryFn: adminApi.version })
  const [form, setForm] = useState<VersionInfoInput | null>(null)
  useEffect(() => { if (q.data) setForm(q.data) }, [q.data])

  const save = useMutation({
    mutationFn: (v: VersionInfoInput) => adminApi.updateVersion(v),
    onSuccess: () => {
      notify({ title: t('common.saved'), variant: 'success' })
      void queryClient.invalidateQueries({ queryKey: ['admin'] })
    },
  })

  if (!form) return <p>{t('common.loading')}</p>
  const field = (k: keyof VersionInfoInput, label: string, hint?: string) => (
    <label className="block text-sm">
      <span className="text-slate-300">{label}</span>
      <input className="system-input font-mono" value={form[k] ?? ''} onChange={(e) => setForm({ ...form, [k]: e.target.value })} />
      {hint && <span className="text-xs text-slate-500">{hint}</span>}
    </label>
  )

  return (
    <div className="max-w-xl">
      <PageTitle>{t('admin.version')}</PageTitle>
      <form className="system-card space-y-3" onSubmit={(e) => { e.preventDefault(); save.mutate(form) }}>
        {field('webVersion', t('admin.versionForm.webVersion'), t('admin.versionForm.webHint'))}
        {field('minNativeVersion', t('admin.versionForm.minNative'), t('admin.versionForm.minHint'))}
        {field('latestNativeVersion', t('admin.versionForm.latestNative'), t('admin.versionForm.latestHint'))}
        {field('apkUrl', t('admin.versionForm.apkUrl'))}
        {field('apkSha256', t('admin.versionForm.apkSha256'))}
        <label className="block text-sm">
          <span className="text-slate-300">{t('admin.versionForm.changelog')}</span>
          <textarea className="system-input min-h-32" value={form.changelog} onChange={(e) => setForm({ ...form, changelog: e.target.value })} />
        </label>
        <ErrorText error={save.error} />
        <button type="submit" className="system-button" disabled={save.isPending}>{t('common.save')}</button>
      </form>
    </div>
  )
}
