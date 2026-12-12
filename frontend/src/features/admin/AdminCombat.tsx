import { Glyph } from '../../system-ui/Glyph'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { notify } from '../../system-ui/notificationStore'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { adminCombatApi } from '../combat/combatApi'
import { CHANCE_COLORS, chanceTone } from '../combat/logic'
import { RANKS, type CombatBalance, type SimulateRequest } from '../combat/types'
import { adminQuestsApi } from '../quests/questsApi'
import { loc, type Localized } from '../training/types'
import { JsonFields, PickerContext, type Json } from './AdminMotivation'
import { ErrorText, PageTitle, tableClass } from './shared'

/** Stage 8 — combat dashboard, the balance tester and every combat number (rules, exams, skill points, events, codex). */
export function AdminCombat() {
  const { t } = useTranslation()
  return (
    <div className="max-w-4xl space-y-6">
      <PageTitle>{t('admin.combat.title')}</PageTitle>
      <p className="text-sm text-slate-400">{t('admin.combat.help')} <Link className="text-sky-300 underline" to="/admin/content">{t('admin.economy.contentLink')}</Link></p>
      <Dashboard />
      <Simulator />
      <BalanceForm />
    </div>
  )
}

function Dashboard() {
  const { t } = useTranslation()
  const q = useQuery({ queryKey: ['admin', 'combat', 'dashboard'], queryFn: adminCombatApi.dashboard })
  if (!q.data) return <ErrorText error={q.error} />
  const d = q.data
  return (
    <section className="space-y-3" aria-label={t('admin.combat.dashboard')}>
      <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('admin.combat.dashboard')}</h2>
      <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
        {[[t('admin.combat.fights'), d.fights], [t('admin.combat.winRate'), d.fights ? `${Math.round((d.wins * 100) / d.fights)}%` : '—'],
          [t('admin.combat.events'), d.events], [t('admin.combat.eventsDone'), d.eventsCompleted]].map(([k, v]) => (
          <div key={String(k)} className="system-card"><p className="text-xs text-slate-400">{k}</p><p className="text-lg font-bold text-sky-100">{v}</p></div>
        ))}
      </div>
      <div className="grid gap-3 sm:grid-cols-2">
        <div className="system-card overflow-x-auto">
          <p className="mb-1 text-xs text-slate-400">{t('admin.combat.sources')}</p>
          <table className={tableClass}>
            <thead><tr><th>{t('admin.combat.source')}</th><th>{t('admin.combat.fights')}</th><th>%</th></tr></thead>
            <tbody>{d.sources.map((s) => <tr key={`${s.kind}|${s.key}`}><td className="font-mono text-xs">{s.kind} · {s.key}</td><td>{s.fights}</td><td className={CHANCE_COLORS[chanceTone(s.winRate)]}>{s.winRate}</td></tr>)}</tbody>
          </table>
        </div>
        <div className="system-card space-y-2 text-sm">
          <p className="text-xs text-slate-400">{t('admin.combat.ranks')}</p>
          <p>{RANKS.map((r) => `${r}: ${d.ranks[r] ?? 0}`).join(' · ')}</p>
          <p className="text-xs text-slate-400">{t('admin.combat.classes')}</p>
          <p>{Object.entries(d.classes).map(([k, v]) => `${k}: ${v}`).join(' · ') || '—'}</p>
        </div>
      </div>
    </section>
  )
}

function useContentOptions(type: string) {
  const { i18n } = useTranslation()
  const q = useQuery({ queryKey: ['admin', 'content', type], queryFn: () => adminQuestsApi.content(type as never) })
  return (q.data ?? []).filter((c) => c.isActive)
    .map((c) => ({ id: c.key, label: `${String(c.spec.icon ?? '')} ${loc(c.spec.name as Localized, i18n.language)}` }))
}

