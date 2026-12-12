import { Glyph } from '../../system-ui/Glyph'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { NavLink } from 'react-router-dom'
import { EmptyState, SkeletonList } from '../../system-ui/states'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { notify } from '../../system-ui/notificationStore'
import { ErrorText } from '../admin/shared'
import { useAuthStore } from '../auth/authStore'
import { BattlePlayer, RewardLine } from '../combat/components'
import type { Battle } from '../combat/types'
import { UserRow } from '../social/components'
import { useFriends } from '../social/hooks'
import { loc } from '../training/types'
import {
  competitionApi, type BoardCategory, type BoardPeriod, type BoardScope, type Challenge, type ChallengeMetric, type GuildDetail, type GuildRole,
  type GuildSummary, type MyGuild, type SaveGuild, type WorldBoss,
} from './competitionApi'

const card = 'system-card'
const h2 = 'mb-2 text-sm font-semibold tracking-widest text-sky-300 uppercase'
const fmt = (n: number, lang: string) => Math.round(n).toLocaleString(lang)

/** Tab strip shared by the competition pages (D2–D7, J7). */
export function CompeteTabs() {
  const { t } = useTranslation()
  const tabs = [['/guild', 'compete.tabs.guild'], ['/leaderboards', 'compete.tabs.boards'], ['/pvp', 'compete.tabs.pvp'], ['/challenges', 'compete.tabs.challenges']]
  return (
    <nav className="mb-4 flex gap-1 overflow-x-auto" aria-label={t('compete.title')}>
      {tabs.map(([to, key]) => (
        <NavLink key={to} to={to} className={({ isActive }) => `px-3 py-1.5 text-sm whitespace-nowrap tracking-wider uppercase ${isActive ? 'border-b-2 border-sky-400 text-sky-200' : 'text-slate-400 hover:text-sky-200'}`}>
          {t(key)}
        </NavLink>
      ))}
    </nav>
  )
}

function HpBar({ hp, max, label }: { hp: number; max: number; label: string }) {
  const pct = max > 0 ? Math.max(0, Math.min(100, (hp / max) * 100)) : 0
  return (
    <div role="meter" aria-label={label} aria-valuemin={0} aria-valuemax={max} aria-valuenow={Math.round(hp)} className="h-3 w-full rounded-sm bg-slate-800">
      <div className="h-3 rounded-sm bg-gradient-to-r from-red-600 to-orange-400 transition-all" style={{ width: `${pct}%` }} />
    </div>
  )
}

// ================================================================================================ guild (D2, L4, D5)

const emptyGuild: SaveGuild = { name: '', tag: '', description: null, icon: '🛡️', joinPolicy: 'Open', minLevel: 1 }

function GuildForm({ initial, onSave, busy, error, submit }: { initial: SaveGuild; onSave: (g: SaveGuild) => void; busy: boolean; error: unknown; submit: string }) {
  const { t } = useTranslation()
  const [f, setF] = useState(initial)
  return (
    <form className="grid gap-2 text-sm sm:grid-cols-2" onSubmit={(e) => { e.preventDefault(); onSave(f) }}>
      <label className="flex flex-col gap-1">{t('compete.guild.name')}<input className="system-input" required minLength={3} maxLength={24} value={f.name} onChange={(e) => setF({ ...f, name: e.target.value })} /></label>
      <label className="flex flex-col gap-1">{t('compete.guild.tag')}<input className="system-input uppercase" required minLength={2} maxLength={5} value={f.tag} onChange={(e) => setF({ ...f, tag: e.target.value.toUpperCase() })} /></label>
      <label className="flex flex-col gap-1">{t('compete.guild.icon')}<input className="system-input" maxLength={8} value={f.icon ?? ''} onChange={(e) => setF({ ...f, icon: e.target.value || null })} /></label>
      <label className="flex flex-col gap-1">{t('compete.guild.policy')}
        <select className="system-input" value={f.joinPolicy} onChange={(e) => setF({ ...f, joinPolicy: e.target.value as SaveGuild['joinPolicy'] })}>
          <option value="Open">{t('compete.guild.open')}</option><option value="Request">{t('compete.guild.request')}</option>
        </select></label>
      <label className="flex flex-col gap-1">{t('compete.guild.minLevel')}<input type="number" min={1} className="system-input" value={f.minLevel} onChange={(e) => setF({ ...f, minLevel: Number(e.target.value) })} /></label>
      <label className="flex flex-col gap-1 sm:col-span-2">{t('compete.guild.description')}
        <textarea className="system-input min-h-16" maxLength={300} value={f.description ?? ''} onChange={(e) => setF({ ...f, description: e.target.value || null })} /></label>
      <div className="sm:col-span-2"><ErrorText error={error} /></div>
      <button type="submit" className="system-button sm:col-span-2" disabled={busy}>{submit}</button>
    </form>
  )
}

