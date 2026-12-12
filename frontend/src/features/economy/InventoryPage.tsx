import { Glyph } from '../../system-ui/Glyph'
import { useMutation } from '@tanstack/react-query'
import { useEffect, useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { translateError } from '../../lib/apiError'
import { notify } from '../../system-ui/notificationStore'
import { playSound } from '../../system-ui/sound'
import { SkeletonGrid } from '../../system-ui/states'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { CharacterView } from '../character/CharacterView'
import { useCharacter, useQuality } from '../character/hooks'
import { haptic } from '../progress/haptics'
import { loc } from '../training/types'
import { ChestOddsTable, ChestReveal, CompareBlock, companionText, ItemStats, ItemTile, RarityLabel, TryOn, Wallet } from './components'
import { economyApi } from './economyApi'
import { useEconomyRefresh, useInventory, useInventoryMutation } from './hooks'
import { activeEffects, bonusText, effectAmount, groupInventory, isWorn, rarityColor, remaining } from './logic'
import { EQUIP_SLOTS, ITEM_KINDS, RARITIES, type ChestResult, type Inventory, type InventoryEntry } from './types'

export function EconomyNav() {
  const { t } = useTranslation()
  return (
    <div className="flex gap-2">
      <Link to="/inventory" className="system-button-ghost px-3 py-1 text-sm"><Glyph e="🎒" /> {t('economy.inventory')}</Link>
      <Link to="/market" className="system-button-ghost px-3 py-1 text-sm"><Glyph e="🏪" /> {t('economy.market')}</Link>
    </div>
  )
}

/** C1/C4/C5/J4 — what the hunter owns, what they wear, and their active effects. */
export function InventoryPage() {
  const { t } = useTranslation()
  const inventory = useInventory()
  const character = useCharacter()
  const quality = useQuality()
  const [selected, setSelected] = useState<string | null>(null)
  const [fKind, setFKind] = useState('')
  const [fSlot, setFSlot] = useState('')
  const [fRarity, setFRarity] = useState('')
  const [fText, setFText] = useState('')
  const showGear = useInventoryMutation((show: boolean) => economyApi.showGear(show))

  if (inventory.isLoading || !inventory.data) {
    return <div className="space-y-4"><h1 className="system-title">{t('economy.inventory')}</h1><SkeletonGrid cells={12} /></div>
  }
  const inv = inventory.data
  const entry = inv.items.find((e) => e.id === selected)
  const byId = new Map(inv.items.map((e) => [e.id, e]))
  const groups = groupInventory(inv)
    .map(([k, list]) => [k, list.filter((e) => {
      const it = inv.catalog[e.itemKey]
      if (!it) return true
      if (fSlot && it.slot !== fSlot) return false
      if (fRarity && it.rarity !== fRarity) return false
      if (fText && !`${it.name.tr} ${it.name.en}`.toLowerCase().includes(fText.toLowerCase())) return false
      return true
    })] as [typeof k, typeof list])
    .filter(([k, l]) => l.length > 0 && (!fKind || k === fKind))

  return (
    <div className="mx-auto max-w-6xl space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-xl font-bold tracking-widest text-sky-200 uppercase">{t('economy.inventory')}</h1>
        <div className="flex flex-wrap items-center gap-3"><Wallet gold={inv.gold} diamonds={inv.diamonds} /><Link to="/market" className="system-button px-3 py-1 text-sm"><Glyph e="🏪" /> {t('economy.market')}</Link></div>
      </div>

      <div className="grid gap-4 lg:grid-cols-[minmax(0,2fr)_minmax(0,3fr)]">
        <section className="system-card space-y-3" aria-label={t('economy.equipment')}>
          <div className="h-72 overflow-hidden rounded border border-sky-900/60">
            {character.data && (
              <CharacterView className="h-full w-full" appearance={character.data.appearance} parts={character.data.parts} visual={character.data.visual}
                quality={quality} gear={inv.loadout.showGear ? inv.looks : null} companion={inv.companion} camera="front" label={t('economy.equipment')} />
            )}
          </div>
          <label className="flex items-center gap-2 text-sm">
            <input type="checkbox" checked={inv.loadout.showGear} onChange={(e) => showGear.mutate(e.target.checked)} />
            {t('economy.showGear')}
          </label>
          <div className="grid grid-cols-4 gap-2">
            {EQUIP_SLOTS.map((slot) => {
              const worn = byId.get(inv.loadout.equipped[slot] ?? '')
              const cosmetic = byId.get(inv.loadout.cosmetics[slot] ?? '')
              return (
                <div key={slot} className="space-y-0.5">
                  <p className="text-[10px] tracking-wider text-slate-400 uppercase">{t(`economy.slots.${slot}`)}</p>
                  {worn || cosmetic
                    ? <ItemTile item={inv.catalog[(worn ?? cosmetic)!.itemKey]} enhancement={worn?.enhancement} onClick={() => setSelected((worn ?? cosmetic)!.id)}
                        badge={cosmetic ? '✦' : undefined} />
                    : <div className="flex h-24 items-center justify-center rounded border-2 border-dashed border-slate-700 text-xs text-slate-600">—</div>}
                </div>
              )
            })}
            <div className="space-y-0.5">
              <p className="text-[10px] tracking-wider text-slate-400 uppercase">{t('economy.slots.companion')}</p>
              {inv.loadout.companion && byId.get(inv.loadout.companion)
                ? <ItemTile item={inv.catalog[byId.get(inv.loadout.companion)!.itemKey]} onClick={() => setSelected(inv.loadout.companion)} />
                : <div className="flex h-24 items-center justify-center rounded border-2 border-dashed border-slate-700 text-xs text-slate-600">—</div>}
            </div>
          </div>
          {inv.companion && (
            <p className="text-sm text-slate-300">
              {t('economy.companion.level', { level: inv.companion.level })} · {t(`progress.statNames.${inv.companion.stat}`)} +{inv.companion.bonus}
            </p>
          )}
          <Effects inv={inv} />
          <Sets inv={inv} />
        </section>

        <section className="space-y-4" aria-label={t('economy.items')}>
          <div className="system-card grid grid-cols-2 gap-2 text-xs sm:grid-cols-4" role="search" aria-label={t('economy.filter.title')}>
            <input type="search" value={fText} onChange={(e) => setFText(e.target.value)} placeholder={t('economy.filter.search')} className="system-input col-span-2 sm:col-span-4" />
            <select value={fKind} onChange={(e) => setFKind(e.target.value)} className="system-input" aria-label={t('economy.filter.kind')}>
              <option value="">{t('economy.filter.allKinds')}</option>
              {ITEM_KINDS.map((k) => <option key={k} value={k}>{t(`economy.kinds.${k}`)}</option>)}
            </select>
            <select value={fSlot} onChange={(e) => setFSlot(e.target.value)} className="system-input" aria-label={t('economy.filter.slot')}>
              <option value="">{t('economy.filter.allSlots')}</option>
              {EQUIP_SLOTS.map((k) => <option key={k} value={k}>{t(`economy.slots.${k}`)}</option>)}
            </select>
            <select value={fRarity} onChange={(e) => setFRarity(e.target.value)} className="system-input" aria-label={t('economy.filter.rarity')}>
              <option value="">{t('economy.filter.allRarities')}</option>
              {RARITIES.map((k) => <option key={k} value={k}>{t(`economy.rarity.${k}`, { defaultValue: k })}</option>)}
            </select>
            {(fKind || fSlot || fRarity || fText) && <button type="button" className="system-button-ghost col-span-2 px-2 py-1 sm:col-span-4" onClick={() => { setFKind(''); setFSlot(''); setFRarity(''); setFText('') }}>{t('economy.filter.clear')}</button>}
          </div>
          {groups.length === 0 && <p className="system-card text-sm text-slate-400">{t('economy.emptyInventory')}</p>}
          {groups.map(([kind, list]) => (
            <div key={kind} className="system-card space-y-2">
              <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t(`economy.kinds.${kind}`)} <span className="text-slate-500">({list.length})</span></h2>
              <ul className="grid grid-cols-3 gap-2 sm:grid-cols-5">
                {list.map((e) => (
                  <li key={e.id}>
                    <ItemTile item={inv.catalog[e.itemKey]} quantity={e.quantity} enhancement={e.enhancement} onClick={() => setSelected(e.id)}
                      badge={isWorn(e) ? t('economy.wornShort') : undefined} />
                  </li>
                ))}
              </ul>
            </div>
          ))}
        </section>
      </div>
      {entry && <ItemDetail inv={inv} entry={entry} onClose={() => setSelected(null)} />}
    </div>
  )
}

