import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { notify } from '../../system-ui/notificationStore'
import { adminCharacterApi } from '../character/characterApi'
import { RANKS, type CharacterVisualSettings } from '../character/types'
import { ErrorText, PageTitle } from './shared'

const NUMBERS = ['muscleFullAt', 'glowFullAt', 'speedFrom', 'speedFullAt', 'eyeGlowFullAt', 'tiredFatigue', 'sweatHours', 'celebrateHours', 'lookSlots'] as const

/** Stage 6 — how training shows on the character (H2, K1, K2) and the number of saved looks (K5). Parts live in Content. */
export function AdminCharacter() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const q = useQuery({ queryKey: ['admin', 'character-visuals'], queryFn: adminCharacterApi.settings })
  const [form, setForm] = useState<CharacterVisualSettings | null>(null)
  useEffect(() => { if (q.data) setForm(q.data) }, [q.data])
  const save = useMutation({
    mutationFn: () => adminCharacterApi.save(form!),
    onSuccess: (d) => { qc.setQueryData(['admin', 'character-visuals'], d); qc.invalidateQueries({ queryKey: ['character'] }); notify({ variant: 'success', title: t('common.saved') }) },
  })
  const factory = useMutation({ mutationFn: adminCharacterApi.factory, onSuccess: (d) => setForm(d) })
  if (!form) return <div><PageTitle>{t('admin.character.title')}</PageTitle><ErrorText error={q.error} /></div>

  return (
    <div className="max-w-3xl">
      <PageTitle>{t('admin.character.title')}</PageTitle>
      <p className="mb-3 text-sm text-slate-400">{t('admin.character.help')} <Link className="text-sky-300 underline" to="/admin/content">{t('admin.character.partsLink')}</Link></p>
      <ErrorText error={save.error} />
      <form className="flex flex-col gap-4" onSubmit={(e) => { e.preventDefault(); save.mutate() }}>
        <fieldset className="system-card grid gap-3 sm:grid-cols-3">
          <legend className="px-1 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('admin.character.visuals')}</legend>
          {NUMBERS.map((k) => (
            <label key={k} className="text-sm">{t(`admin.character.fields.${k}`)}
              <input className="system-input" type="number" step="any" value={form[k]} onChange={(e) => setForm({ ...form, [k]: Number(e.target.value) })} />
            </label>
          ))}
        </fieldset>
        <fieldset className="system-card">
          <legend className="px-1 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('admin.character.ranks')}</legend>
          <p className="mb-2 text-xs text-slate-400">{t('admin.character.ranksHelp')}</p>
          <table className="w-full text-sm">
            <thead><tr className="text-left text-slate-400"><th>{t('progress.rank')}</th><th>{t('admin.character.rankLevel')}</th><th>{t('admin.character.rankColor')}</th></tr></thead>
            <tbody>
              {RANKS.map((r, i) => (
                <tr key={r}>
                  <td className="py-1 font-bold" style={{ color: form.rankColors[i] }}>{r}</td>
                  <td><input className="system-input w-24" type="number" min={1} value={form.rankLevels[i]} disabled={i === 0}
                    onChange={(e) => setForm({ ...form, rankLevels: form.rankLevels.map((v, j) => (j === i ? Number(e.target.value) : v)) })} /></td>
                  <td><input type="color" aria-label={`${r} ${t('admin.character.rankColor')}`} value={form.rankColors[i]}
                    onChange={(e) => setForm({ ...form, rankColors: form.rankColors.map((v, j) => (j === i ? e.target.value : v)) })} /></td>
                </tr>
              ))}
            </tbody>
          </table>
        </fieldset>
        <div className="flex gap-2">
          <button className="system-button" disabled={save.isPending}>{t('common.save')}</button>
          <button type="button" className="system-button-ghost" onClick={() => factory.mutate()}>{t('admin.balanceDefaults')}</button>
        </div>
      </form>
    </div>
  )
}
