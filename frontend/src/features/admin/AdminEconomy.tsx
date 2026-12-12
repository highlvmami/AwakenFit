import { Glyph } from '../../system-ui/Glyph'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { notify } from '../../system-ui/notificationStore'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { adminEconomyApi } from '../economy/economyApi'
import { rarityColor } from '../economy/logic'
import { RARITIES, type EconomyBalance, type Inventory } from '../economy/types'
import { loc, type Localized } from '../training/types'
import { adminQuestsApi } from '../quests/questsApi'
import { ErrorText, PageTitle, tableClass } from './shared'

const NUMBERS = ['priceMultiplier', 'sellRatio', 'rotationSize', 'rotationDiscount', 'maxActiveEffects', 'enhanceGoldBase', 'enhanceStatPerLevel', 'luckRarityFactor'] as const

/** Stage 7 — P3 economy dashboard and every economy number (prices, enhancement odds, rotation, effect limit). */
export function AdminEconomy() {
  const { t } = useTranslation()
  return (
    <div className="max-w-4xl space-y-6">
      <PageTitle>{t('admin.economy.title')}</PageTitle>
      <p className="text-sm text-slate-400">{t('admin.economy.help')} <Link className="text-sky-300 underline" to="/admin/content">{t('admin.economy.contentLink')}</Link></p>
      <Dashboard />
      <BalanceForm />
    </div>
  )
}

function Dashboard() {
  const { t } = useTranslation()
  const q = useQuery({ queryKey: ['admin', 'economy', 'dashboard'], queryFn: adminEconomyApi.dashboard })
  if (!q.data) return <ErrorText error={q.error} />
  const d = q.data
  const maxDay = Math.max(1, ...d.days.map((x) => Math.max(x.goldEarned, x.goldSpent)))
  const tiles = [
    [t('admin.economy.goldTotal'), d.goldInCirculation.toLocaleString()],
    [t('admin.economy.diamondsTotal'), d.diamondsInCirculation.toLocaleString()],
    [t('admin.economy.average'), Math.round(d.averageGold).toLocaleString()],
    [t('admin.economy.median'), Math.round(d.medianGold).toLocaleString()],
    [t('admin.economy.inflation'), `${d.weeklyGoldInflation >= 0 ? '+' : ''}${(d.weeklyGoldInflation * 100).toFixed(1)}%`],
    [t('admin.economy.multiplier'), `×${d.priceMultiplier}`],
  ]
  return (
    <section className="space-y-3" aria-label={t('admin.economy.dashboard')}>
      <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('admin.economy.dashboard')}</h2>
      <div className="grid grid-cols-2 gap-2 sm:grid-cols-3">
        {tiles.map(([k, v]) => <div key={k} className="system-card"><p className="text-xs text-slate-400">{k}</p><p className="text-lg font-bold text-sky-100">{v}</p></div>)}
      </div>
      {d.weeklyGoldInflation > 0.25 && <p className="text-sm text-amber-300">{t('admin.economy.inflationWarn')}</p>}
      <div className="system-card">
        <p className="mb-2 text-xs text-slate-400">{t('admin.economy.flow')} <span className="text-emerald-300">■ {t('admin.economy.earned')}</span> <span className="text-red-300">■ {t('admin.economy.spent')}</span></p>
        <div className="flex h-32 items-end gap-1" role="img" aria-label={t('admin.economy.flow')}>
          {d.days.map((x) => (
            <div key={x.day} className="flex h-full flex-1 items-end gap-px" title={`${x.day}: +${x.goldEarned} / −${x.goldSpent}`}>
              <div className="flex-1 bg-emerald-400/70" style={{ height: `${(x.goldEarned / maxDay) * 100}%` }} />
              <div className="flex-1 bg-red-400/70" style={{ height: `${(x.goldSpent / maxDay) * 100}%` }} />
            </div>
          ))}
        </div>
      </div>
      <div className="grid gap-3 sm:grid-cols-2">
        <div className="system-card overflow-x-auto">
          <p className="mb-1 text-xs text-slate-400">{t('admin.economy.topItems')}</p>
          <table className={tableClass}>
            <thead><tr><th>{t('admin.economy.item')}</th><th>{t('admin.economy.count')}</th><th><Glyph e="🪙" /></th><th><Glyph e="💎" /></th></tr></thead>
            <tbody>{d.topItems.map((i) => <tr key={i.ref}><td className="font-mono text-xs">{i.ref}</td><td>{i.count}</td><td>{i.gold.toLocaleString()}</td><td>{i.diamonds}</td></tr>)}</tbody>
          </table>
        </div>
        <div className="system-card">
          <p className="mb-1 text-xs text-slate-400">{t('admin.economy.spentBy')}</p>
          <ul className="text-sm">
            {Object.entries(d.spentByReason).map(([k, v]) => <li key={k} className="flex justify-between"><span>{t(`admin.economy.reasons.${k}`, { defaultValue: k })}</span><span><Glyph e="🪙" /> {v.toLocaleString()}</span></li>)}
          </ul>
          <p className="mt-2 text-xs text-slate-500">{t('admin.economy.holders', { n: d.holders })}</p>
        </div>
      </div>
    </section>
  )
}