/** Runs a fight many times on the server and shows the win rate, with a made-up hero or a real user's. */
function Simulator() {
  const { t } = useTranslation()
  const [req, setReq] = useState<SimulateRequest>({ kind: 'gate', key: '', level: 10, stat: 8, runs: 200, potions: 0, userId: null })
  const options: Record<string, { id: string; label: string }[]> = {
    gate: useContentOptions('gate'),
    boss: useContentOptions('boss'),
    monster: useContentOptions('monster'),
    exam: RANKS.filter((r) => r !== 'E').map((r) => ({ id: r, label: r })),
  }
  const run = useMutation({ mutationFn: () => adminCombatApi.simulate({ ...req, userId: req.userId || null }) })
  const r = run.data
  return (
    <section className="system-card space-y-3" aria-label={t('admin.combat.simulator')}>
      <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('admin.combat.simulator')}</h2>
      <p className="text-xs text-slate-400">{t('admin.combat.simulatorHelp')}</p>
      <form className="grid gap-2 sm:grid-cols-4" onSubmit={(e) => { e.preventDefault(); run.mutate() }}>
        <label className="text-xs">{t('admin.combat.kind')}
          <select className="system-input" value={req.kind} onChange={(e) => setReq({ ...req, kind: e.target.value, key: '' })}>
            {['gate', 'boss', 'exam', 'monster'].map((k) => <option key={k} value={k}>{t(`admin.combat.kinds.${k}`)}</option>)}
          </select>
        </label>
        <label className="text-xs sm:col-span-3">{t('admin.combat.target')}
          <select className="system-input" required value={req.key} onChange={(e) => setReq({ ...req, key: e.target.value })}>
            <option value="">—</option>
            {options[req.kind].map((o) => <option key={o.id} value={o.id}>{o.label} ({o.id})</option>)}
          </select>
        </label>
        <label className="text-xs">{t('admin.combat.level')}<input className="system-input" type="number" min={1} value={req.level} onChange={(e) => setReq({ ...req, level: Number(e.target.value) })} /></label>
        <label className="text-xs">{t('admin.combat.stat')}<input className="system-input" type="number" min={0} value={req.stat} onChange={(e) => setReq({ ...req, stat: Number(e.target.value) })} /></label>
        <label className="text-xs">{t('admin.combat.potions')}<input className="system-input" type="number" min={0} value={req.potions} onChange={(e) => setReq({ ...req, potions: Number(e.target.value) })} /></label>
        <label className="text-xs">{t('admin.combat.runs')}<input className="system-input" type="number" min={1} max={2000} value={req.runs} onChange={(e) => setReq({ ...req, runs: Number(e.target.value) })} /></label>
        <label className="text-xs sm:col-span-3">{t('admin.combat.userId')}<input className="system-input font-mono" value={req.userId ?? ''} placeholder="—" onChange={(e) => setReq({ ...req, userId: e.target.value })} /></label>
        <button className="system-button self-end" disabled={run.isPending || !req.key}>{t('admin.combat.run')}</button>
      </form>
      <ErrorText error={run.error} />
      {r && (
        <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
          <div className="system-card"><p className="text-xs text-slate-400">{t('admin.combat.winRate')}</p><p className={`text-2xl font-bold ${CHANCE_COLORS[chanceTone(r.winRate)]}`}>{r.winRate}%</p></div>
          <div className="system-card"><p className="text-xs text-slate-400">{t('admin.combat.avgTurns')}</p><p className="text-lg font-bold">{r.averageTurns}</p></div>
          <div className="system-card"><p className="text-xs text-slate-400">{t('admin.combat.hpLeft')}</p><p className="text-lg font-bold">{r.averageHpLeft}%</p></div>
          <div className="system-card text-xs"><p className="text-slate-400">{t('admin.combat.hero')}</p><p>HP {r.hero.maxHp}  · <Glyph e="⚔" /> {r.hero.damage}  · <Glyph e="🛡" /> {r.hero.defense}</p></div>
          <p className="text-xs text-slate-400 sm:col-span-4">{r.waves.map((w, i) => `${i + 1}: ${w.map((u) => `${u.maxHp}/${u.damage}`).join(' ')}`).join(' — ')}</p>
        </div>
      )}
    </section>
  )
}

function BalanceForm() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const q = useQuery({ queryKey: ['admin', 'combat', 'balance'], queryFn: adminCombatApi.balance })
  const [form, setForm] = useState<CombatBalance | null>(null)
  useEffect(() => { if (q.data) setForm(q.data) }, [q.data])
  const save = useMutation({
    mutationFn: () => adminCombatApi.save(form!),
    onSuccess: (d) => { qc.setQueryData(['admin', 'combat', 'balance'], d); void qc.invalidateQueries({ queryKey: ['combat'] }); notify({ variant: 'success', title: t('common.saved') }) },
  })
  const factory = useMutation({ mutationFn: adminCombatApi.factory, onSuccess: (d) => setForm(d) })
  const monsters = useContentOptions('monster')
  const items = useContentOptions('item')
  if (!form) return <ErrorText error={q.error} />
  return (
    <form className="space-y-3" onSubmit={(e) => { e.preventDefault(); save.mutate() }}>
      <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('admin.combat.balance')}</h2>
      <ErrorText error={save.error} />
      <PickerContext.Provider value={{ sports: [], exercises: [], items, monsters }}>
        <div className="system-card grid gap-2 sm:grid-cols-3">
          <JsonFields value={form as unknown as Json} path="combat" onChange={(v) => setForm(v as unknown as CombatBalance)} />
        </div>
      </PickerContext.Provider>
      <div className="flex gap-2">
        <button className="system-button" disabled={save.isPending}>{t('common.save')}</button>
        <button type="button" className="system-button-ghost" onClick={() => factory.mutate()}>{t('admin.balanceDefaults')}</button>
      </div>
    </form>
  )
}

