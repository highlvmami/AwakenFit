import { Glyph } from '../../system-ui/Glyph'
import { ItemArt } from './ItemArt'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { playSound } from '../../system-ui/sound'
import { notify } from '../../system-ui/notificationStore'
import { SkeletonGrid } from '../../system-ui/states'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { haptic } from '../progress/haptics'
import { rankColor } from '../combat/logic'
import { loc } from '../training/types'
import { ChestOddsTable, companionText, ItemStats, PriceTag, RarityLabel, TryOn, Wallet } from './components'
import { economyApi } from './economyApi'
import { useInventory, useInventoryMutation, useMarket } from './hooks'
import { countdown, discountPercent, effectAmount, groupOffers, offerBlock, rarityColor, rarityIndex } from './logic'
import type { Market, Offer } from './types'

/** E2 — the market: a daily rotation with a discount plus the permanent shelves. No real-money purchases (E1). */
export function MarketPage() {
  const { t } = useTranslation()
  const market = useMarket()
  const inventory = useInventory()
  const [selected, setSelected] = useState<Offer | null>(null)
  const [trying, setTrying] = useState<string | null>(null)

  if (market.isLoading || !market.data) {
    return <div className="space-y-4"><h1 className="text-xl font-bold tracking-widest text-sky-200 uppercase">{t('economy.market')}</h1><SkeletonGrid cells={8} /></div>
  }
  const m = market.data

  return (
    <div className="mx-auto max-w-6xl space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-xl font-bold tracking-widest text-sky-200 uppercase">{t('economy.market')}</h1>
        <div className="flex flex-wrap items-center gap-3"><Wallet gold={m.gold} diamonds={m.diamonds} /><Link to="/inventory" className="system-button-ghost px-3 py-1 text-sm"><Glyph e="🎒" /> {t('economy.inventory')}</Link></div>
      </div>
      <p className="text-xs text-slate-400">
        {t('economy.noRealMoney')}
        {m.chaDiscount > 0 && <> · <span className="text-emerald-300">{t('economy.chaDiscount', { value: m.chaDiscount.toFixed(1) })}</span></>}
      </p>

      {m.rotation.length > 0 && (
        <section className="system-card space-y-2 border-amber-400/40" aria-label={t('economy.rotation.title')}>
          <div className="flex flex-wrap items-center justify-between gap-2">
            <h2 className="text-sm tracking-widest text-amber-200 uppercase"><Glyph e="⏳" /> {t('economy.rotation.title')} <span className="text-emerald-300">−%{Math.round(m.rotationDiscount * 100)}</span></h2>
            <Countdown resetsAt={m.resetsAt} onDone={() => void market.refetch()} />
          </div>
          <OfferGrid offers={m.rotation} market={m} onPick={setSelected} />
        </section>
      )}

      {groupOffers(m.offers).map(([category, list]) => (
        <section key={category} className="system-card space-y-2" aria-label={t(`economy.categories.${category}`)}>
          <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t(`economy.categories.${category}`)}</h2>
          <OfferGrid offers={list} market={m} onPick={setSelected} />
        </section>
      ))}

      {selected && !trying && <BuyWindow offer={selected} market={m} onTry={() => setTrying(selected.item.key)} onClose={() => setSelected(null)} />}
      {trying && <TryOn itemKey={trying} inventory={inventory.data ? { ...inventory.data, catalog: { ...inventory.data.catalog, [trying]: selected!.item } } : undefined} onClose={() => setTrying(null)} />}
    </div>
  )
}

function Countdown({ resetsAt, onDone }: { resetsAt: string; onDone: () => void }) {
  const { t } = useTranslation()
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    const id = window.setInterval(() => setNow(Date.now()), 1000)
    return () => window.clearInterval(id)
  }, [])
  const left = countdown(resetsAt, now)
  useEffect(() => { if (left === '00:00:00') onDone() }, [left, onDone])
  return <span className="text-xs text-slate-300 tabular-nums">{t('economy.rotation.resets')} {left}</span>
}