function BalanceForm() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const q = useQuery({ queryKey: ['admin', 'economy', 'balance'], queryFn: adminEconomyApi.balance })
  const [form, setForm] = useState<EconomyBalance | null>(null)
  useEffect(() => { if (q.data) setForm(q.data) }, [q.data])
  const save = useMutation({
    mutationFn: () => adminEconomyApi.save(form!),
    onSuccess: (d) => {
      qc.setQueryData(['admin', 'economy', 'balance'], d)
      void qc.invalidateQueries({ queryKey: ['market'] })
      void qc.invalidateQueries({ queryKey: ['inventory'] })
      notify({ variant: 'success', title: t('common.saved') })
    },
  })
  const factory = useMutation({ mutationFn: adminEconomyApi.factory, onSuccess: (d) => setForm(d) })
  if (!form) return <ErrorText error={q.error} />
  const setList = (k: 'enhanceRates' | 'enhanceStones' | 'rarityFactors', i: number, v: number) => setForm({ ...form, [k]: form[k].map((x, j) => (j === i ? v : x)) })

  return (
    <form className="space-y-4" onSubmit={(e) => { e.preventDefault(); save.mutate() }}>
      <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('admin.economy.balance')}</h2>
      <ErrorText error={save.error} />
      <fieldset className="system-card grid gap-3 sm:grid-cols-3">
        {NUMBERS.map((k) => (
          <label key={k} className="text-sm">{t(`admin.economy.fields.${k}`)}
            <input className="system-input" type="number" step="any" value={form[k]} onChange={(e) => setForm({ ...form, [k]: Number(e.target.value) })} />
          </label>
        ))}
        <label className="text-sm">{t('admin.economy.fields.stoneItem')}
          <input className="system-input font-mono" value={form.stoneItem} onChange={(e) => setForm({ ...form, stoneItem: e.target.value })} />
        </label>
      </fieldset>
      <fieldset className="system-card overflow-x-auto">
        <legend className="px-1 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('admin.economy.enhanceTable')}</legend>
        <p className="mb-2 text-xs text-slate-400">{t('admin.economy.enhanceHelp')}</p>
        <table className="text-sm">
          <thead><tr className="text-left text-slate-400"><th className="pr-2">+</th><th>{t('admin.economy.rate')}</th><th>{t('admin.economy.stones')}</th></tr></thead>
          <tbody>
            {form.enhanceRates.map((r, i) => (
              <tr key={i}>
                <td className="pr-2 font-bold">+{i + 1}</td>
                <td><input className="system-input w-24" type="number" step="any" value={r} aria-label={`+${i + 1} ${t('admin.economy.rate')}`} onChange={(e) => setList('enhanceRates', i, Number(e.target.value))} /></td>
                <td><input className="system-input w-20" type="number" value={form.enhanceStones[i] ?? 0} aria-label={`+${i + 1} ${t('admin.economy.stones')}`} onChange={(e) => setList('enhanceStones', i, Number(e.target.value))} /></td>
              </tr>
            ))}
          </tbody>
        </table>
      </fieldset>
      <fieldset className="system-card grid grid-cols-5 gap-2">
        <legend className="px-1 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('admin.economy.rarityFactors')}</legend>
        {RARITIES.map((r, i) => (
          <label key={r} className="text-xs" style={{ color: rarityColor(r) }}>{t(`economy.rarity.${r}`)}
            <input className="system-input" type="number" step="any" value={form.rarityFactors[i]} onChange={(e) => setList('rarityFactors', i, Number(e.target.value))} />
          </label>
        ))}
      </fieldset>
      <div className="flex gap-2">
        <button className="system-button" disabled={save.isPending}>{t('common.save')}</button>
        <button type="button" className="system-button-ghost" onClick={() => factory.mutate()}>{t('admin.balanceDefaults')}</button>
      </div>
    </form>
  )
}

