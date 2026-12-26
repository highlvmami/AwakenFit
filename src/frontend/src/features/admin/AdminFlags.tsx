import { Glyph } from '../../system-ui/Glyph'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { adminApi, type FeatureFlag, type FlagInput } from './adminApi'
import { Empty, ErrorText, PageTitle } from './shared'

const split = (s: string) => s.split(',').map((x) => x.trim()).filter(Boolean)
const blank: FlagInput = { key: '', description: '', enabled: false, rolloutPercent: 100, allowedRoles: [], allowedUserIds: [] }

function FlagEditor({ initial, isNew, onDone }: { initial: FlagInput; isNew: boolean; onDone: () => void }) {
  const { t } = useTranslation()
  const queryClient = useQueryClient()
  const [f, setF] = useState(initial)
  const [roles, setRoles] = useState(initial.allowedRoles.join(', '))
  const [users, setUsers] = useState(initial.allowedUserIds.join(', '))
  const save = useMutation({
    mutationFn: () => {
      const body = { ...f, allowedRoles: split(roles), allowedUserIds: split(users) }
      return isNew ? adminApi.createFlag(body) : adminApi.updateFlag(body)
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['admin', 'flags'] })
      void queryClient.invalidateQueries({ queryKey: ['features'] })
      onDone()
    },
  })

  return (
    <form className="space-y-2" onSubmit={(e) => { e.preventDefault(); save.mutate() }}>
      {isNew && (
        <label className="block text-sm">{t('admin.flagsForm.key')}
          <input className="system-input" value={f.key} onChange={(e) => setF({ ...f, key: e.target.value })} required />
        </label>
      )}
      <label className="block text-sm">{t('admin.flagsForm.description')}
        <input className="system-input" value={f.description} onChange={(e) => setF({ ...f, description: e.target.value })} />
      </label>
      <label className="flex items-center gap-2 text-sm">
        <input type="checkbox" checked={f.enabled} onChange={(e) => setF({ ...f, enabled: e.target.checked })} /> {t('admin.flagsForm.enabled')}
      </label>
      <label className="block text-sm">{t('admin.flagsForm.rollout')}: {f.rolloutPercent}%
        <input type="range" min={0} max={100} className="w-full" value={f.rolloutPercent} onChange={(e) => setF({ ...f, rolloutPercent: Number(e.target.value) })} />
      </label>
      <label className="block text-sm">{t('admin.flagsForm.roles')}
        <input className="system-input" value={roles} onChange={(e) => setRoles(e.target.value)} placeholder="Admin, Moderator" />
      </label>
      <label className="block text-sm">{t('admin.flagsForm.users')}
        <input className="system-input" value={users} onChange={(e) => setUsers(e.target.value)} />
      </label>
      <ErrorText error={save.error} />
      <div className="flex gap-2">
        <button type="submit" className="system-button" disabled={save.isPending}>{t('common.save')}</button>
        <button type="button" className="system-button-ghost" onClick={onDone}>{t('common.cancel')}</button>
      </div>
    </form>
  )
}

/** O6 — list and edit feature flags (full targeting UI is completed in stage 13). */
export function AdminFlags() {
  const { t } = useTranslation()
  const queryClient = useQueryClient()
  const flags = useQuery({ queryKey: ['admin', 'flags'], queryFn: adminApi.flags })
  const [editing, setEditing] = useState<string | null>(null)
  const remove = useMutation({
    mutationFn: adminApi.deleteFlag,
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['admin', 'flags'] }),
  })

  const toInput = (f: FeatureFlag): FlagInput => ({ key: f.key, description: f.description, enabled: f.enabled, rolloutPercent: f.rolloutPercent, allowedRoles: f.allowedRoles, allowedUserIds: f.allowedUserIds })

  return (
    <div>
      <PageTitle>{t('admin.flags')}</PageTitle>
      <ErrorText error={flags.error ?? remove.error} />
      <button type="button" className="system-button mb-3" onClick={() => setEditing('__new__')}>{t('admin.flagsForm.new')}</button>
      {editing === '__new__' && <div className="system-card mb-3"><FlagEditor initial={blank} isNew onDone={() => setEditing(null)} /></div>}
      <div className="space-y-2">
        {flags.data?.map((f) => (
          <div key={f.key} className="system-card">
            {editing === f.key ? (
              <FlagEditor initial={toInput(f)} isNew={false} onDone={() => setEditing(null)} />
            ) : (
              <div className="flex flex-wrap items-center justify-between gap-2">
                <div>
                  <p className="font-mono text-sm text-sky-200">{f.key}
                    <span className={`ml-2 rounded-sm px-1.5 text-xs ${f.enabled ? 'bg-emerald-500/20 text-emerald-300' : 'bg-slate-600/30 text-slate-400'}`}>
                      {f.enabled ? 'ON' : 'OFF'}
                    </span>
                  </p>
                  <p className="text-xs text-slate-400">{f.description} · {f.rolloutPercent}%{f.allowedRoles.length ? ` · ${f.allowedRoles.join(', ')}` : ''}</p>
                </div>
                <div className="flex gap-2">
                  <button type="button" className="system-button-ghost px-2 py-1 text-xs" onClick={() => setEditing(f.key)}><Glyph e="✎" /></button>
                  <button type="button" className="system-button-danger px-2 py-1 text-xs"
                    onClick={() => window.confirm(t('admin.flagsForm.deleteConfirm', { key: f.key })) && remove.mutate(f.key)}>
                    {t('common.delete')}
                  </button>
                </div>
              </div>
            )}
          </div>
        ))}
        {flags.data?.length === 0 && <Empty />}
      </div>
    </div>
  )
}
