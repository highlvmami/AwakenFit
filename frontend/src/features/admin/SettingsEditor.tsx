import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { notify } from '../../system-ui/notificationStore'
import { ErrorText } from './shared'

/**
 * Editor for one admin-editable settings object (validated by the server, audited with before/after). Every number of a
 * stage lives in one of these, so nothing needs a code change to tune. Shows the factory values next to the editor.
 */
export function SettingsEditor<T>({ queryKey, load, defaults, save, help }: {
  queryKey: string
  load: () => Promise<T>
  defaults: () => Promise<T>
  save: (value: T) => Promise<T>
  help?: string
}) {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const current = useQuery({ queryKey: ['admin-settings', queryKey], queryFn: load })
  const [text, setText] = useState('')
  const [parseError, setParseError] = useState<string | null>(null)
  useEffect(() => { if (current.data) setText(JSON.stringify(current.data, null, 2)) }, [current.data])

  const mutation = useMutation({
    mutationFn: (value: T) => save(value),
    onSuccess: (value) => {
      qc.setQueryData(['admin-settings', queryKey], value)
      notify({ variant: 'success', title: t('admin.settingsEditor.saved') })
    },
  })

  const submit = () => {
    try {
      const value = JSON.parse(text) as T
      setParseError(null)
      mutation.mutate(value)
    } catch (e) {
      setParseError((e as Error).message)
    }
  }

  const resetToDefaults = async () => setText(JSON.stringify(await defaults(), null, 2))

  return (
    <div className="flex flex-col gap-2">
      {help && <p className="text-sm text-slate-400">{help}</p>}
      <textarea className="system-input h-[28rem] font-mono text-xs" spellCheck={false} value={text} onChange={(e) => setText(e.target.value)}
        aria-label={t('admin.settingsEditor.json')} />
      {parseError && <p role="alert" className="text-sm text-red-300">{t('admin.settingsEditor.invalidJson', { message: parseError })}</p>}
      <ErrorText error={mutation.error ?? current.error} />
      <div className="flex flex-wrap gap-2">
        <button type="button" className="system-button" disabled={mutation.isPending || !text} onClick={submit}>{t('common.save')}</button>
        <button type="button" className="system-button-ghost" onClick={() => current.data && setText(JSON.stringify(current.data, null, 2))}>
          {t('admin.settingsEditor.revert')}
        </button>
        <button type="button" className="system-button-ghost" onClick={() => void resetToDefaults()}>{t('admin.settingsEditor.defaults')}</button>
      </div>
    </div>
  )
}
