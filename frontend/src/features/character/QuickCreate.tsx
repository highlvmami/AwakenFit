import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ErrorText } from '../admin/shared'
import { loc } from '../training/types'
import { CharacterView } from './CharacterView'
import { useCharacter, useQuality, useSaveCharacter } from './hooks'
import { partsOf, wear } from './logic'
import { BODY_TYPES, GENDERS, type CharacterAppearance } from './types'

const SKIN = ['#f5d0b5', '#e8b48f', '#c68e6a', '#a0694a', '#7a4a2e', '#4a2c1a']
const HAIR = ['#1f1b24', '#6b4423', '#e5c07b', '#d4d4d8', '#b91c1c', '#2563eb']

/** G6 — "karakter oluşturma" inside the Awakening: body, skin and hair with a live 3D preview. The full editor has the rest. */
export function QuickCreate({ onDone, action }: { onDone: () => void; action: (submit: () => void, pending: boolean) => React.ReactNode }) {
  const { t, i18n } = useTranslation()
  const q = useCharacter()
  const quality = useQuality()
  const save = useSaveCharacter()
  const [draft, setDraft] = useState<CharacterAppearance | null>(null)
  useEffect(() => { if (q.data && !draft) setDraft(q.data.appearance) }, [q.data, draft])
  if (!q.data || !draft) return <p className="text-sm text-slate-400">{t('common.loading')}</p>
  const c = q.data
  const chip = (on: boolean) => `rounded-sm border px-2 py-1 text-sm ${on ? 'border-sky-300 bg-sky-400/15 text-sky-100' : 'border-slate-600 text-slate-300'}`
  return (
    <div className="grid gap-3 sm:grid-cols-2">
      <CharacterView className="h-64 w-full overflow-hidden rounded-sm border border-sky-900/60 sm:h-80" appearance={draft} parts={c.parts}
        visual={c.visual} quality={quality} camera="front" label={t('character.previewLabel')} />
      <div className="grid content-start gap-3">
        <div className="flex flex-wrap gap-2" role="group" aria-label={t('character.gender.title')}>
          {GENDERS.map((g) => <button key={g} type="button" aria-pressed={(draft.gender ?? 'male') === g} className={chip((draft.gender ?? 'male') === g)}
            onClick={() => setDraft({ ...draft, gender: g })}>{t(`character.gender.${g}`)}</button>)}
        </div>
        <div className="flex flex-wrap gap-2">
          {BODY_TYPES.map((b) => <button key={b} type="button" aria-pressed={draft.body.type === b} className={chip(draft.body.type === b)}
            onClick={() => setDraft({ ...draft, body: { ...draft.body, type: b } })}>{t(`character.bodyTypes.${b}`)}</button>)}
        </div>
        <div className="flex flex-wrap gap-2" role="group" aria-label={t('character.skin')}>
          {SKIN.map((s) => <button key={s} type="button" aria-label={s} aria-pressed={draft.skinColor === s} onClick={() => setDraft({ ...draft, skinColor: s })}
            className={`h-7 w-7 rounded-full border-2 ${draft.skinColor === s ? 'border-sky-300' : 'border-slate-700'}`} style={{ background: s }} />)}
        </div>
        <div className="flex flex-wrap gap-2">
          {partsOf(c.parts, 'hair').filter((p) => p.unlocked).map((p) => (
            <button key={p.key} type="button" aria-pressed={draft.parts.hair === p.key} className={chip(draft.parts.hair === p.key)}
              onClick={() => setDraft(wear(draft, 'hair', p.key))}>{loc(p.name, i18n.language)}</button>
          ))}
        </div>
        <div className="flex flex-wrap gap-2" role="group" aria-label={t('character.hairColor')}>
          {HAIR.map((s) => <button key={s} type="button" aria-label={s} aria-pressed={draft.hairColor === s} onClick={() => setDraft({ ...draft, hairColor: s, beardColor: s })}
            className={`h-7 w-7 rounded-full border-2 ${draft.hairColor === s ? 'border-sky-300' : 'border-slate-700'}`} style={{ background: s }} />)}
        </div>
        <p className="text-xs text-slate-500">{t('onboarding.character.more')}</p>
        <ErrorText error={save.error} />
        {action(() => save.mutate(draft, { onSuccess: onDone }), save.isPending)}
      </div>
    </div>
  )
}
