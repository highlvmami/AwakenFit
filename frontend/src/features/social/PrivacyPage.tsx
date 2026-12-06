import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { translateError } from '../../lib/apiError'
import { notify } from '../../system-ui/notificationStore'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { SkeletonList } from '../../system-ui/states'
import { usePrivacy } from './hooks'
import { SOCIAL_KEY } from './realtime'
import { socialApi } from './socialApi'
import type { FeedSharing, Privacy } from './types'

const SHARING: (keyof FeedSharing)[] = ['workouts', 'levelUps', 'records', 'achievements', 'combat', 'photos']

/** L8 / D6 — online status and what friends see in the feed. Profile visibility stays on the profile edit page. */
export function PrivacyPage() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const q = usePrivacy()
  const [form, setForm] = useState<Privacy | null>(null)
  useEffect(() => { if (q.data) setForm(q.data) }, [q.data])
  const save = useMutation({
    mutationFn: (p: Privacy) => socialApi.savePrivacy({ showOnline: p.showOnline, sharing: p.sharing }),
    onSuccess: (d) => { qc.setQueryData([...SOCIAL_KEY, 'privacy'], d); void qc.invalidateQueries({ queryKey: ['feed'] }); notify({ variant: 'success', title: t('common.saved') }) },
    onError: (e) => notify({ variant: 'danger', title: translateError(e) }, 'danger'),
  })
  if (!form) return <div className="mx-auto max-w-2xl"><SkeletonList rows={2} /></div>
  return (
    <div className="mx-auto max-w-2xl">
      <SystemWindow title={t('social.privacy.title')}>
        <form className="space-y-4 text-sm" onSubmit={(e) => { e.preventDefault(); save.mutate(form) }}>
          <p className="text-xs text-slate-400">
            {t('social.privacy.visibility', { value: t(`social.privacy.visibilities.${form.visibility}`) })}{' '}
            <Link to="/profile/edit" className="text-sky-300 underline">{t('progress.editProfile')}</Link>
          </p>
          <label className="flex items-center gap-2">
            <input type="checkbox" checked={form.showOnline} onChange={(e) => setForm({ ...form, showOnline: e.target.checked })} />{t('social.privacy.showOnline')}
          </label>
          <fieldset className="space-y-1">
            <legend className="mb-1 text-xs tracking-widest text-sky-300 uppercase">{t('social.privacy.sharing')}</legend>
            {SHARING.map((k) => (
              <label key={k} className="flex items-center gap-2">
                <input type="checkbox" checked={form.sharing[k]} onChange={(e) => setForm({ ...form, sharing: { ...form.sharing, [k]: e.target.checked } })} />
                {t(`social.privacy.kinds.${k}`)}
              </label>
            ))}
            <p className="text-xs text-slate-500">{t('social.privacy.sharingHelp')}</p>
          </fieldset>
          <button className="system-button" disabled={save.isPending}>{t('common.save')}</button>
        </form>
      </SystemWindow>
    </div>
  )
}