/** Admin → Users → Combat: rank, class, title and skills of one hunter, with an audited correction form. */
export function AdminUserCombatPanel({ userId, userName, onClose }: { userId: string; userName: string; onClose: () => void }) {
  const { t, i18n } = useTranslation()
  const qc = useQueryClient()
  const key = ['admin', 'combat', 'user', userId]
  const q = useQuery({ queryKey: key, queryFn: () => adminCombatApi.user(userId) })
  const classes = useContentOptions('class')
  const titles = useContentOptions('title')
  const [edit, setEdit] = useState({ rank: '', classKey: '', title: '', clearClass: false, clearTitle: false, resetSkills: false, reason: '' })
  const save = useMutation({
    mutationFn: () => adminCombatApi.update(userId, {
      rank: edit.rank || null, classKey: edit.classKey || null, title: edit.title || null, clearClass: edit.clearClass, clearTitle: edit.clearTitle,
      resetSkills: edit.resetSkills, reason: edit.reason,
    }),
    onSuccess: (d) => { qc.setQueryData(key, d); notify({ variant: 'success', title: t('common.saved') }); setEdit({ rank: '', classKey: '', title: '', clearClass: false, clearTitle: false, resetSkills: false, reason: '' }) },
  })
  const d = q.data
  return (
    <SystemWindow modal title={`${t('admin.usersTable.combat')}: ${userName}`} onClose={onClose} className="max-w-2xl!"
      actions={<button type="button" className="system-button-ghost" onClick={onClose}>{t('common.close')}</button>}>
      <ErrorText error={q.error ?? save.error} />
      {d && (
        <div className="max-h-[65vh] space-y-3 overflow-y-auto pr-1 text-sm">
          <p>{t('combat.rankLabel', { rank: d.rank })} · {t('combat.tabs.class')}: {d.classKey ?? '—'} · {t('combat.tabs.titles')}: {d.title ?? '—'}</p>
          <p className="text-xs text-slate-300">{t('admin.combat.record', { wins: d.wins, losses: d.losses, codex: d.codexFound, points: d.skillPoints })}</p>
          <p className="text-xs text-slate-400">{Object.entries(d.skills).map(([k, v]) => `${k} ${v}`).join(' · ') || '—'}</p>
          <ul className="text-xs">
            {d.battles.slice(0, 8).map((b) => <li key={b.id}><Glyph e={b.icon} /> {loc(b.name, i18n.language)} · <span className={b.won ? 'text-emerald-300' : 'text-red-300'}>{b.won ? t('combat.victory') : t('combat.defeat')}</span> · {new Date(b.createdAt).toLocaleString(i18n.language)}</li>)}
          </ul>
          <form className="grid gap-2 sm:grid-cols-3" onSubmit={(e) => { e.preventDefault(); save.mutate() }}>
            <label className="text-xs">{t('admin.combat.rank')}
              <select className="system-input" value={edit.rank} onChange={(e) => setEdit({ ...edit, rank: e.target.value })}><option value="">—</option>{RANKS.map((r) => <option key={r}>{r}</option>)}</select>
            </label>
            <label className="text-xs">{t('combat.tabs.class')}
              <select className="system-input" value={edit.classKey} onChange={(e) => setEdit({ ...edit, classKey: e.target.value })}><option value="">—</option>{classes.map((o) => <option key={o.id} value={o.id}>{o.label}</option>)}</select>
            </label>
            <label className="text-xs">{t('combat.tabs.titles')}
              <select className="system-input" value={edit.title} onChange={(e) => setEdit({ ...edit, title: e.target.value })}><option value="">—</option>{titles.map((o) => <option key={o.id} value={o.id}>{o.label}</option>)}</select>
            </label>
            {(['clearClass', 'clearTitle', 'resetSkills'] as const).map((k) => (
              <label key={k} className="flex items-center gap-2 text-xs"><input type="checkbox" checked={edit[k]} onChange={(e) => setEdit({ ...edit, [k]: e.target.checked })} />{t(`admin.combat.${k}`)}</label>
            ))}
            <label className="text-xs sm:col-span-3">{t('admin.economy.reason')}<input className="system-input" value={edit.reason} onChange={(e) => setEdit({ ...edit, reason: e.target.value })} /></label>
            <button className="system-button sm:col-span-3" disabled={save.isPending}>{t('common.save')}</button>
          </form>
        </div>
      )}
    </SystemWindow>
  )
}
