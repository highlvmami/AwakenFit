import { Glyph } from '../../system-ui/Glyph'
import { ItemArt } from './ItemArt'
import { useQuery } from '@tanstack/react-query'
import { useEffect, useMemo, useState, type CSSProperties } from 'react'
import type { TFunction } from 'i18next'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { playSound } from '../../system-ui/sound'
import { prefersReducedMotion } from '../../system-ui/prefs'
import { haptic } from '../progress/haptics'
import { useProgress } from '../progress/hooks'
import { loc } from '../training/types'
import { CharacterView } from '../character/CharacterView'
import { useCharacter, useQuality } from '../character/hooks'
import { economyApi } from './economyApi'
import { bonusText, compact, rarityColor, rarityIndex, revealStrength, tryOn } from './logic'
import type { ChestResult, Inventory, Item, Price, Rarity } from './types'

/** E1 — gold and diamonds in the header; opens the market. */
export function WalletBadge() {
  const { t } = useTranslation()
  const { data } = useProgress()
  if (!data) return null
  return (
    <Link to="/market" className="flex items-center gap-2 rounded border border-amber-400/30 px-2 py-1 text-sm hover:border-amber-300" aria-label={t('economy.openMarket')}>
      <span className="text-amber-200" title={t('quests.gold')}><Glyph e="🪙" /> {compact(data.gold ?? 0)}</span>
      <span className="text-cyan-200" title={t('quests.diamonds')}><Glyph e="💎" /> {compact(data.diamonds ?? 0)}</span>
    </Link>
  )
}

export function Wallet({ gold, diamonds }: { gold: number; diamonds: number }) {
  const { t } = useTranslation()
  return (
    <div className="flex gap-2 text-sm" aria-label={t('quests.wallet')}>
      <span className="rounded border border-amber-400/40 px-2 py-0.5 text-amber-200" title={t('quests.gold')}><Glyph e="🪙" /> {gold.toLocaleString()}</span>
      <span className="rounded border border-cyan-300/40 px-2 py-0.5 text-cyan-200" title={t('quests.diamonds')}><Glyph e="💎" /> {diamonds.toLocaleString()}</span>
    </div>
  )
}

export function PriceTag({ price, base, short }: { price: Price; base?: Price; short?: boolean }) {
  const { t } = useTranslation()
  const cut = base && (base.gold > price.gold || base.diamonds > price.diamonds)
  if (price.gold === 0 && price.diamonds === 0) return <span className="text-emerald-300">{t('economy.free')}</span>
  const fmt = (n: number) => (short ? compact(n) : n.toLocaleString())
  return (
    <span className="inline-flex flex-wrap items-center gap-x-2">
      {price.gold > 0 && <span className="text-amber-200"><Glyph e="🪙" /> {fmt(price.gold)}</span>}
      {price.diamonds > 0 && <span className="text-cyan-200"><Glyph e="💎" /> {fmt(price.diamonds)}</span>}
      {cut && <s className="text-xs text-slate-500"><Glyph e={base.gold > 0 ? '🪙' : '💎'} /> {base.gold > 0 ? fmt(base.gold) : fmt(base.diamonds)}</s>}
    </span>
  )
}

export function RarityLabel({ rarity }: { rarity: Rarity }) {
  const { t } = useTranslation()
  return <span className="text-xs font-semibold tracking-wider uppercase" style={{ color: rarityColor(rarity) }}>{t(`economy.rarity.${rarity}`)}</span>
}

/** An item tile framed in its rarity colour; legendary and up glow. */
export function ItemTile({ item, quantity, enhancement, badge, onClick, selected, dim }: {
  item: Item | undefined; quantity?: number; enhancement?: number; badge?: string; onClick?: () => void; selected?: boolean; dim?: boolean
}) {
  const { i18n } = useTranslation()
  const rarity = item?.rarity ?? 'Common'
  const style = { '--rarity': rarityColor(rarity) } as CSSProperties
  const name = item ? loc(item.name, i18n.language) : '?'
  const body = (
    <>
      <span className="leading-none" aria-hidden>{item ? <ItemArt item={item} size={64} /> : <Glyph e="📦" />}</span>
      <span className="line-clamp-2 text-center text-xs leading-tight text-slate-200">{name}{enhancement ? ` +${enhancement}` : ''}</span>
      {quantity !== undefined && quantity > 1 && <span className="absolute right-1 bottom-1 rounded bg-slate-900/80 px-1 text-[10px] text-slate-200">×{quantity}</span>}
      {badge && <span className="absolute top-1 left-1 rounded bg-sky-500/80 px-1 text-[10px] font-bold text-slate-950">{badge}</span>}
    </>
  )
  const cls = `rarity-frame relative flex h-24 w-full flex-col items-center justify-center gap-1 rounded border-2 bg-slate-900/60 p-1 transition
    ${rarityIndex(rarity) >= 3 ? 'rarity-glow' : ''} ${selected ? 'ring-2 ring-sky-300' : ''} ${dim ? 'opacity-50' : ''}`
  return onClick
    ? <button type="button" className={`${cls} hover:brightness-125`} style={style} onClick={onClick} aria-label={name}>{body}</button>
    : <div className={cls} style={style}>{body}</div>
}

