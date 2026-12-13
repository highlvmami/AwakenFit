import { useQuery } from '@tanstack/react-query'
import { useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Glyph } from '../../system-ui/Glyph'
import { SkeletonGrid } from '../../system-ui/states'
import { useCharacter } from '../character/hooks'
import { unlockText } from '../character/logic'
import type { Part } from '../character/types'
import { loc } from '../training/types'
import { economyApi } from './economyApi'
import { ItemArt } from './ItemArt'
import { rarityColor } from './logic'
import type { Item } from './types'
import { ITEM_KINDS } from './types'

interface CollectionEntry { item: Item; owned: boolean }
interface Collection { items: CollectionEntry[]; ownedCount: number }

const TABS = ['items', 'costumes', 'looks'] as const
type Tab = (typeof TABS)[number]

function Bar({ value, total }: { value: number; total: number }) {
  const pct = total ? Math.round((value / total) * 100) : 0
  return (
    <div className="flex items-center gap-2 text-xs text-slate-300">
      <div className="h-2 w-40 overflow-hidden rounded bg-slate-800" role="progressbar" aria-valuenow={value} aria-valuemax={total}>
        <div className="h-full bg-sky-400" style={{ width: `${pct}%` }} />
      </div>
      <span>{value} / {total}</span>
    </div>
  )
}

/** The collection book: every item, costume and look in the game; what the player has unlocked is in colour. */
export function CollectionPage() {
  const { t, i18n } = useTranslation()
  const items = useQuery({ queryKey: ['collection'], queryFn: () => economyApi.collection() as Promise<Collection>, staleTime: 30_000 })
  const character = useCharacter()
  const [tab, setTab] = useState<Tab>('items')
  const [kind, setKind] = useState<string>('all')
  const [onlyOwned, setOnlyOwned] = useState(false)

  const parts = character.data?.parts ?? []
  const costumes = useMemo(() => parts.filter((p) => p.slot === 'costume'), [parts])
  const looks = useMemo(() => parts.filter((p) => !['costume', 'pose', 'expression', 'background', 'frame'].includes(p.slot) && !p.itemOnly), [parts])
  const shown = useMemo(() => (items.data?.items ?? []).filter((e) => (kind === 'all' || e.item.kind === kind) && (!onlyOwned || e.owned)), [items.data, kind, onlyOwned])

  if (items.isLoading || character.isLoading) return <div className="mx-auto max-w-5xl"><SkeletonGrid cells={8} /></div>
  const total = (items.data?.items.length ?? 0)
  const owned = items.data?.ownedCount ?? 0
  const partTile = (p: Part) => {
    const lock = !p.unlocked ? unlockText(p.unlock) : null
    return (
      <li key={p.key} className={`rounded border px-3 py-2 text-sm ${p.unlocked ? 'border-sky-700/70 bg-sky-950/30 text-slate-100' : 'border-slate-800 text-slate-500 grayscale'}`}>
        {!p.unlocked && <span aria-hidden><Glyph e="🔒" /> </span>}{loc(p.name, i18n.language)}
        <span className="block text-[11px] text-slate-400">{lock ? t(lock.key, lock.values) : t(`character.slots.${p.slot}`)}</span>
      </li>
    )
  }

  return (
    <div className="mx-auto grid max-w-6xl gap-4">
      <header className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-xl font-bold tracking-wider text-sky-100 uppercase">{t('collection.title')}</h1>
          <p className="text-sm text-slate-400">{t('collection.help')}</p>
        </div>
        <div className="grid gap-1">
          <Bar value={owned} total={total} />
          <Bar value={costumes.filter((c) => c.unlocked).length} total={costumes.length} />
        </div>
      </header>

      <div role="tablist" className="flex gap-1 border-b border-slate-800">
        {TABS.map((x) => (
          <button key={x} type="button" role="tab" aria-selected={tab === x} onClick={() => setTab(x)}
            className={`px-3 py-2 text-sm ${tab === x ? 'border-b-2 border-sky-300 text-sky-100' : 'text-slate-400 hover:text-slate-200'}`}>{t(`collection.tabs.${x}`)}</button>
        ))}
      </div>

      {tab === 'items' && (
        <>
          <div className="flex flex-wrap items-center gap-2 text-sm">
            {['all', ...ITEM_KINDS].map((k) => (
              <button key={k} type="button" aria-pressed={kind === k} onClick={() => setKind(k)}
                className={`rounded border px-2 py-1 ${kind === k ? 'border-sky-300 bg-sky-950/60 text-sky-100' : 'border-slate-700 text-slate-300'}`}>{t(`collection.kinds.${k}`)}</button>
            ))}
            <label className="ml-auto flex items-center gap-2 text-slate-300"><input type="checkbox" checked={onlyOwned} onChange={(e) => setOnlyOwned(e.target.checked)} />{t('collection.onlyOwned')}</label>
          </div>
          <ul className="grid grid-cols-3 gap-2 sm:grid-cols-4 md:grid-cols-6 lg:grid-cols-8">
            {shown.map(({ item, owned: has }) => (
              <li key={item.key} title={`${loc(item.name, i18n.language)} · ${t(`economy.rarity.${item.rarity}`)}`}
                className={`relative flex flex-col items-center gap-1 rounded border p-2 text-center ${has ? '' : 'border-slate-800'}`} style={has ? { borderColor: rarityColor(item.rarity) } : undefined}>
                <div className={has ? '' : 'opacity-50 grayscale'}><ItemArt item={item} size={72} /></div>
                <span className={`line-clamp-2 text-[11px] leading-tight ${has ? 'text-slate-100' : 'text-slate-500'}`}>{loc(item.name, i18n.language)}</span>
                {!has && <span className="absolute top-1 right-1 text-slate-500" aria-label={t('collection.locked')}><Glyph e="🔒" /></span>}
              </li>
            ))}
          </ul>
          {shown.length === 0 && <p className="py-6 text-center text-slate-500">{t('collection.empty')}</p>}
        </>
      )}

      {tab === 'costumes' && <ul className="grid gap-2 sm:grid-cols-2 md:grid-cols-3">{costumes.map(partTile)}</ul>}
      {tab === 'looks' && <ul className="grid gap-2 sm:grid-cols-2 md:grid-cols-4">{looks.map(partTile)}</ul>}
    </div>
  )
}