function OfferGrid({ offers, market, onPick }: { offers: Offer[]; market: Market; onPick: (o: Offer) => void }) {
  const { t, i18n } = useTranslation()
  return (
    <ul className="grid grid-cols-2 gap-2 sm:grid-cols-4">
      {offers.map((o) => {
        const block = offerBlock(o, market)
        const cut = discountPercent(o)
        return (
          <li key={o.key}>
            <button type="button" onClick={() => onPick(o)}
              className={`relative flex h-full w-full flex-col items-center gap-1 rounded border-2 bg-slate-900/60 p-2 text-center transition hover:brightness-125 ${rarityIndex(o.item.rarity) >= 3 ? 'rarity-glow' : ''} ${block === 'locked' || block === 'owned' || block === 'limit' ? 'opacity-55' : ''}`}
              style={{ borderColor: rarityColor(o.item.rarity), '--rarity': rarityColor(o.item.rarity) } as React.CSSProperties}>
              {cut > 0 && <span className="absolute top-1 right-1 rounded bg-emerald-500/90 px-1 text-[10px] font-bold text-slate-950">−%{cut}</span>}
              <span aria-hidden><ItemArt item={o.item} size={56} /></span>
              <span className="text-xs leading-tight text-slate-100">{loc(o.item.name, i18n.language)}{o.quantity > 1 && ` ×${o.quantity}`}</span>
              <RarityLabel rarity={o.item.rarity} />
              <span className="text-xs"><PriceTag price={o.price} short /></span>
              {block === 'locked' && <span className="text-[10px] text-red-300"><Glyph e="🔒" /> {o.minRank && o.minRank !== 'E' ? t('economy.needRank', { rank: o.minRank }) : t('economy.minLevel', { level: o.minLevel })}</span>}
              {block !== 'locked' && o.minRank && o.minRank !== 'E' && <span className="text-[10px]" style={{ color: rankColor(o.minRank) }}>{t('economy.rankOnly', { rank: o.minRank })}</span>}
              {block === 'owned' && <span className="text-[10px] text-emerald-300">{t('economy.owned')}</span>}
              {block === 'limit' && <span className="text-[10px] text-amber-300">{t('economy.soldOutToday')}</span>}
              {o.dailyLimit > 0 && block !== 'limit' && <span className="text-[10px] text-slate-400">{t('economy.dailyLimit', { left: o.dailyLimit - o.boughtToday, max: o.dailyLimit })}</span>}
            </button>
          </li>
        )
      })}
    </ul>
  )
}

function BuyWindow({ offer, market, onTry, onClose }: { offer: Offer; market: Market; onTry: () => void; onClose: () => void }) {
  const { t, i18n } = useTranslation()
  const [count, setCount] = useState(1)
  const item = offer.item
  const block = offerBlock(offer, market)
  const stackable = item.stackable
  const maxCount = Math.max(1, Math.min(99, offer.dailyLimit > 0 ? offer.dailyLimit - offer.boughtToday : 99))
  const total = { gold: offer.price.gold * count, diamonds: offer.price.diamonds * count }
  const affordable = total.gold <= market.gold && total.diamonds <= market.diamonds
  const buy = useInventoryMutation((n: number) => economyApi.buy(offer.key, n), () => {
    playSound('coin'); void haptic('tap')
    notify({ variant: 'success', title: t('economy.bought', { name: loc(item.name, i18n.language) }) }, false)
    onClose()
  })

  return (
    <SystemWindow modal title={loc(item.name, i18n.language)} onClose={onClose}
      actions={<>
        <button type="button" className="system-button-ghost" onClick={onClose}>{t('common.cancel')}</button>
        <button type="button" className="system-button" disabled={(!!block && block !== 'money') || !affordable || buy.isPending} onClick={() => buy.mutate(count)}>
          {t('economy.buy')} · <PriceTag price={total} />
        </button>
      </>}>
      <div className="space-y-3 text-sm">
        <div className="flex items-start gap-3">
          <span className="rounded" aria-hidden><ItemArt item={item} size={96} /></span>
          <div className="space-y-0.5">
            <RarityLabel rarity={item.rarity} />
            <p className="text-xs text-slate-400">{t(`economy.kinds.${item.kind}`)}{item.slot && ` · ${t(`economy.slots.${item.slot}`)}`}{offer.quantity > 1 && ` · ×${offer.quantity}`}</p>
            {item.minLevel > 1 && <p className={`text-xs ${item.minLevel > market.level ? 'text-red-300' : 'text-slate-400'}`}>{t('economy.minLevel', { level: item.minLevel })}</p>}
          </div>
        </div>
        {loc(item.description, i18n.language) && <p className="text-slate-300">{loc(item.description, i18n.language)}</p>}
        <ItemStats stats={item.stats} bonuses={item.bonuses} />
        {item.effect && <p className="text-emerald-300">{t(`economy.effects.types.${item.effect.type}`, { amount: effectAmount(item.effect.type, item.effect.amount) })}{item.effect.hours > 0 && ` · ${t('economy.effects.hours', { n: item.effect.hours })}`}</p>}
        {item.companion && <p className="text-emerald-300">{companionText(item.companion, t)}</p>}
        {item.kind === 'Chest' && <ChestOddsTable itemKey={item.key} />}
        {item.kind === 'Cosmetic' && <p className="text-xs text-slate-400">{t('economy.cosmeticNote')}</p>}
        {item.look && <button type="button" className="system-button-ghost" onClick={onTry}><Glyph e="👁" /> {t('economy.tryOn.button')}</button>}
        {stackable && !block && (
          <label className="flex items-center gap-2">
            {t('economy.count')}
            <input type="number" min={1} max={maxCount} value={count} className="system-input w-20"
              onChange={(e) => setCount(Math.max(1, Math.min(maxCount, Number(e.target.value) || 1)))} />
          </label>
        )}
        {block === 'locked' && <p className="text-red-300"><Glyph e="🔒" /> {offer.minRank && offer.minRank !== 'E' && offer.minLevel <= market.level ? t('economy.needRank', { rank: offer.minRank }) : t('economy.minLevel', { level: offer.minLevel })}</p>}
        {block === 'owned' && <p className="text-emerald-300">{t('economy.owned')}</p>}
        {block === 'limit' && <p className="text-amber-300">{t('economy.soldOutToday')}</p>}
        {!affordable && !block && <p className="text-red-300">{t('economy.notEnough')}</p>}
      </div>
    </SystemWindow>
  )
}