/** Stat and bonus lines of an item (already enhanced when they come from an inventory entry). */
export function ItemStats({ stats, bonuses }: { stats: Record<string, number>; bonuses: Record<string, number> }) {
  const { t } = useTranslation()
  const lines = [
    ...Object.entries(stats).filter(([, v]) => v !== 0).map(([k, v]) => [t(`progress.statNames.${k}`, { defaultValue: k }), `+${v}`] as const),
    ...Object.entries(bonuses).filter(([, v]) => v !== 0).map(([k, v]) => [t(`progress.derived.${k}`, { defaultValue: k }), bonusText(v)] as const),
  ]
  if (lines.length === 0) return null
  return (
    <ul className="grid grid-cols-2 gap-x-4 gap-y-0.5 text-sm">
      {lines.map(([k, v]) => <li key={k} className="flex justify-between gap-2"><span className="text-slate-400">{k}</span><span className="text-emerald-300">{v}</span></li>)}
    </ul>
  )
}

/** C2 — drop odds of a chest, shown before opening or buying it. */
export function ChestOddsTable({ itemKey }: { itemKey: string }) {
  const { t, i18n } = useTranslation()
  const { data, isLoading } = useQuery({ queryKey: ['chest-odds', itemKey], queryFn: () => economyApi.odds(itemKey), staleTime: 60_000 })
  if (isLoading || !data) return <p className="text-xs text-slate-400">{t('common.loading')}</p>
  return (
    <div className="space-y-1 text-sm">
      <p className="text-xs text-slate-400">
        {t('economy.chest.rolls', { n: data.rolls })}
        {data.goldMax > 0 && <>  · <Glyph e="🪙" /> {data.goldMin}–{data.goldMax}</>}
        {data.diamondsMax > 0 && <>  · <Glyph e="💎" /> {data.diamondsMin}–{data.diamondsMax}</>}
      </p>
      <table className="w-full text-left">
        <thead><tr className="text-xs text-sky-300 uppercase"><th>{t('economy.chest.item')}</th><th className="text-right">{t('economy.chest.chance')}</th></tr></thead>
        <tbody>
          {data.odds.map((o) => (
            <tr key={o.itemKey} className="border-t border-slate-700/50">
              <td className="py-1"><span aria-hidden><Glyph e={o.icon} /></span> <span style={{ color: rarityColor(o.rarity) }}>{loc(o.name, i18n.language)}</span>{o.max > 1 && <span className="text-xs text-slate-400"> ×{o.min}–{o.max}</span>}</td>
              <td className="text-right tabular-nums">%{o.percent.toFixed(o.percent < 1 ? 2 : 1)}</td>
            </tr>
          ))}
        </tbody>
      </table>
      {data.lootChance > 0 && <p className="text-xs text-emerald-300">{t('economy.chest.luck', { value: data.lootChance.toFixed(1) })}</p>}
    </div>
  )
}

/**
 * J9 — the chest reveal. The chest shakes, bursts in the colour of the best drop, then the drops rise in one by one.
 * Rarer drops get more particles, a longer haptic and a bigger sound.
 */