function Effects({ inv }: { inv: Inventory }) {
  const { t, i18n } = useTranslation()
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    const id = window.setInterval(() => setNow(Date.now()), 30_000)
    return () => window.clearInterval(id)
  }, [])
  const list = activeEffects(inv.effects, now)
  return (
    <div className="space-y-1">
      <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('economy.effects.title')} <span className="text-slate-500">{list.length}/{inv.maxEffects}</span></h2>
      {list.length === 0 && <p className="text-xs text-slate-500">{t('economy.effects.none')}</p>}
      <ul className="space-y-1 text-sm">
        {list.map((e) => {
          const r = remaining(e.endsAt, now)
          const item = inv.catalog[e.itemKey]
          const future = new Date(e.startsAt).getTime() > now
          return (
            <li key={e.id} className="flex items-center justify-between gap-2 rounded border border-emerald-400/30 px-2 py-1">
              <span><Glyph e={item?.icon} /> {item ? loc(item.name, i18n.language) : e.itemKey}</span>
              <span className="text-xs text-emerald-300">
                {t(`economy.effects.types.${e.type}`, { amount: effectAmount(e.type, e.amount) })} · {future ? t('economy.effects.starts') : t('economy.effects.left', { h: r.hours, m: r.minutes })}
              </span>
            </li>
          )
        })}
      </ul>
    </div>
  )
}