/** Admin → Users → Inventory: see what a user owns, give or take items, correct the wallet. Every change is audited. */
export function AdminUserInventoryPanel({ userId, userName, onClose }: { userId: string; userName: string; onClose: () => void }) {
  const { t, i18n } = useTranslation()
  const qc = useQueryClient()
  const key = ['admin', 'inventory', userId]
  const q = useQuery({ queryKey: key, queryFn: () => adminEconomyApi.inventory(userId) })
  const [give, setGive] = useState({ itemKey: '', quantity: 1, reason: '' })
  const [wallet, setWallet] = useState({ gold: 0, diamonds: 0, reason: '' })
  const done = (inv: Inventory) => { qc.setQueryData(key, inv); notify({ variant: 'success', title: t('common.saved') }) }
  const giveM = useMutation({ mutationFn: () => adminEconomyApi.give(userId, give.itemKey, give.quantity, give.reason), onSuccess: done })
  const removeM = useMutation({ mutationFn: (id: string) => adminEconomyApi.remove(userId, id), onSuccess: done })
  const walletM = useMutation({
    mutationFn: () => adminEconomyApi.wallet(userId, wallet.gold, wallet.diamonds, wallet.reason),
    onSuccess: (inv) => { done(inv); setWallet({ gold: 0, diamonds: 0, reason: '' }) },
  })
  const inv = q.data
  // Every item in content, not only the ones the user owns.
  const all = useQuery({ queryKey: ['admin', 'content', 'item'], queryFn: () => adminQuestsApi.content('item') })
  const catalog = (all.data ?? []).filter((c) => c.isActive).map((c) => ({ key: c.key, icon: String(c.spec.icon ?? ''), name: c.spec.name as Localized }))
    .sort((a, b) => a.key.localeCompare(b.key))

  return (
    <SystemWindow modal title={`${t('admin.usersTable.inventory')}: ${userName}`} onClose={onClose} className="max-w-3xl!"
      actions={<button type="button" className="system-button-ghost" onClick={onClose}>{t('common.close')}</button>}>
      <ErrorText error={q.error ?? giveM.error ?? removeM.error ?? walletM.error} />
      {inv && (
        <div className="max-h-[65vh] space-y-4 overflow-y-auto pr-1 text-sm">
          <p><Glyph e="🪙" /> {inv.gold.toLocaleString()}  · <Glyph e="💎" /> {inv.diamonds.toLocaleString()} · {t('progress.lvShort')} {inv.level}</p>
          <table className={tableClass}>
            <thead><tr><th>{t('admin.economy.item')}</th><th>{t('admin.economy.count')}</th><th>+</th><th /></tr></thead>
            <tbody>
              {inv.items.map((e) => {
                const item = inv.catalog[e.itemKey]
                return (
                  <tr key={e.id}>
                    <td><span style={{ color: rarityColor(item?.rarity) }}><Glyph e={item?.icon} /> {item ? loc(item.name, i18n.language) : e.itemKey}</span>{(e.equippedSlot || e.cosmeticSlot || e.isCompanion) && <span className="text-xs text-sky-300"> · {t('economy.wornShort')}</span>}</td>
                    <td>{e.quantity}</td>
                    <td>{e.enhancement || ''}</td>
                    <td className="text-right"><button type="button" className="system-button-danger px-2 py-0.5 text-xs" disabled={removeM.isPending} onClick={() => removeM.mutate(e.id)}>{t('common.delete')}</button></td>
                  </tr>
                )
              })}
            </tbody>
          </table>
          <form className="grid gap-2 sm:grid-cols-4" onSubmit={(e) => { e.preventDefault(); giveM.mutate() }}>
            <label className="text-xs sm:col-span-2">{t('admin.economy.giveItem')}
              <select className="system-input" required value={give.itemKey} onChange={(e) => setGive({ ...give, itemKey: e.target.value })}>
                <option value="">—</option>
                {catalog.map((c) => <option key={c.key} value={c.key}><Glyph e={c.icon} /> {loc(c.name, i18n.language)} ({c.key})</option>)}
              </select>
            </label>
            <label className="text-xs">{t('admin.economy.count')}
              <input className="system-input" type="number" min={1} max={99} value={give.quantity} onChange={(e) => setGive({ ...give, quantity: Number(e.target.value) })} />
            </label>
            <label className="text-xs">{t('admin.economy.reason')}
              <input className="system-input" value={give.reason} onChange={(e) => setGive({ ...give, reason: e.target.value })} />
            </label>
            <button className="system-button sm:col-span-4" disabled={giveM.isPending || !give.itemKey}>{t('admin.economy.give')}</button>
          </form>
          <form className="grid gap-2 sm:grid-cols-4" onSubmit={(e) => { e.preventDefault(); walletM.mutate() }}>
            <label className="text-xs"><Glyph e="🪙" /> ±
              <input className="system-input" type="number" value={wallet.gold} onChange={(e) => setWallet({ ...wallet, gold: Number(e.target.value) })} />
            </label>
            <label className="text-xs"><Glyph e="💎" /> ±
              <input className="system-input" type="number" value={wallet.diamonds} onChange={(e) => setWallet({ ...wallet, diamonds: Number(e.target.value) })} />
            </label>
            <label className="text-xs sm:col-span-2">{t('admin.economy.reason')}
              <input className="system-input" value={wallet.reason} onChange={(e) => setWallet({ ...wallet, reason: e.target.value })} />
            </label>
            <button className="system-button sm:col-span-4" disabled={walletM.isPending || (wallet.gold === 0 && wallet.diamonds === 0)}>{t('admin.economy.adjustWallet')}</button>
          </form>
        </div>
      )}
    </SystemWindow>
  )
}