export function GuildPage() {
  const qc = useQueryClient()
  const mine = useQuery({ queryKey: ['guild', 'mine'], queryFn: competitionApi.myGuild })
  const set = () => qc.invalidateQueries({ queryKey: ['guild'] })
  if (mine.isLoading) return <div className="mx-auto max-w-3xl"><CompeteTabs /><SkeletonList rows={4} /></div>
  const m = mine.data
  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-4">
      <CompeteTabs />
      <ErrorText error={mine.error} />
      {m?.guild ? <GuildView detail={m.guild} onChange={set} /> : m && <NoGuild mine={m} onChange={set} />}
    </div>
  )
}

function NoGuild({ mine, onChange }: { mine: MyGuild; onChange: () => void }) {
  const { t, i18n } = useTranslation()
  const [q, setQ] = useState('')
  const [creating, setCreating] = useState(false)
  const search = useQuery({ queryKey: ['guild', 'search', q], queryFn: () => competitionApi.searchGuilds(q) })
  const join = useMutation({ mutationFn: competitionApi.join, onSuccess: onChange })
  const cancel = useMutation({ mutationFn: competitionApi.cancelRequest, onSuccess: onChange })
  const create = useMutation({ mutationFn: competitionApi.createGuild, onSuccess: () => { setCreating(false); onChange() } })
  const canCreate = mine.myLevel >= mine.minLevelToCreate && mine.myGold >= mine.createCostGold
  return (
    <>
      <section className={card}>
        <h2 className={h2}>{t('compete.guild.none')}</h2>
        <p className="text-sm text-slate-300">{t('compete.guild.noneHelp')}</p>
        {mine.canJoinAt && new Date(mine.canJoinAt) > new Date() && (
          <p className="mt-1 text-xs text-amber-300">{t('compete.guild.cooldown', { date: new Date(mine.canJoinAt).toLocaleString(i18n.language) })}</p>
        )}
        <div className="mt-3">
          {creating
            ? <GuildForm initial={emptyGuild} onSave={(g) => create.mutate(g)} busy={create.isPending} error={create.error} submit={t('compete.guild.found', { gold: mine.createCostGold })} />
            : <button type="button" className="system-button" disabled={!canCreate} onClick={() => setCreating(true)}
              title={canCreate ? undefined : t('compete.guild.foundNeeds', { level: mine.minLevelToCreate, gold: mine.createCostGold })}>
              {t('compete.guild.create')}</button>}
          {!canCreate && !creating && <p className="mt-1 text-xs text-slate-400">{t('compete.guild.foundNeeds', { level: mine.minLevelToCreate, gold: mine.createCostGold })}</p>}
        </div>
      </section>
      <section className={card}>
        <h2 className={h2}>{t('compete.guild.find')}</h2>
        <input className="system-input mb-2" placeholder={t('compete.guild.search')} value={q} onChange={(e) => setQ(e.target.value)} />
        <ErrorText error={join.error ?? cancel.error} />
        <ul className="flex flex-col gap-2">
          {(search.data ?? []).map((gs: GuildSummary) => {
            const pending = mine.pendingRequestGuildIds.includes(gs.id)
            return (
              <li key={gs.id} className="flex items-center gap-3 rounded-sm border border-slate-700 p-2 text-sm">
                <span className="text-2xl" aria-hidden><Glyph e={gs.icon} /></span>
                <div className="min-w-0 flex-1">
                  <p className="font-semibold">[{gs.tag}] {gs.name}</p>
                  <p className="text-xs text-slate-400">{t('compete.guild.summary', { level: gs.level, members: gs.members, limit: gs.memberLimit, min: gs.minLevel })}</p>
                </div>
                {pending
                  ? <button type="button" className="system-button-ghost px-2 py-1 text-xs" onClick={() => cancel.mutate(gs.id)}>{t('compete.guild.cancelRequest')}</button>
                  : <button type="button" className="system-button px-2 py-1 text-xs" disabled={gs.members >= gs.memberLimit} onClick={() => join.mutate(gs.id)}>
                    {gs.joinPolicy === 'Open' ? t('compete.guild.join') : t('compete.guild.ask')}</button>}
              </li>
            )
          })}
        </ul>
      </section>
    </>
  )
}

