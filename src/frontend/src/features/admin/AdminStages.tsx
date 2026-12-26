import { Glyph } from '../../system-ui/Glyph'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../../lib/api'
import { notify } from '../../system-ui/notificationStore'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { RouteSvg, type RouteInfo } from '../advanced/AdvancedTraining'
import { adminCompetitionApi, type League } from '../competition/competitionApi'
import { loc } from '../training/types'
import { SettingsEditor } from './SettingsEditor'
import { Empty, ErrorText, PageTitle, tableClass } from './shared'

const fmt = (iso: string | null | undefined, lang: string) => (iso ? new Date(iso).toLocaleString(lang) : '—')

// ================================================================================================ Stage 10 — competition

export function AdminCompetition() {
  const { t, i18n } = useTranslation()
  const qc = useQueryClient()
  const dash = useQuery({ queryKey: ['admin-competition', 'dashboard'], queryFn: adminCompetitionApi.dashboard })
  const [q, setQ] = useState('')
  const guilds = useQuery({ queryKey: ['admin-competition', 'guilds', q], queryFn: () => adminCompetitionApi.guilds(q) })
  const leagues = useQuery({ queryKey: ['admin-competition', 'leagues'], queryFn: adminCompetitionApi.leagues })
  const bosses = useQuery({ queryKey: ['admin-competition', 'bosses'], queryFn: adminCompetitionApi.worldBosses })
  const refresh = () => qc.invalidateQueries({ queryKey: ['admin-competition'] })
  const run = useMutation({ mutationFn: (f: () => Promise<unknown>) => f(), onSuccess: () => { void refresh(); notify({ variant: 'success', title: t('common.saved') }) } })
  const [league, setLeague] = useState<{ id: string | null; kind: 'School' | 'City'; name: string; cityId: string | null; isActive: boolean }>({ id: null, kind: 'City', name: '', cityId: null, isActive: true })
  const [boss, setBoss] = useState({ tr: '', en: '', icon: '🐉', maxHp: 1_000_000, startsAt: '', endsAt: '', damagePerXp: '' })
  const [pvpUser, setPvpUser] = useState('')
  const [pvpRating, setPvpRating] = useState(1000)
  const pvp = useQuery({ queryKey: ['admin-competition', 'pvp', pvpUser], queryFn: () => adminCompetitionApi.pvp(pvpUser), enabled: /^[0-9a-f-]{36}$/i.test(pvpUser) })
  const d = dash.data
  const cities = (leagues.data ?? []).filter((l) => l.kind === 'City')
  return (
    <div className="flex flex-col gap-4">
      <PageTitle>{t('admin.stages.competition')}</PageTitle>
      <ErrorText error={dash.error ?? run.error} />
      {d && (
        <div className="grid grid-cols-2 gap-2 sm:grid-cols-5">
          {(['guilds', 'guildMembers', 'activeRaids', 'raidsWon', 'pvpPlayers', 'pvpMatchesToday', 'activeChallenges', 'pendingTags', 'partnerBonusesWeek'] as const).map((k) => (
            <div key={k} className="system-card text-center"><p className="text-xl font-bold">{d[k]}</p><p className="text-xs text-slate-400">{t(`admin.stages.dash.${k}`)}</p></div>
          ))}
        </div>
      )}

      <SystemWindow title={t('admin.stages.guilds')}>
        <input className="system-input mb-2" placeholder={t('common.search')} value={q} onChange={(e) => setQ(e.target.value)} />
        {(guilds.data?.length ?? 0) === 0 ? <Empty /> : (
          <table className={tableClass}>
            <thead><tr><th>{t('compete.guild.name')}</th><th>{t('compete.guild.level', { level: '' })}</th><th>{t('admin.stages.members')}</th><th /></tr></thead>
            <tbody>{guilds.data!.map((g) => (
              <tr key={g.guild.id}>
                <td><Glyph e={g.guild.icon} /> [{g.guild.tag}] {g.guild.name}<span className="block text-xs text-slate-500">{g.guild.leaderName} · {fmt(g.createdAt, i18n.language)}</span></td>
                <td>{g.guild.level}</td><td>{g.guild.members}/{g.guild.memberLimit}{g.raidRunning && <> <Glyph e="⚔" /></>}</td>
                <td className="whitespace-nowrap">
                  <button type="button" className="system-button-ghost mr-1 px-2 py-1 text-xs" onClick={() => {
                    const name = window.prompt(t('compete.guild.name'), g.guild.name)
                    if (name) run.mutate(() => adminCompetitionApi.updateGuild(g.guild.id, { name, tag: g.guild.tag, description: g.guild.description, icon: g.guild.icon }))
                  }}>{t('admin.edit')}</button>
                  <button type="button" className="system-button-ghost px-2 py-1 text-xs text-red-300"
                    onClick={() => window.confirm(t('compete.guild.confirmDisband')) && run.mutate(() => adminCompetitionApi.disbandGuild(g.guild.id))}>{t('compete.guild.disband')}</button>
                </td>
              </tr>
            ))}</tbody>
          </table>
        )}
      </SystemWindow>

      <SystemWindow title={t('compete.leagues.title')}>
        <form className="mb-3 flex flex-wrap items-end gap-2 text-sm" onSubmit={(e) => {
          e.preventDefault()
          run.mutate(() => adminCompetitionApi.saveLeague(league.id, league).then(() => setLeague({ id: null, kind: 'City', name: '', cityId: null, isActive: true })))
        }}>
          <select className="system-input w-auto" value={league.kind} onChange={(e) => setLeague({ ...league, kind: e.target.value as League['kind'] })} aria-label={t('admin.stages.kind')}>
            <option value="City">{t('compete.leagues.city')}</option><option value="School">{t('compete.leagues.school')}</option>
          </select>
          <input className="system-input w-56" required maxLength={80} placeholder={t('compete.guild.name')} value={league.name} onChange={(e) => setLeague({ ...league, name: e.target.value })} />
          {league.kind === 'School' && (
            <select className="system-input w-auto" value={league.cityId ?? ''} onChange={(e) => setLeague({ ...league, cityId: e.target.value || null })} aria-label={t('compete.leagues.city')}>
              <option value="">—</option>{cities.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
            </select>
          )}
          <label className="flex items-center gap-1"><input type="checkbox" checked={league.isActive} onChange={(e) => setLeague({ ...league, isActive: e.target.checked })} />{t('admin.stages.active')}</label>
          <button type="submit" className="system-button">{league.id ? t('common.save') : t('common.create')}</button>
        </form>
        <ul className="text-sm">{(leagues.data ?? []).map((l) => (
          <li key={l.id} className="flex gap-2 border-t border-slate-700/50 py-1">
            <span className="flex-1"><Glyph e={l.kind === 'City' ? '🏙' : '🏫'} /> {l.name} {!l.isActive && <span className="text-xs text-slate-500">({t('admin.stages.inactive')})</span>}</span>
            <button type="button" className="text-xs text-sky-300" onClick={() => setLeague({ id: l.id, kind: l.kind, name: l.name, cityId: l.cityId, isActive: l.isActive })}>{t('admin.edit')}</button>
          </li>
        ))}</ul>
      </SystemWindow>

      <SystemWindow title={t('admin.stages.worldBoss')}>
        <form className="mb-3 grid gap-2 text-sm sm:grid-cols-3" onSubmit={(e) => {
          e.preventDefault()
          run.mutate(() => adminCompetitionApi.createWorldBoss({
            name: { tr: boss.tr, en: boss.en || null }, description: null, icon: boss.icon || null, maxHp: boss.maxHp,
            startsAt: boss.startsAt ? new Date(boss.startsAt).toISOString() : null, endsAt: new Date(boss.endsAt).toISOString(),
            damagePerXp: boss.damagePerXp ? Number(boss.damagePerXp) : null,
          }))
        }}>
          <input className="system-input" required placeholder={`${t('compete.guild.name')} (TR)`} value={boss.tr} onChange={(e) => setBoss({ ...boss, tr: e.target.value })} />
          <input className="system-input" placeholder={`${t('compete.guild.name')} (EN)`} value={boss.en} onChange={(e) => setBoss({ ...boss, en: e.target.value })} />
          <input className="system-input" maxLength={8} value={boss.icon} onChange={(e) => setBoss({ ...boss, icon: e.target.value })} aria-label={t('compete.guild.icon')} />
          <label className="flex flex-col gap-1">HP<input type="number" min={1} className="system-input" value={boss.maxHp} onChange={(e) => setBoss({ ...boss, maxHp: Number(e.target.value) })} /></label>
          <label className="flex flex-col gap-1">{t('admin.stages.starts')}<input type="datetime-local" className="system-input" value={boss.startsAt} onChange={(e) => setBoss({ ...boss, startsAt: e.target.value })} /></label>
          <label className="flex flex-col gap-1">{t('admin.stages.ends')}<input type="datetime-local" required className="system-input" value={boss.endsAt} onChange={(e) => setBoss({ ...boss, endsAt: e.target.value })} /></label>
          <label className="flex flex-col gap-1">{t('admin.stages.damagePerXp')}<input inputMode="decimal" className="system-input" value={boss.damagePerXp} onChange={(e) => setBoss({ ...boss, damagePerXp: e.target.value })} /></label>
          <button type="submit" className="system-button sm:col-span-2 sm:self-end">{t('common.create')}</button>
        </form>
        <ul className="text-sm">{(bosses.data ?? []).map((b) => (
          <li key={b.id} className="flex flex-wrap gap-2 border-t border-slate-700/50 py-1">
            <span className="flex-1"><Glyph e={b.icon} /> {loc(b.name, i18n.language)} · {Math.round(b.hp).toLocaleString(i18n.language)}/{Math.round(b.maxHp).toLocaleString(i18n.language)} · {b.status} · {fmt(b.startsAt, i18n.language)} → {fmt(b.endsAt, i18n.language)} · {b.participants}</span>
            {b.status === 'Active' && <button type="button" className="text-xs text-red-300" onClick={() => run.mutate(() => adminCompetitionApi.cancelWorldBoss(b.id))}>{t('admin.ops.cancel')}</button>}
          </li>
        ))}</ul>
      </SystemWindow>

      <SystemWindow title={t('admin.stages.pvp')}>
        <div className="flex flex-wrap items-end gap-2 text-sm">
          <input className="system-input w-80 font-mono text-xs" placeholder={t('admin.stages.userId')} value={pvpUser} onChange={(e) => setPvpUser(e.target.value.trim())} />
          {pvp.data && <span>{pvp.data.userName}: {pvp.data.rating} ({pvp.data.wins}/{pvp.data.losses}/{pvp.data.draws}) {pvp.data.tier}</span>}
          <input type="number" className="system-input w-28" value={pvpRating} onChange={(e) => setPvpRating(Number(e.target.value))} aria-label="Rating" />
          <button type="button" className="system-button" disabled={!pvp.data} onClick={() => run.mutate(() => adminCompetitionApi.setPvp(pvpUser, pvpRating))}>{t('common.save')}</button>
        </div>
        <ErrorText error={pvp.error} />
      </SystemWindow>

      <SystemWindow title={t('admin.stages.settings')}>
        <SettingsEditor queryKey="competition" load={adminCompetitionApi.settings} defaults={adminCompetitionApi.defaults} save={adminCompetitionApi.save}
          help={t('admin.stages.competitionHelp')} />
      </SystemWindow>
    </div>
  )
}

// ================================================================================================ Stage 11 — advanced training

export function AdminAdvancedTraining() {
  const { t } = useTranslation()
  const [workoutId, setWorkoutId] = useState('')
  const route = useMutation({ mutationFn: (id: string) => api<RouteInfo>(`/api/admin/reviews/${id}/route`) })
  return (
    <div className="flex flex-col gap-4">
      <PageTitle>{t('admin.stages.advanced')}</PageTitle>
      <SystemWindow title={t('admin.stages.routeCheck')}>
        <form className="flex gap-2" onSubmit={(e) => { e.preventDefault(); route.mutate(workoutId.trim()) }}>
          <input className="system-input flex-1 font-mono text-xs" placeholder={t('admin.stages.workoutId')} value={workoutId} onChange={(e) => setWorkoutId(e.target.value)} />
          <button type="submit" className="system-button">{t('common.search')}</button>
        </form>
        <p className="mt-1 text-xs text-slate-400">{t('admin.stages.routeHelp')}</p>
        <ErrorText error={route.error} />
        {route.data && (
          <div className="mt-2 text-sm">
            <RouteSvg points={route.data.points} height={220} />
            <p>{(route.data.distanceMeters / 1000).toFixed(2)} km · {Math.round(route.data.movingSeconds / 60)} min · max {route.data.maxSpeedKmh.toFixed(1)} km/h · ↑{Math.round(route.data.elevationGainMeters)} m · {route.data.points.length} pts</p>
          </div>
        )}
      </SystemWindow>
      <SystemWindow title={t('admin.stages.settings')}>
        <SettingsEditor queryKey="advanced-training" load={() => api<Record<string, unknown>>('/api/admin/settings/advanced-training')}
          defaults={() => api<Record<string, unknown>>('/api/admin/settings/advanced-training/defaults')}
          save={(v) => api<Record<string, unknown>>('/api/admin/settings/advanced-training', { method: 'PUT', body: v })} help={t('admin.stages.advancedHelp')} />
      </SystemWindow>
    </div>
  )
}

// ================================================================================================ Stage 12 — seasons and events

type Row = Record<string, unknown> & { id: string; key: string }

function JsonListEditor({ title, list, onSave, onDelete, template, label }: {
  title: string; list: Row[]; onSave: (id: string | null, body: unknown) => Promise<unknown>; onDelete: (id: string) => Promise<unknown>
  template: unknown; label: (r: Row) => string
}) {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const [editing, setEditing] = useState<{ id: string | null; text: string } | null>(null)
  const [parseError, setParseError] = useState<string | null>(null)
  const save = useMutation({
    mutationFn: () => onSave(editing!.id, JSON.parse(editing!.text)),
    onSuccess: () => { setEditing(null); void qc.invalidateQueries({ queryKey: ['admin-seasons'] }); notify({ variant: 'success', title: t('common.saved') }) },
  })
  const remove = useMutation({ mutationFn: onDelete, onSuccess: () => void qc.invalidateQueries({ queryKey: ['admin-seasons'] }) })
  const strip = (r: Row) => {
    const copy: Record<string, unknown> = { ...r }
    for (const k of ['id', 'createdAt', 'updatedAt', 'announcedAt']) delete copy[k]
    return copy
  }
  return (
    <SystemWindow title={title}>
      <ul className="mb-2 text-sm">{list.map((r) => (
        <li key={r.id} className="flex gap-2 border-t border-slate-700/50 py-1">
          <span className="flex-1">{label(r)}</span>
          <button type="button" className="text-xs text-sky-300" onClick={() => setEditing({ id: r.id, text: JSON.stringify(strip(r), null, 2) })}>{t('admin.edit')}</button>
          <button type="button" className="text-xs text-red-300" onClick={() => window.confirm(t('admin.stages.confirmDelete')) && remove.mutate(r.id)}>{t('common.delete')}</button>
        </li>
      ))}</ul>
      {list.length === 0 && <Empty />}
      {!editing && <button type="button" className="system-button" onClick={() => setEditing({ id: null, text: JSON.stringify(template, null, 2) })}>{t('common.create')}</button>}
      {editing && (
        <div className="flex flex-col gap-2">
          <textarea className="system-input h-96 font-mono text-xs" spellCheck={false} value={editing.text} onChange={(e) => setEditing({ ...editing, text: e.target.value })} />
          {parseError && <p role="alert" className="text-sm text-red-300">{parseError}</p>}
          <ErrorText error={save.error ?? remove.error} />
          <div className="flex gap-2">
            <button type="button" className="system-button" disabled={save.isPending} onClick={() => {
              try { JSON.parse(editing.text); setParseError(null); save.mutate() } catch (e) { setParseError((e as Error).message) }
            }}>{t('common.save')}</button>
            <button type="button" className="system-button-ghost" onClick={() => setEditing(null)}>{t('common.cancel')}</button>
          </div>
        </div>
      )}
    </SystemWindow>
  )
}

export function AdminSeasons() {
  const { t, i18n } = useTranslation()
  const seasons = useQuery({ queryKey: ['admin-seasons', 'list'], queryFn: () => api<Row[]>('/api/admin/seasons') })
  const events = useQuery({ queryKey: ['admin-seasons', 'events'], queryFn: () => api<Row[]>('/api/admin/seasons/events') })
  const now = new Date()
  const in30 = new Date(now.getTime() + 30 * 86_400_000)
  const name = (r: Row) => loc(r.name as { tr: string; en: string | null }, i18n.language)
  return (
    <div className="flex flex-col gap-4">
      <PageTitle>{t('admin.stages.seasons')}</PageTitle>
      <ErrorText error={seasons.error ?? events.error} />
      <JsonListEditor title={t('admin.stages.seasonList')} list={seasons.data ?? []}
        label={(r) => `${r.icon as string} ${name(r)} · ${fmt(r.startsAt as string, i18n.language)} → ${fmt(r.endsAt as string, i18n.language)}`}
        template={{ key: 'season-2', name: { tr: 'Yeni sezon', en: 'New season' }, description: { tr: '', en: null }, icon: '🌟', color: '#38bdf8',
          startsAt: now.toISOString(), endsAt: in30.toISOString(), xpPerTier: 1000, tiers: [{ tier: 1, reward: { gold: 100 } }], repeatReward: { gold: 150 } }}
        onSave={(id, body) => api(id ? `/api/admin/seasons/${id}` : '/api/admin/seasons', { method: id ? 'PUT' : 'POST', body })}
        onDelete={(id) => api(`/api/admin/seasons/${id}`, { method: 'DELETE' })} />
      <JsonListEditor title={t('admin.stages.eventList')} list={events.data ?? []}
        label={(r) => `${r.icon as string} ${name(r)} · ×${r.xpMultiplier as number} · ${fmt(r.startsAt as string, i18n.language)} → ${fmt(r.endsAt as string, i18n.language)}`}
        template={{ key: 'event-1', seasonId: null, name: { tr: 'Yeni etkinlik', en: 'New event' }, description: { tr: '', en: null }, icon: '🎉', color: '#f59e0b',
          startsAt: now.toISOString(), endsAt: new Date(now.getTime() + 7 * 86_400_000).toISOString(), xpMultiplier: 1.1,
          quests: [{ key: 'q1', name: { tr: '5 antrenman', en: '5 workouts' }, icon: '🎯', metric: 'Workouts', target: 5, reward: { xp: 100, gold: 100 } }] }}
        onSave={(id, body) => api(id ? `/api/admin/seasons/events/${id}` : '/api/admin/seasons/events', { method: id ? 'PUT' : 'POST', body })}
        onDelete={(id) => api(`/api/admin/seasons/events/${id}`, { method: 'DELETE' })} />
      <SystemWindow title={t('admin.stages.settings')}>
        <SettingsEditor queryKey="seasons" load={() => api<Record<string, unknown>>('/api/admin/seasons/settings')}
          defaults={() => api<Record<string, unknown>>('/api/admin/seasons/settings/defaults')}
          save={(v) => api<Record<string, unknown>>('/api/admin/seasons/settings', { method: 'PUT', body: v })} help={t('admin.stages.seasonsHelp')} />
      </SystemWindow>
    </div>
  )
}