/** K3 — set progress and which bonus tiers are active. */
function Sets({ inv }: { inv: Inventory }) {
  const { t, i18n } = useTranslation()
  const sets = inv.sets.filter((s) => s.equipped > 0 || s.pieces.some((p) => inv.items.some((e) => e.itemKey === p)))
  if (sets.length === 0) return null
  return (
    <div className="space-y-2">
      <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('economy.sets.title')}</h2>
      {sets.map((s) => (
        <div key={s.key} className="rounded border border-slate-700 p-2 text-sm">
          <p className="flex justify-between"><span className="font-semibold">{loc(s.name, i18n.language)}</span><span className="text-slate-400">{s.equipped}/{s.pieces.length}</span></p>
          <ul className="mt-1 space-y-0.5 text-xs">
            {s.tiers.map((tier) => {
              const on = s.activeTiers.includes(tier.pieces)
              const parts = [
                ...Object.entries(tier.stats).map(([k, v]) => `${t(`progress.statNames.${k}`, { defaultValue: k })} +${v}`),
                ...Object.entries(tier.bonuses).map(([k, v]) => `${t(`progress.derived.${k}`, { defaultValue: k })} ${bonusText(v)}`),
              ]
              return <li key={tier.pieces} className={on ? 'text-emerald-300' : 'text-slate-500'}>{on ? '✓' : '○'} {t('economy.sets.tier', { n: tier.pieces })}: {parts.join(', ')}</li>
            })}
          </ul>
        </div>
      ))}
    </div>
  )
}