function GuildView({ detail, onChange }: { detail: GuildDetail; onChange: () => void }) {
  const { t, i18n } = useTranslation()
  const me = useAuthStore((s) => s.user)
  const [editing, setEditing] = useState(false)
  const g = detail.guild
  const id = g.id
  const isLeader = detail.myRole === 'Leader'
  const canManage = detail.myRole === 'Leader' || detail.myRole === 'Officer'
  const run = useMutation({ mutationFn: (f: () => Promise<unknown>) => f(), onSuccess: onChange })
  const leave = () => window.confirm(t('compete.guild.confirmLeave')) && run.mutate(competitionApi.leave)
  const pct = detail.xpForNext > 0 ? Math.min(100, (detail.xpIntoLevel / detail.xpForNext) * 100) : 100
  return (
    <>
      <SystemWindow title={`[${g.tag}] ${g.name}`}>
        <div className="flex flex-col gap-2 text-sm">
          <p className="text-3xl" aria-hidden><Glyph e={g.icon} /></p>
          {g.description && <p className="text-slate-300">{g.description}</p>}
          <p>{t('compete.guild.level', { level: g.level })} · {t('compete.guild.members', { members: g.members, limit: g.memberLimit })} · {fmt(g.totalXp, i18n.language)} XP</p>
          <div className="h-2 rounded-sm bg-slate-800"><div className="h-2 rounded-sm bg-sky-400" style={{ width: `${pct}%` }} /></div>
          <div className="flex flex-wrap gap-2">
            {isLeader && <button type="button" className="system-button-ghost px-2 py-1 text-xs" onClick={() => setEditing(!editing)}>{t('admin.edit')}</button>}
            <button type="button" className="system-button-ghost px-2 py-1 text-xs" onClick={leave}>{t('compete.guild.leave')}</button>
            {isLeader && <button type="button" className="system-button-ghost px-2 py-1 text-xs text-red-300"
              onClick={() => window.confirm(t('compete.guild.confirmDisband')) && run.mutate(() => competitionApi.disband(id))}>{t('compete.guild.disband')}</button>}
          </div>
          {editing && <GuildForm initial={{ name: g.name, tag: g.tag, description: g.description, icon: g.icon, joinPolicy: g.joinPolicy, minLevel: g.minLevel }}
            onSave={(f) => run.mutate(() => competitionApi.updateGuild(id, f).then(() => setEditing(false)))} busy={run.isPending} error={run.error} submit={t('common.save')} />}
          <ErrorText error={run.error} />
        </div>
      </SystemWindow>

      {detail.raid ? <RaidCard detail={detail} /> : (
        <section className={card}>
          <h2 className={h2}>{t('compete.raid.title')}</h2>
          {detail.nextRaidAt && new Date(detail.nextRaidAt) > new Date()
            ? <p className="text-sm text-slate-400">{t('compete.raid.next', { date: new Date(detail.nextRaidAt).toLocaleString(i18n.language) })}</p>
            : canManage ? (
              <ul className="flex flex-col gap-2 text-sm">
                {detail.raidBosses.map((b) => (
                  <li key={b.key} className="flex items-center gap-2 rounded-sm border border-slate-700 p-2">
                    <span className="text-2xl" aria-hidden><Glyph e={b.icon} /></span>
                    <div className="flex-1"><p className="font-semibold">{loc(b.name, i18n.language)}</p>
                      <p className="text-xs text-slate-400">{t('compete.raid.option', { hp: fmt(b.hp, i18n.language), hours: b.durationHours, level: b.minGuildLevel })}</p>
                      <RewardLine reward={b.reward} /></div>
                    <button type="button" className="system-button px-2 py-1 text-xs" disabled={!b.unlocked || run.isPending}
                      onClick={() => run.mutate(() => competitionApi.startRaid(id, b.key))}>{t('compete.raid.start')}</button>
                  </li>
                ))}
              </ul>
            ) : <p className="text-sm text-slate-400">{t('compete.raid.officersStart')}</p>}
        </section>
      )}

      <section className={card}>
        <h2 className={h2}>{t('compete.guild.quests', { week: detail.week })}</h2>
        <ul className="flex flex-col gap-2 text-sm">
          {detail.quests.map((q) => (
            <li key={q.key}>
              <p><Glyph e={q.icon} /> {loc(q.name, i18n.language)} — {fmt(q.progress, i18n.language)} / {fmt(q.target, i18n.language)} {q.completed && '✓'}</p>
              <div className="h-1.5 rounded-sm bg-slate-800"><div className="h-1.5 rounded-sm bg-emerald-400" style={{ width: `${Math.min(100, (q.progress / Math.max(1, q.target)) * 100)}%` }} /></div>
              <RewardLine reward={q.reward} />
            </li>
          ))}
        </ul>
      </section>

      {canManage && detail.requests.length > 0 && (
        <section className={card}>
          <h2 className={h2}>{t('compete.guild.requests')}</h2>
          <div className="flex flex-col gap-2">
            {detail.requests.map((r) => (
              <UserRow key={r.id} user={r.user}>
                <button type="button" className="system-button px-2 py-1 text-xs" onClick={() => run.mutate(() => competitionApi.decide(id, r.id, true))}>{t('compete.accept')}</button>
                <button type="button" className="system-button-ghost px-2 py-1 text-xs" onClick={() => run.mutate(() => competitionApi.decide(id, r.id, false))}>{t('compete.decline')}</button>
              </UserRow>
            ))}
          </div>
        </section>
      )}

      <section className={card}>
        <h2 className={h2}>{t('compete.guild.memberList')}</h2>
        <div className="flex flex-col gap-2">
          {detail.members.map((m) => (
            <UserRow key={m.user.id} user={m.user} sub={<p className="text-xs text-slate-400">{t(`compete.roles.${m.role}`)} · {t('compete.guild.weekXp', { xp: fmt(m.weekXp, i18n.language) })}</p>}>
              {isLeader && m.user.id !== me?.id && (
                <select className="system-input w-auto py-0.5 text-xs" value={m.role} aria-label={t('compete.guild.role')}
                  onChange={(e) => run.mutate(() => competitionApi.setRole(id, m.user.id, e.target.value as GuildRole))}>
                  {(['Member', 'Officer', 'Leader'] as const).map((r) => <option key={r} value={r}>{t(`compete.roles.${r}`)}</option>)}
                </select>
              )}
              {canManage && m.user.id !== me?.id && m.role !== 'Leader' && (
                <button type="button" className="system-button-ghost px-2 py-1 text-xs text-red-300"
                  onClick={() => window.confirm(t('compete.guild.confirmKick', { name: m.user.userName })) && run.mutate(() => competitionApi.kick(id, m.user.id))}>
                  {t('compete.guild.kick')}</button>
              )}
            </UserRow>
          ))}
        </div>
      </section>

      <GuildChatBox guildId={id} />
    </>
  )
}

