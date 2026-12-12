import { Glyph } from '../../system-ui/Glyph'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { createContext, useContext, useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { notify } from '../../system-ui/notificationStore'
import { progressText } from '../quests/logic'
import { adminQuestsApi } from '../quests/questsApi'
import { CONTENT_TYPES, QUEST_METRICS, type ContentItem, type ContentType, type MotivationBalance } from '../quests/types'
import { loc, type Localized } from '../training/types'
import { useExerciseMap, useSports } from '../training/catalog'
import { Empty, ErrorText, PageTitle, tableClass } from './shared'
import { BONUS_KEYS, EFFECT_TYPES, EQUIP_SLOTS, ITEM_KINDS, OFFER_CATEGORIES, RARITIES } from '../economy/types'

const reward = { xp: 50, gold: 20, diamonds: 0, stats: { STR: 1 }, bonusPoints: 0, items: {} }
const text = (tr: string, en: string) => ({ tr, en })
const filter = { sportId: null, exerciseId: null, muscle: null, category: null }
const monsterStats = { hp: 100, damage: 10, defense: 0, hitRate: 85, dodgeRate: 5, critChance: 5, critDamage: 150, attackSpeed: 1, damageReduction: 0 }
const requirement = { metric: 'Workouts', filter, target: 1, days: 1 }

/** Starting point for a new item of each type; the server validates the full spec. */
export const CONTENT_TEMPLATES: Record<ContentType, Record<string, unknown>> = {
  quest: {
    name: text('Yeni görev', 'New quest'), description: text('', ''), hint: text('', ''), icon: '⚔️', kind: 'Daily', metric: 'Workouts',
    filter, baseTarget: 1, targetPerLevel: 0, minTarget: 1, maxTarget: 100, window: 'Day', reward, minLevel: 1, weight: 10, alwaysOffered: false,
  },
  achievement: {
    name: text('Yeni başarım', 'New achievement'), description: text('', ''), icon: '🏅', category: 'training', metric: 'Workouts', filter,
    secret: false, tiers: [{ tier: 'Bronze', threshold: 10, reward }, { tier: 'Silver', threshold: 50, reward }, { tier: 'Gold', threshold: 200, reward }],
  },
  chain: {
    name: text('Yeni zincir', 'New chain'), description: text('', ''), icon: '🔗', minLevel: 2,
    steps: [{ name: text('Adım 1', 'Step 1'), metric: 'DistanceKm', filter, target: 3, reward }],
  },
  combo: {
    name: text('Yeni kombo', 'New combo'), description: text('', ''), icon: '✨', minDistinctSports: 2, requiredCategories: [], reward,
  },
  message: { text: text('[SİSTEM] ...', '[SYSTEM] ...'), weight: 10, date: null },
  lock: { feature: 'new-feature', name: text('Yeni özellik', 'New feature'), minLevel: 5 },
  part: {
    name: text('Yeni parça', 'New part'), slot: 'hair', shape: 'short', params: {}, color: null, color2: null, isDefault: false,
    unlock: { kind: 'None', level: 0, achievement: null, rank: null, prestige: 0, event: null }, itemOnly: false,
  },
  item: {
    name: text('Yeni eşya', 'New item'), description: text('', ''), kind: 'Equipment', rarity: 'Common', icon: '🗡️', slot: 'weapon',
    stats: { STR: 1 }, bonuses: { physicalDamage: 5 }, set: null, look: { part: 'weapon-sword-iron', color: null }, minLevel: 1, value: 100,
    sellable: true, effect: null, drops: null, companion: null,
  },
  set: { name: text('Yeni set', 'New set'), pieces: [], tiers: [{ pieces: 2, stats: { STR: 1 }, bonuses: {} }, { pieces: 4, stats: { STR: 3 }, bonuses: {} }] },
  offer: { item: 'mat-stone', quantity: 1, priceGold: 100, priceDiamonds: 0, kind: 'Permanent', weight: 10, dailyLimit: 0, minLevel: 1, category: 'gear' },
  monster: { name: text('Yeni canavar', 'New monster'), description: text('', ''), icon: '👹', rank: 'E', stats: monsterStats, enrageBelow: 0, enrageMultiplier: 1.3 },
  gate: {
    name: text('Yeni kapı', 'New gate'), description: text('', ''), icon: '🌀', rank: 'E', minLevel: 1, requirement, waves: [['goblin', 'goblin']],
    reward: { ...reward, items: {} }, dailyClears: 1,
  },
  boss: {
    name: text('Yeni boss', 'New boss'), description: text('', ''), icon: '🐉', rank: 'C', stats: { ...monsterStats, hp: 1200, damage: 25 },
    enrageBelow: 0.3, enrageMultiplier: 1.3, minions: [], reward: { ...reward, items: {} }, minLevel: 5, weight: 10,
  },
  class: { name: text('Yeni sınıf', 'New class'), description: text('', ''), icon: '⚔️', color: '#38bdf8', primary: ['STR'], stats: { STR: 3 }, bonuses: {} },
  skill: {
    name: text('Yeni yetenek', 'New skill'), description: text('', ''), icon: '✨', class: null, kind: 'Active', tier: 1, requires: null, maxLevel: 5,
    minLevel: 1, effect: 'Damage', mpCost: 10, power: 20, powerPerLevel: 8, skillScale: 1, physicalScale: 0, cooldown: 2, stats: {}, bonuses: {},
  },
  title: { name: text('Yeni unvan', 'New title'), description: text('', ''), icon: '👑', unlock: 'Level', value: '10', tier: null, stats: { STR: 1 }, bonuses: {} },
  event: {
    name: text('Yeni olay', 'New event'), description: text('', ''), icon: '🔴', weight: 10, hours: 2, requirement, xpMultiplier: 2,
    reward: { ...reward, items: {} }, minLevel: 1,
  },
}

/** Sub-objects of an item that are optional: the form shows a button that adds them with these defaults. */
const OPTIONAL_OBJECTS: Record<string, Json> = {
  look: { part: '', color: null },
  effect: { type: 'XpBoost', amount: 1.25, hours: 4 },
  drops: { rolls: 1, goldMin: 0, goldMax: 0, diamondsMin: 0, diamondsMax: 0, entries: [{ item: 'mat-stone', weight: 10, min: 1, max: 1 }] },
  companion: { shape: 'wolf', color: '#94a3b8', stat: 'STR', perLevel: 0.2, maxBonus: 10 },
}

function specTitle(type: ContentType, spec: Record<string, unknown>, lang: string) {
  if (type === 'offer') return String(spec.item ?? '')
  const name = (type === 'message' ? spec.text : spec.name) as Localized | undefined
  const icon = typeof spec.icon === 'string' ? `` : ''
  return `${icon}${loc(name, lang)}`
}

function specInfo(type: ContentType, spec: Record<string, unknown>) {
  switch (type) {
    case 'quest': return `${spec.kind} · ${spec.metric} · ${spec.baseTarget} · Lv ${spec.minLevel}`
    case 'achievement': return `${spec.metric} · ${(spec.tiers as { threshold: number }[] | undefined)?.map((x) => x.threshold).join(' / ')}${spec.secret ? ' · secret' : ''}`
    case 'chain': return `${(spec.steps as unknown[] | undefined)?.length ?? 0} steps · Lv ${spec.minLevel}`
    case 'combo': return `${spec.minDistinctSports} sports · ${(spec.requiredCategories as string[] | undefined)?.join(', ') || '—'}`
    case 'message': return `w ${spec.weight}${spec.date ? ` · ${spec.date}` : ''}`
    case 'lock': return `${spec.feature} · Lv ${spec.minLevel}`
    case 'part': {
      const u = spec.unlock as { kind?: string; level?: number; achievement?: string; rank?: string } | null
      const lock = !u || u.kind === 'None' ? '' : ` · ${u.kind} ${u.level || u.achievement || u.rank || ''}`
      return `${spec.slot} · ${spec.shape}${spec.isDefault ? ' · default' : ''}${spec.itemOnly ? ' · item' : ''}${lock}`
    }
    case 'item': return `${spec.kind} · ${spec.rarity}${spec.slot ? ` · ${spec.slot}` : ''} · ${spec.value} G${Number(spec.minLevel) > 1 ? ` · Lv ${spec.minLevel}` : ''}`
    case 'set': return `${(spec.pieces as string[] | undefined)?.length ?? 0} pieces · ${(spec.tiers as { pieces: number }[] | undefined)?.map((x) => x.pieces).join('/')}`
    case 'offer': return `${spec.item} ×${spec.quantity} · ${spec.priceGold} G ${Number(spec.priceDiamonds) > 0 ? `${spec.priceDiamonds} D ` : ''}· ${spec.kind} · ${spec.category}`
  }
}

/** Stage 4 — quests, achievements, chains, combos, System messages and level locks: all data, edited here. */
export function AdminContent() {
  const { t, i18n } = useTranslation()
  const qc = useQueryClient()
  const [type, setType] = useState<ContentType>('quest')
  const [filter, setFilter] = useState('')
  const [editing, setEditing] = useState<{ item: ContentItem | null; key: string; json: string; active: boolean; sort: number } | null>(null)
  const [jsonError, setJsonError] = useState<string | null>(null)
  const [mode, setMode] = useState<'form' | 'json'>('form')
  const sports = useSports()
  const { map: exerciseMap } = useExerciseMap()
  // Item, part and set keys are offered in dropdowns (reward items, offers, set pieces, item looks).
  const itemContent = useQuery({ queryKey: ['admin', 'content', 'item'], queryFn: () => adminQuestsApi.content('item') })
  const partContent = useQuery({ queryKey: ['admin', 'content', 'part'], queryFn: () => adminQuestsApi.content('part'), enabled: type === 'item' })
  const setContent = useQuery({ queryKey: ['admin', 'content', 'set'], queryFn: () => adminQuestsApi.content('set'), enabled: type === 'item' })
  const monsterContent = useQuery({ queryKey: ['admin', 'content', 'monster'], queryFn: () => adminQuestsApi.content('monster'), enabled: type === 'gate' || type === 'boss' })
  const classContent = useQuery({ queryKey: ['admin', 'content', 'class'], queryFn: () => adminQuestsApi.content('class'), enabled: type === 'skill' })
  const skillContent = useQuery({ queryKey: ['admin', 'content', 'skill'], queryFn: () => adminQuestsApi.content('skill'), enabled: type === 'skill' })
  const pickers = {
    sports: (sports.data ?? []).map((x) => ({ id: x.id, label: `${loc(x.name, i18n.language)}` })),
    exercises: [...exerciseMap.values()].map((x) => ({ id: x.id, label: loc(x.name, i18n.language) })).sort((a, b) => a.label.localeCompare(b.label)),
    items: (itemContent.data ?? []).map((x) => ({ id: x.key, label: `${String(x.spec.icon ?? '')} ${loc(x.spec.name as Localized, i18n.language)}` })),
    parts: (partContent.data ?? []).filter((x) => x.spec.itemOnly || ['head', 'torso', 'hands', 'legs', 'feet'].includes(String(x.spec.slot)))
      .map((x) => ({ id: x.key, label: `${String(x.spec.slot)} · ${loc(x.spec.name as Localized, i18n.language)}` })),
    sets: (setContent.data ?? []).map((x) => ({ id: x.key, label: loc(x.spec.name as Localized, i18n.language) })),
    monsters: (monsterContent.data ?? []).map((x) => ({ id: x.key, label: `${String(x.spec.icon ?? '')} ${loc(x.spec.name as Localized, i18n.language)}` })),
    classes: (classContent.data ?? []).map((x) => ({ id: x.key, label: `${String(x.spec.icon ?? '')} ${loc(x.spec.name as Localized, i18n.language)}` })),
    skills: (skillContent.data ?? []).map((x) => ({ id: x.key, label: `${String(x.spec.icon ?? '')} ${loc(x.spec.name as Localized, i18n.language)}` })),
  }
  let parsed: Record<string, Json> | null = null
  try { parsed = editing ? JSON.parse(editing.json) as Record<string, Json> : null } catch { parsed = null }
  const [del, setDel] = useState<ContentItem | null>(null)
  const q = useQuery({ queryKey: ['admin', 'content', type], queryFn: () => adminQuestsApi.content(type) })
  const refresh = () => void qc.invalidateQueries({ queryKey: ['admin', 'content', type] })

  const save = useMutation({
    mutationFn: () => {
      const e = editing!
      const spec = JSON.parse(e.json) as Record<string, unknown>
      const body = { key: e.key.trim(), spec, isActive: e.active, sortOrder: e.sort }
      return e.item ? adminQuestsApi.updateContent(type, e.item.id, body) : adminQuestsApi.createContent(type, body)
    },
    onSuccess: () => { setEditing(null); refresh(); notify({ variant: 'success', title: t('common.saved') }) },
  })
  const remove = useMutation({ mutationFn: (id: string) => adminQuestsApi.deleteContent(type, id), onSuccess: () => { setDel(null); refresh() } })
  const toggle = useMutation({
    mutationFn: (i: ContentItem) => adminQuestsApi.updateContent(type, i.id, { key: i.key, spec: i.spec, isActive: !i.isActive, sortOrder: i.sortOrder }),
    onSuccess: refresh,
  })

  const open = (item: ContentItem | null) => {
    setJsonError(null)
    save.reset()
    setEditing(item
      ? { item, key: item.key, json: JSON.stringify(item.spec, null, 2), active: item.isActive, sort: item.sortOrder }
      : { item: null, key: '', json: JSON.stringify(CONTENT_TEMPLATES[type], null, 2), active: true, sort: (q.data?.length ?? 0) * 10 })
  }
  const submit = () => {
    try {
      JSON.parse(editing!.json)
      setJsonError(null)
      save.mutate()
    } catch (e) {
      setJsonError((e as Error).message)
    }
  }
  const rows = (q.data ?? []).filter((i) => !filter || `${i.key} ${specTitle(type, i.spec, i18n.language)}`.toLowerCase().includes(filter.toLowerCase()))

  return (
    <div>
      <PageTitle>{t('admin.content.title')}</PageTitle>
      <p className="mb-3 text-sm text-slate-400">{t('admin.content.help')}</p>
      <div className="mb-3 flex flex-wrap gap-1" role="tablist">
        {CONTENT_TYPES.map((x) => (
          <button key={x} type="button" role="tab" aria-selected={x === type} onClick={() => setType(x)}
            className={`rounded-sm px-3 py-1.5 text-sm ${x === type ? 'bg-sky-400/15 text-sky-200' : 'text-slate-300 hover:text-sky-200'}`}>
            {t(`admin.content.types.${x}`)}
          </button>
        ))}
      </div>
      <div className="mb-3 flex flex-wrap gap-2">
        <input className="system-input max-w-xs" placeholder={t('common.search')} value={filter} onChange={(e) => setFilter(e.target.value)} />
        <button type="button" className="system-button" onClick={() => open(null)}>{t('common.create')}</button>
      </div>
      <ErrorText error={q.error ?? remove.error ?? toggle.error} />
      <div className="system-card overflow-x-auto">
        <table className={tableClass}>
          <thead><tr><th>{t('admin.content.key')}</th><th>{t('admin.content.name')}</th><th>{t('admin.content.info')}</th><th>{t('admin.content.active')}</th><th /></tr></thead>
          <tbody>
            {rows.map((i) => (
              <tr key={i.id} className={i.isActive ? '' : 'opacity-50'}>
                <td className="font-mono text-xs">{i.key}</td>
                <td>{specTitle(type, i.spec, i18n.language)}</td>
                <td className="text-xs text-slate-400">{specInfo(type, i.spec)}</td>
                <td><input type="checkbox" checked={i.isActive} aria-label={t('admin.content.active')} onChange={() => toggle.mutate(i)} /></td>
                <td className="text-right whitespace-nowrap">
                  <button type="button" className="system-button-ghost mr-2 px-2 py-1 text-xs" onClick={() => open(i)}>{t('admin.edit')}</button>
                  <button type="button" className="system-button-danger px-2 py-1 text-xs" onClick={() => setDel(i)}>{t('common.delete')}</button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
        {q.data && rows.length === 0 && <Empty />}
      </div>

      {editing && (
        <SystemWindow modal title={editing.item ? `${t('admin.edit')}: ${editing.item.key}` : `${t('common.create')}: ${t(`admin.content.types.${type}`)}`}
          onClose={() => setEditing(null)} className="max-w-2xl!"
          actions={<>
            <button type="button" className="system-button" disabled={save.isPending} onClick={submit}>{t('common.save')}</button>
            <button type="button" className="system-button-ghost" onClick={() => setEditing({ ...editing, json: JSON.stringify(CONTENT_TEMPLATES[type], null, 2) })}>{t('admin.content.template')}</button>
            <button type="button" className="system-button-ghost" onClick={() => setEditing(null)}>{t('common.cancel')}</button>
          </>}>
          <div className="grid gap-3">
            <div className="grid gap-3 sm:grid-cols-3">
              <label className="text-sm sm:col-span-2">{t('admin.content.key')}
                <input className="system-input font-mono" required pattern="[a-z0-9-]{2,60}" value={editing.key} onChange={(e) => setEditing({ ...editing, key: e.target.value })} />
              </label>
              <label className="text-sm">{t('admin.content.sort')}
                <input className="system-input" type="number" value={editing.sort} onChange={(e) => setEditing({ ...editing, sort: Number(e.target.value) })} />
              </label>
            </div>
            <label className="flex items-center gap-2 text-sm">
              <input type="checkbox" checked={editing.active} onChange={(e) => setEditing({ ...editing, active: e.target.checked })} />{t('admin.content.active')}
            </label>
            <div className="flex gap-1" role="tablist">
              {(['form', 'json'] as const).map((m) => (
                <button key={m} type="button" role="tab" aria-selected={mode === m} disabled={m === 'form' && !parsed} onClick={() => setMode(m)}
                  className={`rounded-sm px-3 py-1 text-xs ${mode === m ? 'bg-sky-400/15 text-sky-200' : 'text-slate-400'} disabled:opacity-40`}>{t(`admin.content.mode.${m}`)}</button>
              ))}
            </div>
            {mode === 'form' && parsed ? (
              <PickerContext.Provider value={pickers}>
                <div className="grid max-h-[55vh] gap-2 overflow-y-auto pr-1 sm:grid-cols-3">
                  {Object.entries(parsed).map(([k, v]) => (
                    <JsonFields key={k} value={v} path={`${type}.${k}`} onChange={(nv) => setEditing({ ...editing, json: JSON.stringify({ ...parsed, [k]: nv }, null, 2) })} />
                  ))}
                </div>
              </PickerContext.Provider>
            ) : (
              <label className="text-sm">{t('admin.content.spec')}
                <textarea className="system-input h-80 font-mono text-xs" spellCheck={false} value={editing.json} onChange={(e) => setEditing({ ...editing, json: e.target.value })} />
              </label>
            )}
            <p className="text-xs text-slate-400">{t(`admin.content.fields.${type}`)}</p>
            {jsonError && <p role="alert" className="text-sm text-red-300">JSON: {jsonError}</p>}
            <ErrorText error={save.error} />
          </div>
        </SystemWindow>
      )}
      {del && (
        <SystemWindow modal variant="danger" title={t('common.delete')} onClose={() => setDel(null)}
          actions={<>
            <button type="button" className="system-button-danger" onClick={() => remove.mutate(del.id)}>{t('common.confirm')}</button>
            <button type="button" className="system-button-ghost" onClick={() => setDel(null)}>{t('common.cancel')}</button>
          </>}>
          <p className="text-sm">{t('admin.content.deleteConfirm', { key: del.key })}</p>
        </SystemWindow>
      )}
    </div>
  )
}

type Json = null | boolean | number | string | Json[] | { [k: string]: Json }
export type { Json }
const CATEGORIES = ['Strength', 'Cardio', 'Mobility', 'Team', 'Racket', 'Combat']
/** Fields edited with a dropdown, by key (or by parent key for list items). */
const ENUMS: Record<string, string[]> = {
  rule: ['NoQuestCompleted', 'NotAllCompleted', 'NoWorkout'],
  kind: ['Daily', 'Weekly', 'Hidden'],
  metric: [...QUEST_METRICS],
  window: ['Day', 'Week', 'AllTime'],
  tier: ['Bronze', 'Silver', 'Gold'],
  requiredCategories: CATEGORIES,
  slot: ['hair', 'beard', 'eyes', 'brows', 'nose', 'mouth', 'mark', 'head', 'torso', 'hands', 'legs', 'feet', 'accessory', 'pose', 'expression', 'background', 'frame'],
  'unlock.kind': ['None', 'Level', 'Achievement', 'Rank', 'Prestige', 'Event'],
  'part.slot': ['hair', 'beard', 'eyes', 'brows', 'nose', 'mouth', 'mark', 'head', 'torso', 'hands', 'legs', 'feet', 'accessory', 'pose', 'expression', 'background', 'frame', 'weapon', 'necklace'],
  'item.kind': [...ITEM_KINDS],
  'item.rarity': [...RARITIES],
  'item.slot': [...EQUIP_SLOTS],
  'effect.type': [...EFFECT_TYPES],
  'offer.kind': ['Permanent', 'Rotation'],
  'offer.category': [...OFFER_CATEGORIES],
  'companion.shape': ['wolf', 'owl', 'slime', 'cat', 'drake'],
  'companion.stat': ['STR', 'END', 'AGI', 'PRE', 'FLX', 'INT', 'WIL', 'CHA', 'LUK'],
  rank: ['E', 'D', 'C', 'B', 'A', 'S'],
  'skill.kind': ['Active', 'Passive'],
  'skill.effect': ['Damage', 'Heal', 'Drain'],
  'title.unlock': ['Achievement', 'Rank', 'Level', 'Boss', 'Codex'],
  primary: ['STR', 'END', 'AGI', 'PRE', 'FLX', 'INT', 'WIL', 'CHA', 'LUK'],
}
/** Keys whose empty value means "none" (sent as null). */
const NULLABLE = new Set(['slot', 'set', 'en', 'sportId', 'exerciseId', 'muscle', 'category', 'date', 'color', 'color2', 'achievement', 'rank', 'event', 'class', 'requires', 'tier'])
/** Read-only values the server derives (old rows may still carry them); hidden from the form. */
const COMPUTED_KEYS = new Set(['isEmpty'])

/** Catalog options for id fields (sports, exercises) inside the form editor. */
type Option = { id: string; label: string }
export const PickerContext = createContext<{ sports: Option[]; exercises: Option[]; items?: Option[]; parts?: Option[]; sets?: Option[]; monsters?: Option[]; classes?: Option[]; skills?: Option[] }>({ sports: [], exercises: [] })

/** Edits any nested settings object: numbers, text, enums, lists (add/remove rows) and sub-sections. */
export function JsonFields({ value, onChange, path }: { value: Json; onChange: (v: Json) => void; path: string }) {
  const { t } = useTranslation()
  const pickers = useContext(PickerContext)
  const parts = path.split('.')
  const key = parts[parts.length - 1] ?? ''
  const parentKey = parts.length > 1 ? parts[parts.length - 2] : ''
  const isIndex = /^\d+$/.test(key)
  const enumKey = isIndex ? parentKey : key
  const label = isIndex ? `${Number(key) + 1}` : t(`admin.motivationKeys.${key}`, { defaultValue: t(`progress.derived.${key}`, { defaultValue: key }) })
  if (Array.isArray(value)) {
    const blank = value.length > 0 ? JSON.parse(JSON.stringify(value[value.length - 1])) as Json : (ENUMS[key]?.[0] ?? (key === 'pieces' ? '' : 0))
    return (
      <fieldset className="rounded border border-slate-700 p-2 sm:col-span-3">
        <legend className="px-1 text-xs text-sky-300">{label}</legend>
        <ol className="grid gap-2">
          {value.map((item, i) => (
            <li key={i} className="flex items-start gap-2">
              <span className="pt-5 text-xs text-slate-500">{i + 1}</span>
              <div className="grid flex-1 gap-2 sm:grid-cols-3">
                <JsonFields value={item} path={`${path}.${i}`} onChange={(v) => onChange(value.map((x, j) => (j === i ? v : x)))} />
              </div>
              <button type="button" className="system-button-ghost mt-4 px-2 py-0.5 text-xs" aria-label={t('common.delete')} onClick={() => onChange(value.filter((_, j) => j !== i))}><Glyph e="✕" /></button>
            </li>
          ))}
        </ol>
        <button type="button" className="system-button-ghost mt-2 px-2 py-0.5 text-xs" onClick={() => onChange([...value, blank])}>+ {t('admin.motivationBalance.addRow')}</button>
      </fieldset>
    )
  }
  if (value !== null && typeof value === 'object') {
    const isStats = key === 'stats'
    const adder = key === 'bonuses' ? BONUS_KEYS.map((b) => ({ id: b, label: t(`progress.derived.${b}`, { defaultValue: b }) }))
      : key === 'items' ? (pickers.items ?? []) : null
    return (
      <fieldset className="rounded border border-slate-700/60 p-2 sm:col-span-3">
        <legend className="px-1 text-xs text-sky-300">{label}</legend>
        <div className="grid gap-2 sm:grid-cols-3">
          {Object.entries(value).filter(([k]) => !COMPUTED_KEYS.has(k)).map(([k, v]) => (
            <JsonFields key={k} value={v} path={`${path}.${k}`} onChange={(nv) => onChange({ ...value, [k]: nv })} />
          ))}
          {adder && (
            <label className="text-xs text-slate-400">{t('admin.motivationBalance.addStat')}
              <select className="system-input" value="" onChange={(e) => e.target.value && onChange({ ...value, [e.target.value]: 1 })}>
                <option value="">—</option>
                {adder.filter((o) => !(o.id in value)).map((o) => <option key={o.id} value={o.id}>{o.label}</option>)}
              </select>
            </label>
          )}
          {isStats && (
            <label className="text-xs text-slate-400">{t('admin.motivationBalance.addStat')}
              <select className="system-input" value="" onChange={(e) => e.target.value && onChange({ ...value, [e.target.value]: 1 })}>
                <option value="">—</option>
                {['STR', 'END', 'AGI', 'PRE', 'FLX', 'INT', 'WIL', 'CHA', 'LUK'].filter((c) => !(c in value)).map((c) => <option key={c}>{c}</option>)}
              </select>
            </label>
          )}
        </div>
      </fieldset>
    )
  }
  if (value === null && key in OPTIONAL_OBJECTS) {
    return <button type="button" className="system-button-ghost self-end px-2 py-1 text-xs" onClick={() => onChange(OPTIONAL_OBJECTS[key])}>+ {label}</button>
  }
  if (value === null && key === 'hint') {
    return <button type="button" className="system-button-ghost self-end px-2 py-1 text-xs" onClick={() => onChange({ tr: '', en: '' })}>+ {label}</button>
  }
  if (typeof value === 'boolean') {
    return <label className="flex items-center gap-2 text-xs text-slate-300"><input type="checkbox" checked={value} onChange={(e) => onChange(e.target.checked)} />{label}</label>
  }
  const options = key === 'sportId' ? pickers.sports : key === 'exerciseId' ? pickers.exercises
    : (key === 'item' || (isIndex && parentKey === 'pieces')) && pickers.items ? pickers.items
    : key === 'part' && parentKey === 'look' && pickers.parts ? pickers.parts
    : key === 'set' && pickers.sets ? pickers.sets
    : ((isIndex && (parentKey === 'minions' || parts[parts.length - 3] === 'waves')) || key === 'boss') && pickers.monsters ? pickers.monsters
    : key === 'class' && pickers.classes ? pickers.classes
    : key === 'requires' && pickers.skills ? pickers.skills
    : (key === 'category' && parentKey === 'filter') ? CATEGORIES.map((c) => ({ id: c, label: t(`quests.categories.${c}`) }))
      : (ENUMS[`${parentKey}.${enumKey}`] ?? ENUMS[enumKey])?.map((o) => ({ id: o, label: t(`admin.motivationEnums.${o}`, { defaultValue: enumKey === 'metric' ? t(`quests.metrics.${o}`) : o }) }))
  if (options && (typeof value === 'string' || value === null)) {
    return (
      <label className="text-xs text-slate-300">{label}
        <select className="system-input" value={value ?? ''} onChange={(e) => onChange(e.target.value === '' && NULLABLE.has(key) ? null : e.target.value)}>
          {(value === null || NULLABLE.has(key)) && <option value="">—</option>}
          {options.map((o) => <option key={o.id} value={o.id}>{o.label}</option>)}
        </select>
      </label>
    )
  }
  if (typeof value === 'string' || value === null) {
    return (
      <label className="text-xs text-slate-300">{label}
        <input className="system-input" type={key === 'date' ? 'date' : 'text'} value={value ?? ''}
          onChange={(e) => onChange(e.target.value === '' && (value === null || NULLABLE.has(key)) ? null : e.target.value)} />
      </label>
    )
  }
  return (
    <label className="text-xs text-slate-300">{label}
      <input className="system-input" type="number" step="any" value={value} onChange={(e) => onChange(Number(e.target.value))} />
    </label>
  )
}

/** Stage 4 — every number of quests, streaks, login bonus, Penalty Dungeon, difficulty, effects and goals. */
export function AdminMotivationBalance() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const q = useQuery({ queryKey: ['admin', 'motivation-balance'], queryFn: adminQuestsApi.balance })
  const [form, setForm] = useState<MotivationBalance | null>(null)
  useEffect(() => { if (q.data) setForm(q.data) }, [q.data])
  const save = useMutation({
    mutationFn: () => adminQuestsApi.saveBalance(form!),
    onSuccess: (b) => { qc.setQueryData(['admin', 'motivation-balance'], b); notify({ variant: 'success', title: t('common.saved') }) },
  })
  const defaults = useMutation({ mutationFn: adminQuestsApi.balanceDefaults, onSuccess: (b) => setForm(b) })
  return (
    <div className="max-w-4xl">
      <PageTitle>{t('admin.motivationBalance.title')}</PageTitle>
      <p className="mb-3 text-sm text-slate-400">{t('admin.motivationBalance.help')}</p>
      <ErrorText error={q.error ?? save.error} />
      {form && (
        <form className="flex flex-col gap-4" onSubmit={(e) => { e.preventDefault(); save.mutate() }}>
          {Object.entries(form).map(([section, values]) => (
            <fieldset key={section} className="system-card">
              <legend className="px-1 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t(`admin.motivationSections.${section}`, { defaultValue: section })}</legend>
              <div className="grid gap-2 sm:grid-cols-3">
                {Object.entries(values as Record<string, Json>).map(([k, v]) => (
                  <JsonFields key={k} value={v} path={`${section}.${k}`} onChange={(nv) => setForm({ ...form, [section]: { ...(values as object), [k]: nv } })} />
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

/** Stage 4 — one user's quests: clear the Penalty Dungeon, re-roll today's quests, send gold/diamonds/XP, set difficulty. */
export function AdminUserMotivationPanel({ userId, userName, onClose }: { userId: string; userName: string; onClose: () => void }) {
  const { t, i18n } = useTranslation()
  const qc = useQueryClient()
  const key = ['admin', 'motivation', userId]
  const q = useQuery({ queryKey: key, queryFn: () => adminQuestsApi.user(userId) })
  const [grant, setGrant] = useState({ xp: 0, gold: 0, diamonds: 0, reason: '' })
  const [difficulty, setDifficulty] = useState(1)
  useEffect(() => { if (q.data) setDifficulty(q.data.difficulty) }, [q.data])
  const done = (title: string) => (d: unknown) => { qc.setQueryData(key, d); notify({ variant: 'success', title }) }
  const clear = useMutation({ mutationFn: () => adminQuestsApi.clearPenalty(userId), onSuccess: done(t('admin.userMotivation.cleared')) })
  const reroll = useMutation({ mutationFn: () => adminQuestsApi.reroll(userId), onSuccess: done(t('admin.userMotivation.rerolled')) })
  const send = useMutation({
    mutationFn: () => adminQuestsApi.grant(userId, { ...grant, reason: grant.reason || null }),
    onSuccess: (d) => { done(t('admin.userMotivation.granted'))(d); setGrant({ xp: 0, gold: 0, diamonds: 0, reason: '' }) },
  })
  const setDiff = useMutation({ mutationFn: () => adminQuestsApi.difficulty(userId, difficulty), onSuccess: done(t('common.saved')) })
  const d = q.data
  const hasPenalty = d?.openQuests.some((x) => x.kind === 'Penalty')

  return (
    <section className="system-card mt-4" aria-label={t('admin.userMotivation.title', { name: userName })}>
      <div className="mb-3 flex items-center justify-between">
        <h2 className="font-semibold text-sky-200">{t('admin.userMotivation.title', { name: userName })}</h2>
        <button type="button" className="system-button-ghost px-2 py-1 text-xs" onClick={onClose}>{t('common.close')}</button>
      </div>
      <ErrorText error={q.error ?? clear.error ?? reroll.error ?? send.error ?? setDiff.error} />
      {d && (
        <div className="grid gap-4">
          <p className="text-sm text-slate-300">{t('admin.userMotivation.summary', { gold: d.gold, diamonds: d.diamonds, streak: d.streak, longest: d.longestStreak, achievements: d.achievements, rerolls: d.rerolls })}</p>
          <div>
            <h3 className="mb-1 text-xs tracking-widest text-sky-300 uppercase">{t('admin.userMotivation.openQuests')}</h3>
            <ul className="grid gap-1 text-sm">
              {d.openQuests.length === 0 && <li className="text-slate-500">—</li>}
              {d.openQuests.map((x) => (
                <li key={x.id} className={x.kind === 'Penalty' ? 'text-red-300' : 'text-slate-200'}>
                  [{t(`quests.kinds.${x.kind}`)}] <Glyph e={x.icon} /> {loc(x.name, i18n.language)} — {progressText(x.progress, x.target)} ({t(`quests.status.${x.status}`)})
                </li>
              ))}
            </ul>
          </div>
          <div className="flex flex-wrap gap-2">
            <button type="button" className="system-button-ghost" disabled={!hasPenalty || clear.isPending} onClick={() => clear.mutate()}>{t('admin.userMotivation.clearPenalty')}</button>
            <button type="button" className="system-button-ghost" disabled={reroll.isPending} onClick={() => reroll.mutate()}>{t('admin.userMotivation.reroll')}</button>
          </div>
          <form className="flex flex-wrap items-end gap-2" onSubmit={(e) => { e.preventDefault(); setDiff.mutate() }}>
            <label className="text-sm">{t('admin.userMotivation.difficulty')}
              <input className="system-input w-28" type="number" step={0.05} min={0.5} max={2} value={difficulty} onChange={(e) => setDifficulty(Number(e.target.value))} />
            </label>
            <button type="submit" className="system-button-ghost">{t('common.save')}</button>
          </form>
          <form className="grid gap-2 sm:grid-cols-4" onSubmit={(e) => { e.preventDefault(); send.mutate() }}>
            <h3 className="text-xs tracking-widest text-sky-300 uppercase sm:col-span-4">{t('admin.userMotivation.grant')}</h3>
            <label className="text-sm">XP<input className="system-input" type="number" min={0} value={grant.xp} onChange={(e) => setGrant({ ...grant, xp: Number(e.target.value) })} /></label>
            <label className="text-sm"><Glyph e="🪙" /> {t('quests.gold')}<input className="system-input" type="number" min={0} value={grant.gold} onChange={(e) => setGrant({ ...grant, gold: Number(e.target.value) })} /></label>
            <label className="text-sm"><Glyph e="💎" /> {t('quests.diamonds')}<input className="system-input" type="number" min={0} value={grant.diamonds} onChange={(e) => setGrant({ ...grant, diamonds: Number(e.target.value) })} /></label>
            <label className="text-sm">{t('admin.progress.reason')}<input className="system-input" maxLength={200} value={grant.reason} onChange={(e) => setGrant({ ...grant, reason: e.target.value })} /></label>
            <div className="sm:col-span-4"><button type="submit" className="system-button" disabled={send.isPending || grant.xp + grant.gold + grant.diamonds <= 0}>{t('admin.userMotivation.send')}</button></div>
          </form>
        </div>
      )}
    </section>
  )
}