function ItemDetail({ inv, entry, onClose }: { inv: Inventory; entry: InventoryEntry; onClose: () => void }) {
  const { t, i18n } = useTranslation()
  const item = inv.catalog[entry.itemKey]
  const refresh = useEconomyRefresh()
  const [sellCount, setSellCount] = useState(1)
  const [chest, setChest] = useState<ChestResult | null>(null)
  const [trying, setTrying] = useState(false)
  const [confirmEnhance, setConfirmEnhance] = useState(false)
  const fail = (e: unknown) => notify({ variant: 'danger', title: translateError(e) }, 'danger')

  const equip = useInventoryMutation(() => economyApi.equip(entry.id), () => { playSound('success'); void haptic('tap') })
  const unequip = useInventoryMutation(() => {
    const slot = entry.equippedSlot ?? entry.cosmeticSlot ?? ''
    return economyApi.unequip(slot, !entry.equippedSlot && !!entry.cosmeticSlot)
  })
  const companion = useInventoryMutation((on: boolean) => economyApi.companion(on ? entry.id : null))
  const use = useInventoryMutation(() => economyApi.use(entry.id), () => notify({ variant: 'success', title: t('economy.used', { name: loc(item?.name, i18n.language) }) }))
  const sell = useInventoryMutation((n: number) => economyApi.sell(entry.id, n), () => { playSound('coin'); onClose() })
  const open = useMutation({
    mutationFn: () => economyApi.open(entry.id),
    onSuccess: (r) => { setChest(r); refresh(r.inventory) },
    onError: fail,
  })
  const enhance = useMutation({
    mutationFn: () => economyApi.enhance(entry.id),
    onSuccess: (r) => {
      refresh(r.inventory)
      setConfirmEnhance(false)
      if (r.success) {
        playSound('record'); void haptic('record')
        notify({ variant: 'success', title: t('economy.enhance.success', { level: r.level }) }, false)
      } else {
        notify({ variant: 'warning', title: t('economy.enhance.failed'), message: t('economy.enhance.kept') }, 'danger')
      }
    },
    onError: fail,
  })
  const busy = equip.isPending || unequip.isPending || use.isPending || sell.isPending || open.isPending || enhance.isPending || companion.isPending

  const levelLocked = !!item && item.minLevel > inv.level
  const wearable = item && (item.kind === 'Equipment' || item.kind === 'Cosmetic') && !!item.slot
  const usable = item?.kind === 'Consumable' && !!item.effect && item.effect.type !== 'HpPotion' && item.effect.type !== 'MpPotion'
  const worn = !!entry.equippedSlot || !!entry.cosmeticSlot
  const next = entry.nextEnhance
  const wornId = item?.slot ? inv.loadout.equipped[item.slot] : undefined
  const wornEntry = wornId ? inv.items.find((e) => e.id === wornId) : undefined
  const maxSell = item?.stackable ? entry.quantity : 1
  const setName = useMemo(() => inv.sets.find((s) => s.key === item?.set), [inv.sets, item?.set])

  if (chest) return <ChestReveal result={chest} catalog={inv.catalog} onClose={() => { setChest(null); if (!inv.items.some((e) => e.id === entry.id)) onClose() }} />
  if (trying) return <TryOn itemKey={entry.itemKey} inventory={inv} onClose={() => setTrying(false)} />

  return (
    <SystemWindow modal title={item ? loc(item.name, i18n.language) + (entry.enhancement ? ` +${entry.enhancement}` : '') : entry.itemKey} onClose={onClose}
      actions={<button type="button" className="system-button-ghost" onClick={onClose}>{t('common.close')}</button>}>
      {item && (
        <div className="space-y-3 text-sm">
          <div className="flex items-start gap-3">
            <span className="rounded border-2 p-2 text-4xl" style={{ borderColor: rarityColor(item.rarity) }} aria-hidden><Glyph e={item.icon} /></span>
            <div className="space-y-0.5">
              <RarityLabel rarity={item.rarity} />
              <p className="text-xs text-slate-400">{t(`economy.kinds.${item.kind}`)}{item.slot && ` · ${t(`economy.slots.${item.slot}`)}`}{entry.quantity > 1 && ` · ×${entry.quantity}`}</p>
              {item.minLevel > 1 && <p className={`text-xs ${levelLocked ? 'text-red-300' : 'text-slate-400'}`}>{t('economy.minLevel', { level: item.minLevel })}</p>}
              {setName && <p className="text-xs text-violet-300">{t('economy.sets.partOf', { name: loc(setName.name, i18n.language) })}</p>}
            </div>
          </div>
          {loc(item.description, i18n.language) && <p className="text-slate-300">{loc(item.description, i18n.language)}</p>}
          <ItemStats stats={entry.stats} bonuses={entry.bonuses} />
          {item.kind === 'Equipment' && !worn && wornEntry && (
            <CompareBlock now={entry} worn={wornEntry} wornName={loc(inv.catalog[wornEntry.itemKey]?.name, i18n.language) + (wornEntry.enhancement ? ` +${wornEntry.enhancement}` : '')} />
          )}
          {item.kind === 'Cosmetic' && <p className="text-xs text-slate-400">{t('economy.cosmeticNote')}</p>}
          {item.effect && <p className="text-emerald-300">{t(`economy.effects.types.${item.effect.type}`, { amount: effectAmount(item.effect.type, item.effect.amount) })}{item.effect.hours > 0 && ` · ${t('economy.effects.hours', { n: item.effect.hours })}`}</p>}
          {item.companion && <p className="text-emerald-300">{companionText(item.companion, t)}{entry.companionLevel != null && ` · ${t('economy.companion.level', { level: entry.companionLevel })}`}</p>}
          {item.kind === 'Chest' && <ChestOddsTable itemKey={item.key} />}

          {next && (
            <div className="rounded border border-amber-400/30 p-2">
              <p className="font-semibold text-amber-200">{t('economy.enhance.title', { level: next.target })}</p>
              <p className="text-xs text-slate-300">
                {t('economy.enhance.chance', { chance: next.chance })}  · <Glyph e="🪙" /> {next.gold.toLocaleString()} · {t('economy.enhance.stones', { n: next.stones, owned: next.stonesOwned })}
              </p>
              <p className="text-xs text-slate-500">{t('economy.enhance.note')}</p>
              {confirmEnhance
                ? <div className="mt-2 flex gap-2">
                    <button type="button" className="system-button" disabled={busy} onClick={() => enhance.mutate()}>{t('economy.enhance.go')}</button>
                    <button type="button" className="system-button-ghost" onClick={() => setConfirmEnhance(false)}>{t('common.cancel')}</button>
                  </div>
                : <button type="button" className="system-button mt-2" disabled={busy || next.stonesOwned < next.stones || next.gold > inv.gold}
                    onClick={() => setConfirmEnhance(true)}><Glyph e="⚒" /> {t('economy.enhance.button')}</button>}
            </div>
          )}
          {item.kind === 'Equipment' && !next && entry.enhancement > 0 && <p className="text-xs text-amber-200">{t('economy.enhance.max')}</p>}

          <div className="flex flex-wrap gap-2">
            {wearable && !worn && <button type="button" className="system-button" disabled={busy || levelLocked} onClick={() => equip.mutate(undefined)}>{t('economy.equip')}</button>}
            {wearable && worn && <button type="button" className="system-button-ghost" disabled={busy} onClick={() => unequip.mutate(undefined)}>{t('economy.unequip')}</button>}
            {wearable && item.look && <button type="button" className="system-button-ghost" onClick={() => setTrying(true)}><Glyph e="👁" /> {t('economy.tryOn.button')}</button>}
            {item.kind === 'Companion' && !entry.isCompanion && <button type="button" className="system-button" disabled={busy} onClick={() => companion.mutate(true)}>{t('economy.companion.set')}</button>}
            {item.kind === 'Companion' && entry.isCompanion && <button type="button" className="system-button-ghost" disabled={busy} onClick={() => companion.mutate(false)}>{t('economy.companion.unset')}</button>}
            {usable && <button type="button" className="system-button" disabled={busy || levelLocked} onClick={() => use.mutate(undefined)}>{t('economy.use')}</button>}
            {item.effect && !usable && <span className="text-xs text-slate-400">{t('economy.combatOnly')}</span>}
            {item.kind === 'Chest' && <button type="button" className="system-button" disabled={busy} onClick={() => open.mutate()}><Glyph e="🎁" /> {t('economy.chest.open')}</button>}
          </div>

          {item.sellable && !worn && !entry.isCompanion && (
            <div className="flex flex-wrap items-center gap-2 border-t border-slate-700 pt-2">
              {maxSell > 1 && (
                <input type="number" min={1} max={maxSell} value={sellCount} aria-label={t('economy.sellCount')}
                  onChange={(e) => setSellCount(Math.max(1, Math.min(maxSell, Number(e.target.value) || 1)))} className="system-input w-20" />
              )}
              <button type="button" className="system-button-ghost" disabled={busy} onClick={() => sell.mutate(Math.min(sellCount, maxSell))}>
                {t('economy.sell', { gold: (entry.sellPrice * Math.min(sellCount, maxSell)).toLocaleString() })}
              </button>
            </div>
          )}
        </div>
      )}
    </SystemWindow>
  )
}