function RaidCard({ detail }: { detail: GuildDetail }) {
  const { t, i18n } = useTranslation()
  const r = detail.raid!
  return (
    <SystemWindow title={`${loc(r.name, i18n.language)}`} variant="danger">
      <div className="flex flex-col gap-2 text-sm">
        <HpBar hp={r.hp} max={r.maxHp} label={t('compete.raid.hp')} />
        <p>{fmt(r.hp, i18n.language)} / {fmt(r.maxHp, i18n.language)} · {t('compete.raid.ends', { date: new Date(r.endsAt).toLocaleString(i18n.language) })}</p>
        <p className="text-slate-300">{t('compete.raid.help')}</p>
        <p>{t('compete.raid.mine', { damage: fmt(r.myDamage, i18n.language) })}</p>
        <RewardLine reward={r.reward} />
        <ol className="text-xs text-slate-300">
          {r.contributors.slice(0, 10).map((c, i) => <li key={c.user.id}>{i + 1}. {c.user.userName} — {fmt(c.damage, i18n.language)} ({c.workouts})</li>)}
        </ol>
      </div>
    </SystemWindow>
  )
}

function GuildChatBox({ guildId }: { guildId: string }) {
  const { t, i18n } = useTranslation()
  const qc = useQueryClient()
  const [text, setText] = useState('')
  const chat = useQuery({ queryKey: ['guild', 'chat', guildId], queryFn: () => competitionApi.chat(guildId), refetchInterval: 15_000 })
  const send = useMutation({ mutationFn: () => competitionApi.send(guildId, text.trim()), onSuccess: () => { setText(''); void qc.invalidateQueries({ queryKey: ['guild', 'chat', guildId] }) } })
  const pin = useMutation({ mutationFn: (id: string | null) => competitionApi.pin(guildId, id), onSuccess: (c) => qc.setQueryData(['guild', 'chat', guildId], c) })
  const c = chat.data
  return (
    <section className={card}>
      <h2 className={h2}>{t('compete.guild.chat')}</h2>
      {c?.pinned && (
        <p className="mb-2 rounded-sm border border-amber-400/40 bg-amber-500/10 p-2 text-sm"><Glyph e="📌" /> <b>{c.names[c.pinned.senderId] ?? '?'}:</b> {c.pinned.text}
          {c.canPin && <button type="button" className="ml-2 text-xs text-slate-400" onClick={() => pin.mutate(null)}>{t('compete.guild.unpin')}</button>}</p>
      )}
      <ol className="flex max-h-80 flex-col-reverse gap-1 overflow-y-auto text-sm">
        {(c?.items ?? []).map((m) => (
          <li key={m.id} className="group">
            <span className="text-xs text-slate-500">{new Date(m.sentAt).toLocaleTimeString(i18n.language, { hour: '2-digit', minute: '2-digit' })} </span>
            <b className="text-sky-200">{c!.names[m.senderId] ?? '?'}:</b> {m.removed ? <i className="text-slate-500">{t('compete.guild.removed')}</i> : m.text}
            {c!.canPin && !m.removed && <button type="button" className="ml-1 hidden text-xs text-slate-400 group-hover:inline" onClick={() => pin.mutate(m.id)}><Glyph e="📌" /></button>}
          </li>
        ))}
      </ol>
      <form className="mt-2 flex gap-2" onSubmit={(e) => { e.preventDefault(); if (text.trim()) send.mutate() }}>
        <input className="system-input flex-1" maxLength={c?.maxLength ?? 1000} value={text} onChange={(e) => setText(e.target.value)} aria-label={t('compete.guild.message')} />
        <button type="submit" className="system-button px-3" disabled={send.isPending}>{t('compete.send')}</button>
      </form>
      <ErrorText error={send.error ?? pin.error ?? chat.error} />
    </section>
  )
}

// ================================================================================================ leaderboards and leagues (D3, L6) + world boss (J7)

