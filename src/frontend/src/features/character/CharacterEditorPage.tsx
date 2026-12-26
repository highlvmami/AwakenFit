import { Glyph } from '../../system-ui/Glyph'
import { useEffect, useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { ErrorText } from '../admin/shared'
import { notify } from '../../system-ui/notificationStore'
import { SkeletonGrid } from '../../system-ui/states'
import { loc } from '../training/types'
import { characterApi } from './characterApi'
import { CharacterView } from './CharacterView'
import { useCharacter, useCharacterMutation, useQuality, useSaveCharacter } from './hooks'
import { clampBody, isWorn, partsOf, unlockText, wear, type CameraPreset } from './logic'
import { PhotoMode } from './PhotoMode'
import {
  BODY_KEYS, BODY_MAX, BODY_MIN, BODY_TYPES, GENDERS, CLOTHING_SLOTS, OPTIONAL_SLOTS, type CharacterAppearance, type Part, type Slot,
} from './types'
import type { GearLooks } from './types'
import type { LookOverride } from '../economy/types'

const TABS = ['body', 'face', 'hair', 'marks', 'outfit', 'accessories', 'pose', 'profile', 'looks'] as const
type Tab = (typeof TABS)[number]

const TAB_SLOTS: Record<Tab, Slot[]> = {
  body: [],
  face: ['eyes', 'brows', 'nose', 'mouth'],
  hair: ['hair', 'beard'],
  marks: ['mark'],
  outfit: ['costume', 'head', 'torso', 'hands', 'legs', 'feet'],
  accessories: ['accessory'],
  pose: ['pose', 'expression'],
  profile: ['background', 'frame'],
  looks: [],
}
const TAB_CAMERA: Partial<Record<Tab, CameraPreset>> = { face: 'portrait', hair: 'portrait', marks: 'threeQuarter' }

const SKIN_TONES = ['#f5d0b5', '#e8b48f', '#c68e6a', '#a0694a', '#7a4a2e', '#4a2c1a']
const HAIR_COLORS = ['#1f1b24', '#3b2314', '#6b4423', '#b8860b', '#e5c07b', '#d4d4d8', '#b91c1c', '#2563eb', '#7c3aed']
const EYE_COLORS = ['#3b2a1a', '#2563eb', '#15803d', '#78716c', '#a16207', '#7c3aed', '#dc2626']

function Swatches({ value, colors, onChange, label }: { value: string; colors: string[]; onChange: (c: string) => void; label: string }) {
  return (
    <div className="flex flex-wrap items-center gap-2" role="group" aria-label={label}>
      {colors.map((c) => (
        <button key={c} type="button" aria-label={c} aria-pressed={value.toLowerCase() === c}
          className={`h-7 w-7 rounded-full border-2 ${value.toLowerCase() === c ? 'border-sky-300' : 'border-slate-700'}`} style={{ background: c }}
          onClick={() => onChange(c)} />
      ))}
      <input type="color" value={value} aria-label={label} className="h-7 w-10 cursor-pointer rounded border border-slate-700 bg-transparent" onChange={(e) => onChange(e.target.value)} />
    </div>
  )
}

/** Stage 6 — detailed character editor (spec §8). The preview updates live; nothing is stored until Save. */
export function CharacterEditorPage() {
  const { t, i18n } = useTranslation()
  const q = useCharacter()
  const quality = useQuality()
  const save = useSaveCharacter()
  const [draft, setDraft] = useState<CharacterAppearance | null>(null)
  const [tab, setTab] = useState<Tab>('body')
  const [photo, setPhoto] = useState(false)
  const [lookNames, setLookNames] = useState<Record<number, string>>({})
  const saveLook = useCharacterMutation(({ slot, name }: { slot: number; name: string }) => characterApi.saveLook(slot, name))
  const applyLook = useCharacterMutation((slot: number) => characterApi.applyLook(slot))
  const deleteLook = useCharacterMutation((slot: number) => characterApi.deleteLook(slot))

  useEffect(() => { if (q.data && !draft) setDraft(q.data.appearance) }, [q.data, draft])
  useEffect(() => { if (applyLook.data) setDraft(applyLook.data.appearance) }, [applyLook.data])

  const dirty = useMemo(() => !!draft && !!q.data && JSON.stringify(draft) !== JSON.stringify(q.data.appearance), [draft, q.data])

  if (q.isLoading || !draft || !q.data) return <div className="mx-auto max-w-5xl"><SkeletonGrid cells={6} /></div>
  const c = q.data
  const set = (a: CharacterAppearance) => setDraft(a)

  const partButton = (slot: Slot, p: Part) => {
    const worn = isWorn(draft, slot, p.key)
    const lock = !p.unlocked && !isWorn(c.appearance, slot, p.key) ? unlockText(p.unlock) : null
    return (
      <button key={p.key} type="button" disabled={!!lock} aria-pressed={worn} title={lock ? t(lock.key, lock.values) : undefined}
        className={`rounded border px-3 py-2 text-left text-sm ${worn ? 'border-sky-300 bg-sky-950/60 text-sky-100' : 'border-slate-700 hover:border-slate-500'} disabled:cursor-not-allowed disabled:opacity-50`}
        onClick={() => set(wear(draft, slot, p.key))}>
        {lock && <span aria-hidden><Glyph e="🔒" /> </span>}{loc(p.name, i18n.language)}
        {lock && <span className="block text-[11px] text-slate-400">{t(lock.key, lock.values)}</span>}
      </button>
    )
  }

  const slotSection = (slot: Slot) => {
    const list = partsOf(c.parts, slot)
    if (list.length === 0) return null
    const clothing = (CLOTHING_SLOTS as readonly string[]).includes(slot)
    const wornKey = draft.parts[slot as keyof typeof draft.parts]
    return (
      <fieldset key={slot} className="grid gap-2">
        <legend className="mb-1 text-sm text-slate-300">
          {t(`character.slots.${slot}`)}
          {slot === 'mark' && ` (${draft.marks.length}/3)`}{slot === 'accessory' && ` (${draft.accessories.length}/3)`}
        </legend>
        <div className="flex flex-wrap gap-2">
          {(OPTIONAL_SLOTS.includes(slot) || slot === 'mark' || slot === 'accessory') && (
            <button type="button" aria-pressed={slot === 'mark' ? draft.marks.length === 0 : slot === 'accessory' ? draft.accessories.length === 0 : !wornKey}
              className="rounded border border-slate-700 px-3 py-2 text-sm text-slate-400 hover:border-slate-500" onClick={() => set(wear(draft, slot, null))}>
              {t('character.none')}
            </button>
          )}
          {list.map((p) => partButton(slot, p))}
        </div>
        {clothing && wornKey && (
          <Swatches label={t('character.colorOf', { slot: t(`character.slots.${slot}`) })}
            value={draft.colors[slot as keyof typeof draft.colors] ?? c.parts.find((p) => p.key === wornKey)?.color ?? '#64748b'}
            colors={['#0f172a', '#1e3a8a', '#374151', '#e5e7eb', '#b91c1c', '#15803d', '#7c3aed', '#f97316']}
            onChange={(v) => set({ ...draft, colors: { ...draft.colors, [slot]: v } })} />
        )}
      </fieldset>
    )
  }

  const submit = () => save.mutate(draft, {
    onSuccess: () => notify({ variant: 'success', title: t('character.saved') }),
  })

  return (
    <div className="mx-auto grid max-w-6xl gap-4 lg:grid-cols-[minmax(0,5fr)_minmax(0,6fr)]">
      <div className="lg:sticky lg:top-4 lg:self-start">
        <CharacterView className="h-[55vh] min-h-80 w-full overflow-hidden rounded-sm border border-sky-900/60 lg:h-[70vh]"
          appearance={draft} parts={c.parts} visual={c.visual} quality={quality} gear={heldGear(c.gear)} companion={c.companion} camera={TAB_CAMERA[tab] ?? 'front'} label={t('character.previewLabel')} />
        <p className="mt-2 text-xs text-slate-500">{t('character.dragHint')}</p>
        <div className="mt-2 flex flex-wrap gap-2">
          <button type="button" className="system-button" disabled={!dirty || save.isPending} onClick={submit}>{t('common.save')}</button>
          <button type="button" className="system-button-ghost" disabled={!dirty} onClick={() => setDraft(c.appearance)}>{t('character.revert')}</button>
          <button type="button" className="system-button-ghost" onClick={() => setPhoto(true)}><Glyph e="📸" /> {t('character.photo.open')}</button>
          <Link className="system-button-ghost" to="/profile">{t('character.toProfile')}</Link>
        </div>
        <ErrorText error={save.error ?? saveLook.error ?? applyLook.error ?? deleteLook.error} />
      </div>

      <div className="system-card grid content-start gap-4">
        <div role="tablist" aria-label={t('character.title')} className="flex flex-wrap gap-1">
          {TABS.map((x) => (
            <button key={x} type="button" role="tab" aria-selected={tab === x}
              className={`rounded px-3 py-1.5 text-sm ${tab === x ? 'bg-sky-900/60 text-sky-100' : 'text-slate-400 hover:text-slate-200'}`} onClick={() => setTab(x)}>
              {t(`character.tabs.${x}`)}
            </button>
          ))}
        </div>

        <div role="tabpanel" className="grid gap-4">
          {tab === 'body' && (
            <>
              <fieldset>
                <legend className="mb-1 text-sm text-slate-300">{t('character.gender.title')}</legend>
                <div className="flex gap-2">
                  {GENDERS.map((g) => (
                    <button key={g} type="button" aria-pressed={(draft.gender ?? 'male') === g}
                      className={`rounded border px-3 py-2 text-sm ${(draft.gender ?? 'male') === g ? 'border-sky-300 bg-sky-950/60' : 'border-slate-700'}`}
                      onClick={() => set({ ...draft, gender: g })}>{t(`character.gender.${g}`)}</button>
                  ))}
                </div>
              </fieldset>
              <fieldset>
                <legend className="mb-1 text-sm text-slate-300">{t('character.bodyType')}</legend>
                <div className="flex gap-2">
                  {BODY_TYPES.map((bt) => (
                    <button key={bt} type="button" aria-pressed={draft.body.type === bt}
                      className={`rounded border px-3 py-2 text-sm ${draft.body.type === bt ? 'border-sky-300 bg-sky-950/60' : 'border-slate-700'}`}
                      onClick={() => set({ ...draft, body: { ...draft.body, type: bt } })}>{t(`character.bodyTypes.${bt}`)}</button>
                  ))}
                </div>
              </fieldset>
              {BODY_KEYS.map((k) => (
                <label key={k} className="flex items-center gap-3 text-sm text-slate-300">
                  <span className="w-28">{t(`character.body.${k}`)}</span>
                  <input type="range" min={BODY_MIN} max={BODY_MAX} step={0.01} value={draft.body[k]} className="flex-1 accent-sky-400"
                    onChange={(e) => set({ ...draft, body: { ...draft.body, [k]: clampBody(Number(e.target.value)) } })} />
                  <span className="w-12 text-right">{Math.round(draft.body[k] * 100)}%</span>
                </label>
              ))}
              <div><p className="mb-1 text-sm text-slate-300">{t('character.skin')}</p>
                <Swatches label={t('character.skin')} value={draft.skinColor} colors={SKIN_TONES} onChange={(v) => set({ ...draft, skinColor: v })} /></div>
              <p className="text-xs text-slate-500">{t('character.statHint')}</p>
            </>
          )}
          {tab === 'face' && (
            <>
              <div><p className="mb-1 text-sm text-slate-300">{t('character.eyeColor')}</p>
                <Swatches label={t('character.eyeColor')} value={draft.eyeColor} colors={EYE_COLORS} onChange={(v) => set({ ...draft, eyeColor: v })} /></div>
              {TAB_SLOTS.face.map(slotSection)}
            </>
          )}
          {tab === 'hair' && (
            <>
              {slotSection('hair')}
              <div><p className="mb-1 text-sm text-slate-300">{t('character.hairColor')}</p>
                <Swatches label={t('character.hairColor')} value={draft.hairColor} colors={HAIR_COLORS} onChange={(v) => set({ ...draft, hairColor: v })} /></div>
              {slotSection('beard')}
              <div><p className="mb-1 text-sm text-slate-300">{t('character.beardColor')}</p>
                <Swatches label={t('character.beardColor')} value={draft.beardColor} colors={HAIR_COLORS} onChange={(v) => set({ ...draft, beardColor: v })} /></div>
            </>
          )}
          {['marks', 'outfit', 'accessories', 'pose', 'profile'].includes(tab) && TAB_SLOTS[tab].map(slotSection)}
          {tab === 'profile' && <p className="text-xs text-slate-500">{t('character.profileHint')}</p>}
          {tab === 'looks' && (
            <div className="grid gap-3">
              <p className="text-sm text-slate-400">{t('character.looksHelp')}</p>
              {Array.from({ length: c.lookSlots }, (_, i) => i + 1).map((slot) => {
                const look = c.looks.find((l) => l.slot === slot)
                const name = lookNames[slot] ?? look?.name ?? ''
                return (
                  <div key={slot} className="grid gap-2 rounded border border-slate-700 p-3 sm:grid-cols-[1fr_auto]">
                    <label className="text-sm text-slate-300">{t('character.lookSlot', { n: slot })}
                      <input className="system-input mt-1" maxLength={30} value={name} placeholder={t('character.lookName')}
                        onChange={(e) => setLookNames({ ...lookNames, [slot]: e.target.value })} />
                    </label>
                    <div className="flex flex-wrap items-end gap-2">
                      <button type="button" className="system-button-ghost" disabled={!name.trim() || dirty || saveLook.isPending}
                        title={dirty ? t('character.saveFirst') : undefined} onClick={() => saveLook.mutate({ slot, name: name.trim() })}>{t('character.saveLook')}</button>
                      <button type="button" className="system-button" disabled={!look || applyLook.isPending} onClick={() => applyLook.mutate(slot)}>{t('character.applyLook')}</button>
                      <button type="button" className="system-button-ghost" disabled={!look} onClick={() => deleteLook.mutate(slot)}>{t('common.delete')}</button>
                    </div>
                  </div>
                )
              })}
              {dirty && <p className="text-xs text-amber-300">{t('character.saveFirst')}</p>}
            </div>
          )}
        </div>
      </div>
      {photo && <PhotoMode appearance={draft} character={c} quality={quality} onClose={() => setPhoto(false)} />}
    </div>
  )
}

/** The editor shows the clothes being edited, so only gear that has no editor slot (weapon, necklace) is drawn over them. */
function heldGear(gear: GearLooks['gear']): Record<string, LookOverride> | null {
  if (!gear) return null
  return Object.fromEntries(Object.entries(gear).filter(([slot]) => slot === 'weapon' || slot === 'necklace'))
}