export function ChestReveal({ result, catalog, onClose }: { result: ChestResult; catalog: Record<string, Item>; onClose: () => void }) {
  const { t, i18n } = useTranslation()
  const reduced = prefersReducedMotion()
  const [stage, setStage] = useState<'shake' | 'open'>(reduced ? 'open' : 'shake')
  const color = rarityColor(result.best)
  const strength = revealStrength(result.best)
  const chest = catalog[result.chestKey]

  useEffect(() => {
    playSound('chest')
    if (reduced) return
    const id = window.setTimeout(() => setStage('open'), 900)
    return () => window.clearTimeout(id)
  }, [reduced])

  useEffect(() => {
    if (stage !== 'open') return
    const big = rarityIndex(result.best) >= 3
    playSound(big ? 'jackpot' : 'loot')
    void haptic(big ? 'levelUp' : 'chest')
  }, [stage, result.best])

  const particles = useMemo(() => Array.from({ length: strength.particles }, (_, i) => {
    const a = (i / strength.particles) * Math.PI * 2
    const d = 90 + ((i * 37) % 70)
    return { dx: `${Math.cos(a) * d}px`, dy: `${Math.sin(a) * d}px`, delay: `${(i % 5) * 40}ms` }
  }), [strength.particles])

  return (
    <SystemWindow modal title={t('economy.chest.opened')} onClose={stage === 'open' ? onClose : undefined}
      actions={stage === 'open' && <button type="button" className="system-button" onClick={onClose}>{t('common.close')}</button>}>
      <div className="relative flex h-40 items-center justify-center overflow-hidden" aria-hidden>
        {stage === 'open' && !reduced && (
          <>
            <div className="chest-rays absolute h-72 w-72 opacity-40" style={{ background: `repeating-conic-gradient(${color} 0deg 8deg, transparent 8deg 30deg)`, borderRadius: '50%', maskImage: 'radial-gradient(circle, black 20%, transparent 70%)' }} />
            <div className="chest-burst absolute h-24 w-24 rounded-full" style={{ background: `radial-gradient(circle, ${color}, transparent 70%)` }} />
            {particles.map((p, i) => (
              <span key={i} className="chest-particle absolute h-2 w-2 rounded-full" style={{ background: color, '--dx': p.dx, '--dy': p.dy, animationDelay: p.delay } as CSSProperties} />
            ))}
          </>
        )}
        <span className={`relative text-7xl ${stage === 'shake' ? 'chest-shake' : ''}`} style={{ filter: `drop-shadow(0 0 ${stage === 'open' ? 24 : 6}px ${color})` }}>
          <Glyph e={chest?.icon ?? '🎁'} />
        </span>
      </div>
      {stage === 'open' && (
        <div className="space-y-3">
          <p className="text-center text-sm">{t('economy.chest.best')} <RarityLabel rarity={result.best} /></p>
          <ul className="grid grid-cols-3 gap-2 sm:grid-cols-4" aria-live="polite">
            {result.gold > 0 && <li className="loot-in system-card flex flex-col items-center py-2 text-amber-200"><span className="text-2xl"><Glyph e="🪙" /></span>{result.gold.toLocaleString()}</li>}
            {result.diamonds > 0 && <li className="loot-in system-card flex flex-col items-center py-2 text-cyan-200" style={{ animationDelay: '120ms' }}><span className="text-2xl"><Glyph e="💎" /></span>{result.diamonds.toLocaleString()}</li>}
            {result.items.map((d, i) => (
              <li key={`${d.itemKey}-${i}`} className="loot-in" style={{ animationDelay: `${240 + i * 160}ms` }}>
                <ItemTile item={catalog[d.itemKey]} quantity={d.quantity} />
              </li>
            ))}
          </ul>
          {result.items.length === 0 && result.gold === 0 && result.diamonds === 0 && <p className="text-center text-sm text-slate-400">{t('economy.chest.empty')}</p>}
          <p className="sr-only">{result.items.map((d) => `${loc(catalog[d.itemKey]?.name, i18n.language)} ×${d.quantity}`).join(', ')}</p>
        </div>
      )}
    </SystemWindow>
  )
}