export function WorldBossCard() {
  const { t, i18n } = useTranslation()
  const boss = useQuery({ queryKey: ['world-boss'], queryFn: competitionApi.worldBoss, refetchInterval: 30_000 })
  const b: WorldBoss | null | undefined = boss.data
  if (!b) return null
  const upcoming = new Date(b.startsAt) > new Date()
  return (
    <SystemWindow title={`${loc(b.name, i18n.language)}`} variant="danger">
      <div className="flex flex-col gap-2 text-sm">
        {b.description && <p className="text-slate-300">{loc(b.description, i18n.language)}</p>}
        {upcoming ? <p>{t('compete.boss.starts', { date: new Date(b.startsAt).toLocaleString(i18n.language) })}</p> : (
          <>
            <HpBar hp={b.hp} max={b.maxHp} label={t('compete.raid.hp')} />
            <p>{fmt(b.hp, i18n.language)} / {fmt(b.maxHp, i18n.language)} · {t('compete.boss.participants', { count: b.participants })} ·{' '}
              {t('compete.raid.ends', { date: new Date(b.endsAt).toLocaleString(i18n.language) })}</p>
            <p>{t('compete.raid.mine', { damage: fmt(b.myDamage, i18n.language) })}{b.myRank ? ` · #${b.myRank}` : ''}</p>
          </>
        )}
        <p className="text-xs text-slate-400">{t('compete.boss.help', { top: b.topCount })}</p>
        <div className="grid gap-1 text-xs sm:grid-cols-3">
          <span>{t('compete.boss.participation')}: <RewardLine reward={b.participationReward} /></span>
          <span>{t('compete.boss.top', { top: b.topCount })}: <RewardLine reward={b.topReward} /></span>
          <span>{t('compete.boss.victory')}: <RewardLine reward={b.victoryReward} /></span>
        </div>
        <ol className="text-xs text-slate-300">{b.top.slice(0, 5).map((c, i) => <li key={c.user.id}>{i + 1}. {c.user.userName} — {fmt(c.damage, i18n.language)}</li>)}</ol>
      </div>
    </SystemWindow>
  )
}

export function LeaderboardsPage() {
  const { t, i18n } = useTranslation()
  const qc = useQueryClient()
  const [category, setCategory] = useState<BoardCategory>('Xp')
  const [period, setPeriod] = useState<BoardPeriod>('Week')
  const [scope, setScope] = useState<BoardScope>('Global')
  const board = useQuery({ queryKey: ['board', category, period, scope], queryFn: () => competitionApi.board({ category, period, scope }) })
  const guilds = useQuery({ queryKey: ['board', 'guilds'], queryFn: competitionApi.guildBoard, enabled: scope === 'Guild' })
  const leagues = useQuery({ queryKey: ['leagues'], queryFn: competitionApi.leagues })
  const [school, setSchool] = useState<string>('')
  const [city, setCity] = useState<string>('')
  const saveLeagues = useMutation({
    mutationFn: () => competitionApi.setLeagues(school || leagues.data?.mine.school?.id || null, city || leagues.data?.mine.city?.id || null),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: ['leagues'] }); void qc.invalidateQueries({ queryKey: ['board'] }); notify({ variant: 'success', title: t('common.saved') }) },
  })
  const unit = (v: number) => category === 'DistanceKm' ? `${v.toFixed(1)} km` : fmt(v, i18n.language)
  const select = (label: string, value: string, set: (v: string) => void, options: readonly string[], prefix: string) => (
    <label className="flex flex-col gap-1 text-xs">{label}
      <select className="system-input w-auto" value={value} onChange={(e) => set(e.target.value)}>
        {options.map((o) => <option key={o} value={o}>{t(`${prefix}.${o}`)}</option>)}
      </select></label>
  )
  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-4">
      <CompeteTabs />
      <WorldBossCard />
      <section className={card}>
        <div className="mb-3 flex flex-wrap gap-3">
          {select(t('compete.board.category'), category, (v) => setCategory(v as BoardCategory), ['Xp', 'DistanceKm', 'PushUps', 'Pvp'], 'compete.board.categories')}
          {select(t('compete.board.period'), period, (v) => setPeriod(v as BoardPeriod), ['Week', 'Month', 'AllTime'], 'compete.board.periods')}
          {select(t('compete.board.scope'), scope, (v) => setScope(v as BoardScope), ['Global', 'Friends', 'Guild', 'School', 'City'], 'compete.board.scopes')}
        </div>
        {board.data?.leagueName && <p className="mb-2 text-xs text-slate-400">{board.data.leagueName}</p>}
        <ErrorText error={board.error} />
        {board.isLoading ? <SkeletonList rows={5} card={false} /> : (board.data?.rows.length ?? 0) === 0 ? <EmptyState icon="🏆" title={t('compete.board.empty')} /> : (
          <ol className="flex flex-col gap-1">
            {board.data!.rows.map((r) => (
              <li key={r.user.id}><UserRow user={r.user}><span className="w-10 text-right font-bold text-sky-200">#{r.rank}</span><span className="text-sm">{unit(r.value)}</span></UserRow></li>
            ))}
          </ol>
        )}
        {board.data?.me && !board.data.rows.some((r) => r.user.id === board.data!.me!.user.id) && (
          <p className="mt-2 text-sm text-sky-200">{t('compete.board.me', { rank: board.data.me.rank, value: unit(board.data.me.value), total: board.data.participants })}</p>
        )}
      </section>
      {scope === 'Guild' && (guilds.data?.length ?? 0) > 0 && (
        <section className={card}>
          <h2 className={h2}>{t('compete.board.guilds')}</h2>
          <ol className="text-sm">{guilds.data!.map((r) => <li key={r.guild.id}>#{r.rank} <Glyph e={r.guild.icon} /> [{r.guild.tag}] {r.guild.name} — {fmt(r.guild.totalXp, i18n.language)} XP</li>)}</ol>
        </section>
      )}
      <section className={card}>
        <h2 className={h2}>{t('compete.leagues.title')}</h2>
        <p className="mb-2 text-xs text-slate-400">{t('compete.leagues.help')}</p>
        {leagues.data && (
          <form className="flex flex-wrap items-end gap-2 text-sm" onSubmit={(e) => { e.preventDefault(); saveLeagues.mutate() }}>
            <label className="flex flex-col gap-1">{t('compete.leagues.city')}
              <select className="system-input w-auto" value={city || leagues.data.mine.city?.id || ''} onChange={(e) => setCity(e.target.value)}>
                <option value="">—</option>{leagues.data.cities.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
              </select></label>
            <label className="flex flex-col gap-1">{t('compete.leagues.school')}
              <select className="system-input w-auto" value={school || leagues.data.mine.school?.id || ''} onChange={(e) => setSchool(e.target.value)}>
                <option value="">—</option>{leagues.data.schools.map((s) => <option key={s.id} value={s.id}>{s.name}</option>)}
              </select></label>
            <button type="submit" className="system-button" disabled={saveLeagues.isPending}>{t('common.save')}</button>
          </form>
        )}
        <ErrorText error={saveLeagues.error ?? leagues.error} />
      </section>
    </div>
  )
}

// ================================================================================================ PvP (D4)

export function PvpPage() {
  const { t, i18n } = useTranslation()
  const qc = useQueryClient()
  const [battle, setBattle] = useState<Battle | null>(null)
  const [name, setName] = useState('')
  const pvp = useQuery({ queryKey: ['pvp'], queryFn: competitionApi.pvp })
  const duel = useMutation({
    mutationFn: competitionApi.duel,
    onSuccess: (r) => { setBattle(r.battle); void qc.invalidateQueries({ queryKey: ['pvp'] }); void qc.invalidateQueries({ queryKey: ['progress'] }) },
  })
  const p = pvp.data
  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-4">
      <CompeteTabs />
      {battle && <BattlePlayer battle={battle} onClose={() => setBattle(null)} />}
      <ErrorText error={pvp.error ?? duel.error} />
      {p && (
        <>
          <SystemWindow title={t('compete.pvp.title')}>
            <div className="flex flex-col gap-1 text-sm">
              <p className="text-2xl"><Glyph e={p.me.tier.icon} /> {loc(p.me.tier.name, i18n.language)} · {p.me.rating}</p>
              <p className="text-slate-300">{t('compete.pvp.record', { wins: p.me.wins, losses: p.me.losses, draws: p.me.draws, peak: p.me.peakRating })}
                {p.me.ladderRank && ` · #${p.me.ladderRank}`}</p>
              {p.me.nextTier && <p className="text-xs text-slate-400">{t('compete.pvp.next', { tier: loc(p.me.nextTier.name, i18n.language), rating: p.me.nextTier.minRating })}</p>}
              <p className="text-xs text-slate-400">{t('compete.pvp.left', { attacks: p.me.attacksLeft, rewarded: p.me.rewardedWinsLeft })}</p>
              <p className="text-xs text-slate-400">{t('compete.pvp.fair')}</p>
              <span className="text-xs">{t('compete.pvp.winReward')}: <RewardLine reward={p.winReward} /></span>
              {!p.me.eligible && <p className="text-amber-300">{t('compete.pvp.minLevel', { level: p.me.minLevel })}</p>}
            </div>
          </SystemWindow>
          {p.me.eligible && (
            <section className={card}>
              <h2 className={h2}>{t('compete.pvp.opponents')}</h2>
              <div className="flex flex-col gap-2">
                {p.suggestions.map((o) => (
                  <UserRow key={o.user.id} user={o.user} sub={<p className="text-xs text-slate-400"><Glyph e={o.tier.icon} /> {o.rating}</p>}>
                    <button type="button" className="system-button px-2 py-1 text-xs" disabled={duel.isPending || p.me.attacksLeft <= 0}
                      onClick={() => duel.mutate({ userId: o.user.id })}><Glyph e="⚔" /> {t('compete.pvp.duel')}</button>
                  </UserRow>
                ))}
              </div>
              <form className="mt-3 flex gap-2" onSubmit={(e) => { e.preventDefault(); duel.mutate({ userName: name.trim() }) }}>
                <input className="system-input flex-1" placeholder={t('compete.pvp.byName')} value={name} onChange={(e) => setName(e.target.value)} />
                <button type="submit" className="system-button px-3" disabled={!name.trim() || duel.isPending}>{t('compete.pvp.duel')}</button>
              </form>
            </section>
          )}
          <section className={card}>
            <h2 className={h2}>{t('compete.pvp.history')}</h2>
            {p.history.length === 0 ? <p className="text-sm text-slate-400">{t('compete.pvp.noHistory')}</p> : (
              <ul className="text-sm">
                {p.history.map((h) => (
                  <li key={h.id} className="flex gap-2 border-t border-slate-700/50 py-1">
                    <span className={h.result === 'Win' ? 'text-emerald-300' : h.result === 'Loss' ? 'text-red-300' : 'text-slate-300'}>{t(`compete.pvp.results.${h.result}`)}</span>
                    <span className="flex-1">{h.attacking ? '→' : '←'} {h.opponent.userName}</span>
                    <span>{h.delta > 0 ? `+${h.delta}` : h.delta} ({h.ratingAfter})</span>
                  </li>
                ))}
              </ul>
            )}
          </section>
          <section className={card}>
            <h2 className={h2}>{t('compete.pvp.tiers')}</h2>
            <p className="text-sm">{p.tiers.map((tr) => `${loc(tr.name, i18n.language)} ${tr.minRating}+`).join(' · ')}</p>
          </section>
        </>
      )}
    </div>
  )
}