/** K4 — try an item on before buying: the 3D character wearing it and how stats would change. */
export function TryOn({ itemKey, inventory, onClose }: { itemKey: string; inventory: Inventory | undefined; onClose: () => void }) {
  const { t, i18n } = useTranslation()
  const character = useCharacter()
  const quality = useQuality()
  const preview = useQuery({ queryKey: ['preview', itemKey], queryFn: () => economyApi.preview(itemKey), staleTime: 30_000 })
  const item = inventory?.catalog[itemKey] ?? undefined
  const appearance = useMemo(() => {
    if (!character.data) return null
    const gear = inventory?.loadout.showGear === false ? {} : inventory?.looks
    return tryOn(character.data.appearance, gear, preview.data?.slot ?? null, preview.data?.look ?? null)
  }, [character.data, inventory, preview.data])

  const lines = [...(preview.data?.stats ?? []), ...(preview.data?.derived ?? [])].filter((l) => Math.abs(l.after - l.before) > 0.001)
  const label = (k: string) => t(`progress.statNames.${k}`, { defaultValue: '' }) || t(`progress.derived.${k}`, { defaultValue: k })
  const fmt = (v: number) => (Math.abs(v) < 100 && v % 1 !== 0 ? v.toFixed(1) : String(Math.round(v)))

  return (
    <SystemWindow modal title={t('economy.tryOn.title')} onClose={onClose}
      actions={<button type="button" className="system-button" onClick={onClose}>{t('common.close')}</button>}>
      <div className="grid gap-3 sm:grid-cols-2">
        <div className="h-72 overflow-hidden rounded border border-sky-400/20">
          {appearance && character.data
            ? <CharacterView appearance={appearance} parts={character.data.parts} visual={character.data.visual} quality={quality} camera="front"
                className="h-full w-full" autoRotate label={t('economy.tryOn.title')} />
            : <p className="p-4 text-sm text-slate-400">{t('common.loading')}</p>}
        </div>
        <div className="space-y-2 text-sm">
          {item && <p className="font-semibold" style={{ color: rarityColor(item.rarity) }}><Glyph e={item.icon} /> {loc(item.name, i18n.language)}</p>}
          {preview.data && !preview.data.slot && <p className="text-slate-400">{t('economy.tryOn.noSlot')}</p>}
          {lines.length === 0 && preview.data?.slot && <p className="text-slate-400">{t('economy.tryOn.noChange')}</p>}
          <ul className="space-y-0.5">
            {lines.map((l) => {
              const up = l.after > l.before
              return (
                <li key={l.key} className="flex justify-between gap-2">
                  <span className="text-slate-400">{label(l.key)}</span>
                  <span className="tabular-nums">{fmt(l.before)} → <span className={up ? 'text-emerald-300' : 'text-red-300'}>{fmt(l.after)} ({up ? '▲' : '▼'})</span></span>
                </li>
              )
            })}
          </ul>
        </div>
      </div>
    </SystemWindow>
  )
}


/** What a companion gives at its cap: the stat plus its extra bonuses. */
export function companionText(c: NonNullable<Item['companion']>, t: TFunction) {
  const extra = Object.entries(c.bonuses ?? {}).map(([k, v]) => `${t(`progress.derived.${k}`, { defaultValue: k })} ${bonusText(v)}`)
  return [t('economy.companion.grows', { stat: t(`progress.statNames.${c.stat}`), max: c.maxBonus }), ...extra].join(' · ')
}

/** Side-by-side of the item with the one worn in the same slot; the differences are coloured. */
export function CompareBlock({ now, worn, wornName }: { now: { stats: Record<string, number>; bonuses: Record<string, number> }; worn: { stats: Record<string, number>; bonuses: Record<string, number> }; wornName: string }) {
  const { t } = useTranslation()
  const rows: { label: string; a: number; b: number; bonus: boolean }[] = []
  for (const k of new Set([...Object.keys(now.stats), ...Object.keys(worn.stats)])) rows.push({ label: t(`progress.statNames.${k}`, { defaultValue: k }), a: now.stats[k] ?? 0, b: worn.stats[k] ?? 0, bonus: false })
  for (const k of new Set([...Object.keys(now.bonuses), ...Object.keys(worn.bonuses)])) rows.push({ label: t(`progress.derived.${k}`, { defaultValue: k }), a: now.bonuses[k] ?? 0, b: worn.bonuses[k] ?? 0, bonus: true })
  const shown = rows.filter((r) => r.a !== 0 || r.b !== 0)
  if (shown.length === 0) return null
  const fmt = (v: number, bonus: boolean) => (bonus ? bonusText(v) : v > 0 ? `+${v}` : String(v))
  return (
    <div className="rounded border border-slate-700 p-2 text-xs">
      <p className="mb-1 text-slate-400">{t('economy.compare.title', { name: wornName })}</p>
      <table className="w-full">
        <thead><tr className="text-slate-500"><th className="text-left font-normal" /><th className="text-right font-normal">{t('economy.compare.worn')}</th><th className="text-right font-normal">{t('economy.compare.this')}</th><th className="text-right font-normal">Δ</th></tr></thead>
        <tbody>
          {shown.map((r) => {
            const d = Math.round((r.a - r.b) * 100) / 100
            return (
              <tr key={r.label}>
                <td className="text-slate-300">{r.label}</td>
                <td className="text-right text-slate-400">{fmt(r.b, r.bonus)}</td>
                <td className="text-right text-slate-200">{fmt(r.a, r.bonus)}</td>
                <td className={`text-right font-semibold ${d > 0 ? 'text-emerald-300' : d < 0 ? 'text-red-300' : 'text-slate-500'}`}>{d === 0 ? '=' : fmt(d, r.bonus)}</td>
              </tr>
            )
          })}
        </tbody>
      </table>
    </div>
  )
}