// ================================================================================================ challenges (D7) + incoming tags

export function ChallengesPage() {
  const { t, i18n } = useTranslation()
  const qc = useQueryClient()
  const list = useQuery({ queryKey: ['challenges'], queryFn: competitionApi.challenges })
  const friends = useFriends()
  const tags = useQuery({ queryKey: ['tags', 'incoming'], queryFn: competitionApi.incomingTags })
  const [form, setForm] = useState({ userName: '', metric: 'Xp' as ChallengeMetric, durationDays: 7, message: '' })
  const refresh = () => { void qc.invalidateQueries({ queryKey: ['challenges'] }); void qc.invalidateQueries({ queryKey: ['tags'] }) }
  const create = useMutation({ mutationFn: () => competitionApi.createChallenge({ ...form, exerciseId: null, message: form.message || null }), onSuccess: refresh })
  const act = useMutation({ mutationFn: (f: () => Promise<unknown>) => f(), onSuccess: refresh })
  const c = list.data
  const row = (x: Challenge) => {
    const other = x.sentByMe ? x.opponent : x.challenger
    return (
      <UserRow key={x.id} user={other} sub={
        <p className="text-xs text-slate-400">{t(`compete.challenge.metrics.${x.metric}`)} · {t('compete.challenge.days', { count: x.durationDays })}
          {x.status === 'Active' || x.status === 'Completed' ? ` · ${fmt(x.myScore, i18n.language)} – ${fmt(x.theirScore, i18n.language)}` : ''}
          {x.endsAt && x.status === 'Active' ? ` · ${t('compete.raid.ends', { date: new Date(x.endsAt).toLocaleDateString(i18n.language) })}` : ''}
          {x.message ? ` · “${x.message}”` : ''}</p>}>
        {x.status === 'Pending' && !x.sentByMe && <>
          <button type="button" className="system-button px-2 py-1 text-xs" onClick={() => act.mutate(() => competitionApi.acceptChallenge(x.id))}>{t('compete.accept')}</button>
          <button type="button" className="system-button-ghost px-2 py-1 text-xs" onClick={() => act.mutate(() => competitionApi.declineChallenge(x.id))}>{t('compete.decline')}</button>
        </>}
        {x.status === 'Pending' && x.sentByMe && <button type="button" className="system-button-ghost px-2 py-1 text-xs" onClick={() => act.mutate(() => competitionApi.declineChallenge(x.id))}>{t('compete.withdraw')}</button>}
        {x.status === 'Completed' && <span className="text-xs">{x.winnerId == null ? t('compete.challenge.tie') : x.winnerId === (x.sentByMe ? x.challenger.id : x.opponent.id) ? '🏆' : '—'}</span>}
      </UserRow>
    )
  }
  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-4">
      <CompeteTabs />
      {(tags.data?.length ?? 0) > 0 && (
        <section className={card}>
          <h2 className={h2}>{t('compete.tags.incoming')}</h2>
          {tags.data!.map((tg) => (
            <UserRow key={tg.id} user={tg.owner} sub={<p className="text-xs text-slate-400">{t('compete.tags.workout', { date: new Date(tg.startedAt).toLocaleString(i18n.language), minutes: Math.round(tg.durationSeconds / 60) })}</p>}>
              <button type="button" className="system-button px-2 py-1 text-xs" onClick={() => act.mutate(() => competitionApi.acceptTag(tg.id))}>{t('compete.tags.accept')}</button>
              <button type="button" className="system-button-ghost px-2 py-1 text-xs" onClick={() => act.mutate(() => competitionApi.declineTag(tg.id))}>{t('compete.decline')}</button>
            </UserRow>
          ))}
        </section>
      )}
      <SystemWindow title={t('compete.challenge.new')}>
        <form className="grid gap-2 text-sm sm:grid-cols-2" onSubmit={(e) => { e.preventDefault(); create.mutate() }}>
          <label className="flex flex-col gap-1">{t('compete.challenge.friend')}
            <input className="system-input" list="challenge-friends" required value={form.userName} onChange={(e) => setForm({ ...form, userName: e.target.value })} />
            <datalist id="challenge-friends">{(friends.data?.friends ?? []).map((f) => <option key={f.user.id} value={f.user.userName} />)}</datalist></label>
          <label className="flex flex-col gap-1">{t('compete.challenge.metric')}
            <select className="system-input" value={form.metric} onChange={(e) => setForm({ ...form, metric: e.target.value as ChallengeMetric })}>
              {(['Xp', 'Workouts', 'Minutes', 'DistanceKm'] as const).map((m) => <option key={m} value={m}>{t(`compete.challenge.metrics.${m}`)}</option>)}
            </select></label>
          <label className="flex flex-col gap-1">{t('compete.challenge.duration')}
            <select className="system-input" value={form.durationDays} onChange={(e) => setForm({ ...form, durationDays: Number(e.target.value) })}>
              {(c?.durations ?? [3, 7, 14]).map((d) => <option key={d} value={d}>{t('compete.challenge.days', { count: d })}</option>)}
            </select></label>
          <label className="flex flex-col gap-1">{t('compete.challenge.message')}
            <input className="system-input" maxLength={140} value={form.message} onChange={(e) => setForm({ ...form, message: e.target.value })} /></label>
          <div className="text-xs sm:col-span-2">{t('compete.challenge.reward')}: {c && <RewardLine reward={c.winReward} />}</div>
          <div className="sm:col-span-2"><ErrorText error={create.error ?? act.error ?? list.error} /></div>
          <button type="submit" className="system-button sm:col-span-2" disabled={create.isPending}>{t('compete.challenge.send')}</button>
        </form>
      </SystemWindow>
      {c && ([['incoming', c.incoming], ['active', c.active], ['outgoing', c.outgoing], ['finished', c.finished]] as const).map(([key, items]) => items.length > 0 && (
        <section key={key} className={card}>
          <h2 className={h2}>{t(`compete.challenge.${key}`)}</h2>
          <div className="flex flex-col gap-2">{items.map(row)}</div>
        </section>
      ))}
    </div>
  )
}

/** Halı saha (team sport) tagging on a workout: friends who played confirm and get the same workout (+ team reward). */
export function WorkoutTagsPanel({ workoutId }: { workoutId: string }) {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const tags = useQuery({ queryKey: ['tags', workoutId], queryFn: () => competitionApi.workoutTags(workoutId) })
  const friends = useFriends()
  const [picked, setPicked] = useState<string[]>([])
  const tag = useMutation({ mutationFn: () => competitionApi.tag(workoutId, picked), onSuccess: (x) => { qc.setQueryData(['tags', workoutId], x); setPicked([]) } })
  const d = tags.data
  if (!d || (!d.canTag && d.tags.length === 0)) return null
  const tagged = new Set(d.tags.map((x) => x.user.id))
  return (
    <section className={card}>
      <h2 className={h2}>{t('compete.tags.title')}</h2>
      <ul className="mb-2 text-sm">{d.tags.map((x) => <li key={x.user.id}>{x.user.userName} — {t(`compete.tags.status.${x.status}`)}</li>)}</ul>
      {d.canTag && (
        <>
          <p className="mb-1 text-xs text-slate-400">{t('compete.tags.help', { max: d.maxTags })} <RewardLine reward={d.teamReward} /></p>
          <div className="flex flex-wrap gap-2 text-sm">
            {(friends.data?.friends ?? []).filter((f) => !tagged.has(f.user.id)).map((f) => (
              <label key={f.user.id} className="flex items-center gap-1">
                <input type="checkbox" checked={picked.includes(f.user.id)}
                  onChange={(e) => setPicked(e.target.checked ? [...picked, f.user.id] : picked.filter((x) => x !== f.user.id))} />{f.user.userName}
              </label>
            ))}
          </div>
          <button type="button" className="system-button mt-2" disabled={picked.length === 0 || tag.isPending} onClick={() => tag.mutate()}>{t('compete.tags.send')}</button>
        </>
      )}
      <ErrorText error={tag.error ?? tags.error} />
    </section>
  )
}
