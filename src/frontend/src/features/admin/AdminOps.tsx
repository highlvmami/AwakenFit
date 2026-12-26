import { Glyph } from '../../system-ui/Glyph'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { notify } from '../../system-ui/notificationStore'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { useAuthStore } from '../auth/authStore'
import {
  adminOpsApi, type Announcement, type AnnouncementRequest, type Audience, type JobStatus, type Localized, type SanctionKind, type TicketKind,
  type TicketStatus,
} from '../ops/opsApi'
import { statusColor, TicketThread } from '../ops/SupportPages'
import { SettingsEditor } from './SettingsEditor'
import { Empty, ErrorText, PageTitle, Pager, tableClass } from './shared'

const fmt = (iso: string | null | undefined) => (iso ? new Date(iso).toLocaleString() : '—')
const toLocalInput = (iso: string | null) => (iso ? new Date(new Date(iso).getTime() - new Date().getTimezoneOffset() * 60000).toISOString().slice(0, 16) : '')
const fromLocalInput = (v: string) => (v ? new Date(v).toISOString() : null)
const jobColor: Record<JobStatus, string> = { Scheduled: 'text-amber-300', Running: 'text-sky-300', Done: 'text-emerald-300', Cancelled: 'text-slate-400' }

// ================================================================================================ statistics

/** Spec §10 — active users, daily workouts, popular sports. */
export function AdminStats() {
  const { t, i18n } = useTranslation()
  const [days, setDays] = useState(30)
  const stats = useQuery({ queryKey: ['admin-stats', days], queryFn: () => adminOpsApi.stats(days) })
  const s = stats.data
  const max = Math.max(1, ...(s?.days.map((d) => d.workouts) ?? [1]))
  return (
    <div>
      <PageTitle>{t('admin.ops.stats.title')}</PageTitle>
      <label className="mb-3 flex items-center gap-2 text-sm">{t('admin.ops.stats.period')}
        <select className="system-input w-auto" value={days} onChange={(e) => setDays(Number(e.target.value))}>
          {[7, 30, 90].map((d) => <option key={d} value={d}>{t('admin.ops.stats.days', { count: d })}</option>)}
        </select>
      </label>
      <ErrorText error={stats.error} />
      {s && (
        <div className="flex flex-col gap-4">
          <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
            {([
              ['totalUsers', s.totalUsers], ['dailyActiveUsers', s.dailyActiveUsers], ['weeklyActiveUsers', s.weeklyActiveUsers],
              ['monthlyActiveUsers', s.monthlyActiveUsers], ['suspended', s.suspended], ['banned', s.banned], ['openTickets', s.openTickets],
            ] as const).map(([k, v]) => (
              <div key={k} className="system-card text-center">
                <p className="text-2xl font-bold text-sky-100">{v.toLocaleString(i18n.language)}</p>
                <p className="text-xs text-slate-400">{t(`admin.ops.stats.${k}`)}</p>
              </div>
            ))}
          </div>
          <section className="system-card">
            <h2 className="mb-2 text-sm font-semibold text-sky-300">{t('admin.ops.stats.daily')}</h2>
            <div className="flex h-40 items-end gap-0.5" role="img" aria-label={t('admin.ops.stats.daily')}>
              {s.days.map((d) => (
                <div key={d.day} className="flex-1 rounded-t-sm bg-sky-400/70" style={{ height: `${(d.workouts / max) * 100}%` }}
                  title={`${d.day}: ${d.workouts} · ${d.trainers} · ${d.minutes} min · +${d.newUsers}`} />
              ))}
            </div>
            <table className={`${tableClass} mt-3`}>
              <thead><tr><th>{t('admin.ops.stats.day')}</th><th>{t('admin.ops.stats.workouts')}</th><th>{t('admin.ops.stats.trainers')}</th>
                <th>{t('admin.ops.stats.minutes')}</th><th>{t('admin.ops.stats.newUsers')}</th></tr></thead>
              <tbody>{[...s.days].reverse().slice(0, 14).map((d) => (
                <tr key={d.day}><td>{d.day}</td><td>{d.workouts}</td><td>{d.trainers}</td><td>{d.minutes}</td><td>{d.newUsers}</td></tr>
              ))}</tbody>
            </table>
          </section>
          <section className="system-card">
            <h2 className="mb-2 text-sm font-semibold text-sky-300">{t('admin.ops.stats.popular')}</h2>
            {s.popularSports.length === 0 ? <Empty /> : (
              <table className={tableClass}>
                <thead><tr><th>{t('admin.ops.stats.sport')}</th><th>{t('admin.ops.stats.workouts')}</th><th>{t('admin.ops.stats.trainers')}</th><th>{t('admin.ops.stats.minutes')}</th></tr></thead>
                <tbody>{s.popularSports.map((p) => (
                  <tr key={p.sportId}><td><Glyph e={p.icon} /> {i18n.language === 'en' && p.name.en ? p.name.en : p.name.tr}</td><td>{p.workouts}</td><td>{p.users}</td><td>{p.minutes}</td></tr>
                ))}</tbody>
              </table>
            )}
            <p className="mt-2 text-xs text-slate-400">{t('admin.ops.stats.languages')}: {Object.entries(s.languages).map(([k, v]) => `${k} ${v}`).join(' · ')}</p>
          </section>
        </div>
      )}
    </div>
  )
}

// ================================================================================================ audience

function AudienceFields({ value, onChange }: { value: Audience; onChange: (a: Audience) => void }) {
  const { t } = useTranslation()
  const num = (v: string) => (v === '' ? null : Number(v))
  const preview = useMutation({ mutationFn: () => adminOpsApi.preview(value) })
  return (
    <fieldset className="grid grid-cols-2 gap-2 rounded-sm border border-slate-700 p-2 text-sm sm:grid-cols-3">
      <legend className="px-1 text-xs text-sky-300">{t('admin.ops.audience.title')}</legend>
      <label className="flex flex-col gap-1">{t('admin.ops.audience.minLevel')}
        <input type="number" min={1} className="system-input" value={value.minLevel ?? ''} onChange={(e) => onChange({ ...value, minLevel: num(e.target.value) })} /></label>
      <label className="flex flex-col gap-1">{t('admin.ops.audience.maxLevel')}
        <input type="number" min={1} className="system-input" value={value.maxLevel ?? ''} onChange={(e) => onChange({ ...value, maxLevel: num(e.target.value) })} /></label>
      <label className="flex flex-col gap-1">{t('admin.ops.audience.language')}
        <select className="system-input" value={value.language ?? ''} onChange={(e) => onChange({ ...value, language: (e.target.value || null) as Audience['language'] })}>
          <option value="">{t('admin.ops.audience.any')}</option><option value="tr">Türkçe</option><option value="en">English</option>
        </select></label>
      <label className="flex flex-col gap-1">{t('admin.ops.audience.activeDays')}
        <input type="number" min={1} max={365} className="system-input" value={value.activeWithinDays ?? ''}
          onChange={(e) => onChange({ ...value, activeWithinDays: num(e.target.value) })} /></label>
      <label className="flex flex-col gap-1">{t('admin.ops.audience.school')}
        <input className="system-input font-mono text-xs" placeholder="GUID" value={value.schoolId ?? ''} onChange={(e) => onChange({ ...value, schoolId: e.target.value || null })} /></label>
      <label className="flex flex-col gap-1">{t('admin.ops.audience.city')}
        <input className="system-input font-mono text-xs" placeholder="GUID" value={value.cityId ?? ''} onChange={(e) => onChange({ ...value, cityId: e.target.value || null })} /></label>
      <label className="col-span-full flex flex-col gap-1">{t('admin.ops.audience.users')}
        <input className="system-input font-mono text-xs" value={(value.userIds ?? []).join(', ')}
          onChange={(e) => onChange({ ...value, userIds: e.target.value.split(/[\s,]+/).filter(Boolean) })} /></label>
      <div className="col-span-full flex flex-wrap items-center gap-2">
        <button type="button" className="system-button-ghost px-2 py-1 text-xs" onClick={() => preview.mutate()}>{t('admin.ops.audience.preview')}</button>
        {preview.data && (
          <span className="text-xs text-slate-300">
            {t(preview.data.exact ? 'admin.ops.audience.matches' : 'admin.ops.audience.matchesSample', { count: preview.data.matching, checked: preview.data.checked })}
            {preview.data.sample.length > 0 && ` — ${preview.data.sample.join(', ')}`}
          </span>
        )}
        <ErrorText error={preview.error} />
      </div>
    </fieldset>
  )
}

function LocalizedFields({ label, value, onChange, multiline = false, max }: {
  label: string; value: Localized; onChange: (v: Localized) => void; multiline?: boolean; max: number
}) {
  const Field = multiline ? 'textarea' : 'input'
  return (
    <div className="grid gap-2 sm:grid-cols-2">
      <label className="flex flex-col gap-1 text-sm">{label} (TR)
        <Field className={`system-input ${multiline ? 'min-h-24' : ''}`} required maxLength={max} value={value.tr} onChange={(e) => onChange({ ...value, tr: e.target.value })} /></label>
      <label className="flex flex-col gap-1 text-sm">{label} (EN)
        <Field className={`system-input ${multiline ? 'min-h-24' : ''}`} maxLength={max} value={value.en ?? ''} onChange={(e) => onChange({ ...value, en: e.target.value || null })} /></label>
    </div>
  )
}

// ================================================================================================ P1 announcements

const emptyAnnouncement: AnnouncementRequest = {
  title: { tr: '' }, body: { tr: '' }, link: null, push: true, audience: {}, scheduledAt: null, visibleUntil: null,
}

export function AdminAnnouncements() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const [page, setPage] = useState(1)
  const [editing, setEditing] = useState<{ id: string | null; form: AnnouncementRequest } | null>(null)
  const list = useQuery({ queryKey: ['admin-announcements', page], queryFn: () => adminOpsApi.announcements(page) })
  const refresh = () => qc.invalidateQueries({ queryKey: ['admin-announcements'] })
  const save = useMutation({
    mutationFn: () => (editing!.id ? adminOpsApi.updateAnnouncement(editing!.id, editing!.form) : adminOpsApi.createAnnouncement(editing!.form)),
    onSuccess: (a) => { setEditing(null); void refresh(); notify({ variant: 'success', title: t('admin.ops.announcements.saved', { count: a.recipients }) }) },
  })
  const cancel = useMutation({ mutationFn: adminOpsApi.cancelAnnouncement, onSuccess: () => void refresh() })
  const edit = (a: Announcement) => setEditing({
    id: a.id, form: { title: a.title, body: a.body, link: a.link, push: a.push, audience: a.audience, scheduledAt: a.scheduledAt, visibleUntil: a.visibleUntil },
  })

  return (
    <div>
      <PageTitle>{t('admin.ops.announcements.title')}</PageTitle>
      {!editing && <button type="button" className="system-button mb-3" onClick={() => setEditing({ id: null, form: emptyAnnouncement })}>{t('admin.ops.announcements.new')}</button>}
      {editing && (
        <SystemWindow title={editing.id ? t('admin.ops.announcements.edit') : t('admin.ops.announcements.new')} className="mb-4">
          <form className="flex flex-col gap-3" onSubmit={(e) => { e.preventDefault(); save.mutate() }}>
            <LocalizedFields label={t('admin.ops.announcements.heading')} max={120} value={editing.form.title}
              onChange={(title) => setEditing({ ...editing, form: { ...editing.form, title } })} />
            <LocalizedFields label={t('admin.ops.announcements.body')} max={2000} multiline value={editing.form.body}
              onChange={(body) => setEditing({ ...editing, form: { ...editing.form, body } })} />
            <div className="grid gap-2 text-sm sm:grid-cols-3">
              <label className="flex flex-col gap-1">{t('admin.ops.announcements.link')}
                <input className="system-input" placeholder="/quests" value={editing.form.link ?? ''}
                  onChange={(e) => setEditing({ ...editing, form: { ...editing.form, link: e.target.value || null } })} /></label>
              <label className="flex flex-col gap-1">{t('admin.ops.announcements.scheduledAt')}
                <input type="datetime-local" className="system-input" value={toLocalInput(editing.form.scheduledAt)}
                  onChange={(e) => setEditing({ ...editing, form: { ...editing.form, scheduledAt: fromLocalInput(e.target.value) } })} /></label>
              <label className="flex flex-col gap-1">{t('admin.ops.announcements.visibleUntil')}
                <input type="datetime-local" className="system-input" value={toLocalInput(editing.form.visibleUntil)}
                  onChange={(e) => setEditing({ ...editing, form: { ...editing.form, visibleUntil: fromLocalInput(e.target.value) } })} /></label>
            </div>
            <label className="flex items-center gap-2 text-sm">
              <input type="checkbox" checked={editing.form.push} onChange={(e) => setEditing({ ...editing, form: { ...editing.form, push: e.target.checked } })} />
              {t('admin.ops.announcements.push')}
            </label>
            <AudienceFields value={editing.form.audience} onChange={(audience) => setEditing({ ...editing, form: { ...editing.form, audience } })} />
            <ErrorText error={save.error} />
            <div className="flex gap-2">
              <button type="submit" className="system-button" disabled={save.isPending}>
                {editing.form.scheduledAt ? t('admin.ops.announcements.schedule') : t('admin.ops.announcements.sendNow')}
              </button>
              <button type="button" className="system-button-ghost" onClick={() => setEditing(null)}>{t('common.cancel')}</button>
            </div>
          </form>
        </SystemWindow>
      )}
      <ErrorText error={list.error ?? cancel.error} />
      {list.data && (list.data.items.length === 0 ? <Empty /> : (
        <table className={tableClass}>
          <thead><tr><th>{t('admin.ops.announcements.heading')}</th><th>{t('admin.ops.status')}</th><th>{t('admin.ops.when')}</th>
            <th>{t('admin.ops.recipients')}</th><th /></tr></thead>
          <tbody>{list.data.items.map((a) => (
            <tr key={a.id}>
              <td><span className="font-semibold">{a.title.tr}</span><span className="block text-xs text-slate-400">{a.createdBy}</span></td>
              <td className={jobColor[a.status]}>{t(`admin.ops.jobStatus.${a.status}`)}</td>
              <td className="text-xs">{fmt(a.scheduledAt ?? a.startedAt ?? a.createdAt)}<span className="block text-slate-500">→ {fmt(a.visibleUntil)}</span></td>
              <td>{a.recipients}<span className="block text-xs text-slate-500">{t('admin.ops.announcements.dismissedCount', { count: a.dismissed })}</span></td>
              <td className="flex gap-1">
                {a.status === 'Scheduled' && <button type="button" className="system-button-ghost px-2 py-1 text-xs" onClick={() => edit(a)}>{t('admin.edit')}</button>}
                {a.status !== 'Cancelled' && (
                  <button type="button" className="system-button-ghost px-2 py-1 text-xs text-red-300"
                    onClick={() => window.confirm(t('admin.ops.announcements.confirmCancel')) && cancel.mutate(a.id)}>{t('admin.ops.cancel')}</button>
                )}
              </td>
            </tr>
          ))}</tbody>
        </table>
      ))}
      {list.data && <Pager page={page} pageSize={list.data.pageSize} total={list.data.totalCount} onPage={setPage} />}
    </div>
  )
}

// ================================================================================================ bulk grants

export function AdminBulkGrants() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const [page, setPage] = useState(1)
  const [form, setForm] = useState({ gold: 0, diamonds: 0, itemKey: '', quantity: 1, reason: '', notify: true, message: { tr: '' } as Localized,
    audience: {} as Audience, scheduledAt: null as string | null })
  const list = useQuery({ queryKey: ['admin-grants', page], queryFn: () => adminOpsApi.grants(page) })
  const create = useMutation({
    mutationFn: () => adminOpsApi.createGrant({ ...form, itemKey: form.itemKey.trim() || null, message: form.message.tr ? form.message : null }),
    onSuccess: (g) => {
      void qc.invalidateQueries({ queryKey: ['admin-grants'] })
      notify({ variant: 'success', title: t('admin.ops.grants.sent', { count: g.recipients }) })
      setForm({ ...form, gold: 0, diamonds: 0, itemKey: '', reason: '' })
    },
  })
  const cancel = useMutation({ mutationFn: adminOpsApi.cancelGrant, onSuccess: () => void qc.invalidateQueries({ queryKey: ['admin-grants'] }) })
  return (
    <div>
      <PageTitle>{t('admin.ops.grants.title')}</PageTitle>
      <SystemWindow title={t('admin.ops.grants.new')} className="mb-4">
        <form className="flex flex-col gap-3 text-sm" onSubmit={(e) => {
          e.preventDefault()
          if (window.confirm(t('admin.ops.grants.confirm'))) create.mutate()
        }}>
          <div className="grid gap-2 sm:grid-cols-4">
            <label className="flex flex-col gap-1">{t('admin.ops.grants.gold')}
              <input type="number" min={0} className="system-input" value={form.gold} onChange={(e) => setForm({ ...form, gold: Number(e.target.value) })} /></label>
            <label className="flex flex-col gap-1">{t('admin.ops.grants.diamonds')}
              <input type="number" min={0} className="system-input" value={form.diamonds} onChange={(e) => setForm({ ...form, diamonds: Number(e.target.value) })} /></label>
            <label className="flex flex-col gap-1">{t('admin.ops.grants.item')}
              <input className="system-input" placeholder="chest-wooden" value={form.itemKey} onChange={(e) => setForm({ ...form, itemKey: e.target.value })} /></label>
            <label className="flex flex-col gap-1">{t('admin.ops.grants.quantity')}
              <input type="number" min={1} max={99} className="system-input" value={form.quantity} onChange={(e) => setForm({ ...form, quantity: Number(e.target.value) })} /></label>
          </div>
          <label className="flex flex-col gap-1">{t('admin.ops.grants.reason')}
            <input className="system-input" required maxLength={200} value={form.reason} onChange={(e) => setForm({ ...form, reason: e.target.value })} /></label>
          <label className="flex items-center gap-2">
            <input type="checkbox" checked={form.notify} onChange={(e) => setForm({ ...form, notify: e.target.checked })} />{t('admin.ops.grants.notify')}</label>
          {form.notify && <LocalizedFields label={t('admin.ops.grants.message')} max={300} value={form.message} onChange={(message) => setForm({ ...form, message })} />}
          <label className="flex flex-col gap-1 sm:w-64">{t('admin.ops.announcements.scheduledAt')}
            <input type="datetime-local" className="system-input" value={toLocalInput(form.scheduledAt)}
              onChange={(e) => setForm({ ...form, scheduledAt: fromLocalInput(e.target.value) })} /></label>
          <AudienceFields value={form.audience} onChange={(audience) => setForm({ ...form, audience })} />
          <ErrorText error={create.error} />
          <button type="submit" className="system-button self-start" disabled={create.isPending}>{t('admin.ops.grants.send')}</button>
        </form>
      </SystemWindow>
      <ErrorText error={list.error ?? cancel.error} />
      {list.data && (list.data.items.length === 0 ? <Empty /> : (
        <table className={tableClass}>
          <thead><tr><th>{t('admin.ops.grants.what')}</th><th>{t('admin.ops.grants.reason')}</th><th>{t('admin.ops.status')}</th>
            <th>{t('admin.ops.recipients')}</th><th /></tr></thead>
          <tbody>{list.data.items.map((g) => (
            <tr key={g.id}>
              <td>{[g.gold && `${g.gold} ${t('quests.gold')}`, g.diamonds && `${g.diamonds} ${t('quests.diamonds')}`, g.itemKey && `${g.itemQuantity}× ${g.itemKey}`].filter(Boolean).join(' · ')}</td>
              <td>{g.reason}<span className="block text-xs text-slate-500">{g.createdBy} · {fmt(g.createdAt)}</span></td>
              <td className={jobColor[g.status]}>{t(`admin.ops.jobStatus.${g.status}`)}</td>
              <td>{g.recipients} / {g.processed}</td>
              <td>{(g.status === 'Scheduled' || g.status === 'Running') && (
                <button type="button" className="system-button-ghost px-2 py-1 text-xs text-red-300" onClick={() => cancel.mutate(g.id)}>{t('admin.ops.cancel')}</button>
              )}</td>
            </tr>
          ))}</tbody>
        </table>
      ))}
      {list.data && <Pager page={page} pageSize={list.data.pageSize} total={list.data.totalCount} onPage={setPage} />}
    </div>
  )
}

// ================================================================================================ sanctions + view-as (used inside the users page)

/** Suspend / ban / lift, and the read-only "view as" button, for one user. */
export function UserModerationPanel({ userId, userName }: { userId: string; userName: string }) {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const isAdmin = useAuthStore((s) => s.user?.roles.includes('Admin') ?? false)
  const [kind, setKind] = useState<SanctionKind>('Suspend')
  const [days, setDays] = useState(3)
  const [reason, setReason] = useState('')
  const [viewReason, setViewReason] = useState('')
  const history = useQuery({ queryKey: ['sanctions', userId], queryFn: () => adminOpsApi.sanctions(userId) })
  const done = () => { void qc.invalidateQueries({ queryKey: ['sanctions', userId] }); void qc.invalidateQueries({ queryKey: ['admin', 'users'] }) }
  const apply = useMutation({ mutationFn: () => adminOpsApi.sanction(userId, { kind, reason, days: kind === 'Suspend' ? days : null }), onSuccess: () => { setReason(''); done() } })
  const lift = useMutation({ mutationFn: () => adminOpsApi.lift(userId), onSuccess: done })
  const viewAs = useMutation({
    mutationFn: () => adminOpsApi.viewAs(userId, viewReason),
    onSuccess: (v) => {
      // A new tab with the read-only token in the fragment (never sent to the server); this tab keeps the admin session.
      window.open(`/#view-as=${encodeURIComponent(v.accessToken)}`, '_blank', 'noopener')
      notify({ variant: 'warning', title: t('admin.ops.viewAs.started', { user: v.userName }) })
    },
  })
  const active = history.data?.find((s) => s.active)
  return (
    <div className="flex flex-col gap-3 text-sm">
      {active ? (
        <div className="rounded-sm border border-red-500/50 bg-red-500/10 p-2">
          <p className="font-semibold text-red-200">{t(`admin.ops.sanctions.${active.kind}`)} — {active.reason}</p>
          <p className="text-xs text-slate-300">{active.until ? t('admin.ops.sanctions.until', { date: fmt(active.until) }) : t('admin.ops.sanctions.forever')}</p>
          <button type="button" className="system-button-ghost mt-2 px-2 py-1 text-xs" disabled={lift.isPending} onClick={() => lift.mutate()}>{t('admin.ops.sanctions.lift')}</button>
        </div>
      ) : (
        <form className="flex flex-wrap items-end gap-2" onSubmit={(e) => { e.preventDefault(); apply.mutate() }}>
          <select className="system-input w-auto" value={kind} onChange={(e) => setKind(e.target.value as SanctionKind)} aria-label={t('admin.ops.sanctions.kind')}>
            <option value="Suspend">{t('admin.ops.sanctions.Suspend')}</option>
            {isAdmin && <option value="Ban">{t('admin.ops.sanctions.Ban')}</option>}
          </select>
          {kind === 'Suspend' && <label className="flex flex-col gap-1">{t('admin.ops.sanctions.days')}
            <input type="number" min={1} max={365} className="system-input w-24" value={days} onChange={(e) => setDays(Number(e.target.value))} /></label>}
          <input className="system-input min-w-48 flex-1" required maxLength={500} placeholder={t('admin.ops.sanctions.reason')} value={reason}
            onChange={(e) => setReason(e.target.value)} aria-label={t('admin.ops.sanctions.reason')} />
          <button type="submit" className="system-button bg-red-600/80" disabled={apply.isPending}>{t('admin.ops.sanctions.apply')}</button>
        </form>
      )}
      <ErrorText error={apply.error ?? lift.error} />
      {(history.data?.length ?? 0) > 0 && (
        <ul className="text-xs text-slate-400">
          {history.data!.map((s) => (
            <li key={s.id}>{fmt(s.createdAt)} · {t(`admin.ops.sanctions.${s.kind}`)} · {s.reason} · {s.createdBy}{s.liftedAt && ` · ${t('admin.ops.sanctions.lifted', { by: s.liftedBy })}`}</li>
          ))}
        </ul>
      )}
      {isAdmin && (
        <form className="flex flex-wrap gap-2 border-t border-slate-700 pt-2" onSubmit={(e) => { e.preventDefault(); viewAs.mutate() }}>
          <input className="system-input min-w-48 flex-1" required maxLength={300} placeholder={t('admin.ops.viewAs.reason')} value={viewReason}
            onChange={(e) => setViewReason(e.target.value)} aria-label={t('admin.ops.viewAs.reason')} />
          <button type="submit" className="system-button-ghost" disabled={viewAs.isPending}><Glyph e="👁" /> {t('admin.ops.viewAs.button', { user: userName })}</button>
          <ErrorText error={viewAs.error} />
        </form>
      )}
    </div>
  )
}

// ================================================================================================ P4 support inbox

export function AdminSupport() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const [filter, setFilter] = useState<{ status: TicketStatus | ''; kind: TicketKind | ''; search: string; page: number }>({ status: 'Open', kind: '', search: '', page: 1 })
  const [open, setOpen] = useState<string | null>(null)
  const list = useQuery({ queryKey: ['admin-support', filter], queryFn: () => adminOpsApi.tickets(filter) })
  const ticket = useQuery({ queryKey: ['admin-ticket', open], queryFn: () => adminOpsApi.ticket(open!), enabled: !!open })
  const update = (x: Awaited<ReturnType<typeof adminOpsApi.ticket>>) => {
    qc.setQueryData(['admin-ticket', open], x)
    void qc.invalidateQueries({ queryKey: ['admin-support'] })
  }
  const reply = useMutation({ mutationFn: (body: string) => adminOpsApi.reply(open!, body), onSuccess: update })
  const status = useMutation({ mutationFn: (s: TicketStatus) => adminOpsApi.setStatus(open!, s), onSuccess: update })
  return (
    <div>
      <PageTitle>{t('admin.ops.support.title')}</PageTitle>
      <div className="mb-3 flex flex-wrap gap-2 text-sm">
        <select className="system-input w-auto" value={filter.status} onChange={(e) => setFilter({ ...filter, status: e.target.value as TicketStatus | '', page: 1 })}
          aria-label={t('admin.ops.status')}>
          <option value="">{t('admin.ops.audience.any')}</option>
          {(['Open', 'InReview', 'Solved'] as const).map((s) => <option key={s} value={s}>{t(`ops.support.status.${s}`)}</option>)}
        </select>
        <select className="system-input w-auto" value={filter.kind} onChange={(e) => setFilter({ ...filter, kind: e.target.value as TicketKind | '', page: 1 })}
          aria-label={t('ops.support.kind')}>
          <option value="">{t('admin.ops.audience.any')}</option>
          {(['Bug', 'Suggestion', 'Other'] as const).map((k) => <option key={k} value={k}>{t(`ops.support.kinds.${k}`)}</option>)}
        </select>
        <input className="system-input w-56" placeholder={t('admin.ops.support.search')} value={filter.search}
          onChange={(e) => setFilter({ ...filter, search: e.target.value, page: 1 })} />
      </div>
      <div className="grid gap-4 lg:grid-cols-2">
        <div>
          <ErrorText error={list.error} />
          {list.data && (list.data.items.length === 0 ? <Empty /> : (
            <ul className="flex flex-col gap-1">
              {list.data.items.map((x) => (
                <li key={x.id}>
                  <button type="button" onClick={() => setOpen(x.id)}
                    className={`system-card flex w-full items-center gap-2 text-left text-sm ${open === x.id ? 'border-sky-400' : ''}`}>
                    {x.unread && <span className="h-2 w-2 rounded-full bg-sky-400" aria-label={t('admin.ops.support.unread')} />}
                    <span className="min-w-0 flex-1"><span className="block truncate font-semibold">{x.subject}</span>
                      <span className="text-xs text-slate-400">{x.userName} · {t(`ops.support.kinds.${x.kind}`)} · {fmt(x.updatedAt)}</span></span>
                    <span className={`text-xs ${statusColor[x.status]}`}>{t(`ops.support.status.${x.status}`)}</span>
                  </button>
                </li>
              ))}
            </ul>
          ))}
          {list.data && <Pager page={filter.page} pageSize={list.data.pageSize} total={list.data.totalCount} onPage={(page) => setFilter({ ...filter, page })} />}
        </div>
        {ticket.data && (
          <SystemWindow title={ticket.data.subject}>
            <div className="mb-3 flex flex-wrap gap-1">
              {(['Open', 'InReview', 'Solved'] as const).map((s) => (
                <button key={s} type="button" disabled={ticket.data!.status === s || status.isPending}
                  className={`system-button-ghost px-2 py-1 text-xs ${ticket.data!.status === s ? 'border-sky-400 text-sky-200' : ''}`}
                  onClick={() => status.mutate(s)}>{t(`ops.support.status.${s}`)}</button>
              ))}
            </div>
            <p className="mb-2 text-xs text-slate-400">{ticket.data.userName}</p>
            <TicketThread ticket={ticket.data} onReply={(b) => reply.mutate(b)} replying={reply.isPending} error={reply.error ?? status.error}
              screenshot={() => adminOpsApi.screenshot(ticket.data!.id)} />
          </SystemWindow>
        )}
      </div>
    </div>
  )
}

// ================================================================================================ O3 backups, G8 deletions, R1 demo, settings

export function AdminOperations() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const [deletionPage, setDeletionPage] = useState(1)
  const [pendingOnly, setPendingOnly] = useState(true)
  const backups = useQuery({ queryKey: ['admin-backups'], queryFn: adminOpsApi.backups })
  const deletions = useQuery({ queryKey: ['admin-deletions', pendingOnly, deletionPage], queryFn: () => adminOpsApi.deletions(pendingOnly, deletionPage) })
  const demo = useQuery({ queryKey: ['admin-demo'], queryFn: adminOpsApi.demo })
  const reset = useMutation({
    mutationFn: adminOpsApi.resetDemo,
    onSuccess: (d) => { qc.setQueryData(['admin-demo'], d); notify({ variant: 'success', title: t('admin.ops.demo.done') }) },
  })
  const b = backups.data
  return (
    <div className="flex flex-col gap-4">
      <PageTitle>{t('admin.ops.operations')}</PageTitle>

      <SystemWindow title={t('admin.ops.backups.title')} variant={b?.healthy === false ? 'danger' : 'info'}>
        <ErrorText error={backups.error} />
        {b && (
          <div className="text-sm">
            <p>{t('admin.ops.backups.summary', { schedule: b.schedule, days: b.retentionDays })}</p>
            {b.mode === 'directory' ? (
              <>
                <p className={b.healthy ? 'text-emerald-300' : 'text-red-300'}>
                  {b.healthy ? t('admin.ops.backups.healthy', { date: fmt(b.lastBackupAt) }) : t('admin.ops.backups.unhealthy', { date: fmt(b.lastBackupAt) })}
                </p>
                <table className={`${tableClass} mt-2`}>
                  <thead><tr><th>{t('admin.ops.backups.file')}</th><th>{t('admin.ops.backups.size')}</th><th>{t('admin.ops.when')}</th></tr></thead>
                  <tbody>{b.files.slice(0, 14).map((f) => (
                    <tr key={f.name}><td className="font-mono text-xs">{f.name}</td><td>{(f.sizeBytes / 1048576).toFixed(1)} MB</td><td>{fmt(f.createdAt)}</td></tr>
                  ))}</tbody>
                </table>
              </>
            ) : <p className="text-slate-400">{t('admin.ops.backups.external')}</p>}
          </div>
        )}
      </SystemWindow>

      <SystemWindow title={t('admin.ops.demo.title')}>
        <ErrorText error={demo.error ?? reset.error} />
        {demo.data && (
          <div className="flex flex-col gap-2 text-sm">
            <p>{demo.data.enabled ? t('admin.ops.demo.enabled') : t('admin.ops.demo.disabled')}</p>
            <p className="text-slate-300">{demo.data.ready
              ? t('admin.ops.demo.ready', { name: demo.data.userName, level: demo.data.level, workouts: demo.data.workouts, date: fmt(demo.data.createdAt) })
              : t('admin.ops.demo.notReady')}</p>
            <button type="button" className="system-button self-start" disabled={reset.isPending}
              onClick={() => window.confirm(t('admin.ops.demo.confirm')) && reset.mutate()}>
              {reset.isPending ? t('common.loading') : t('admin.ops.demo.reset')}
            </button>
          </div>
        )}
      </SystemWindow>

      <SystemWindow title={t('admin.ops.deletions.title')}>
        <label className="mb-2 flex items-center gap-2 text-sm">
          <input type="checkbox" checked={pendingOnly} onChange={(e) => { setPendingOnly(e.target.checked); setDeletionPage(1) }} />{t('admin.ops.deletions.pendingOnly')}
        </label>
        <ErrorText error={deletions.error} />
        {deletions.data && (deletions.data.items.length === 0 ? <Empty /> : (
          <table className={tableClass}>
            <thead><tr><th>{t('admin.ops.deletions.user')}</th><th>{t('admin.ops.deletions.requested')}</th><th>{t('admin.ops.deletions.scheduled')}</th>
              <th>{t('admin.ops.status')}</th></tr></thead>
            <tbody>{deletions.data.items.map((d) => (
              <tr key={d.id}>
                <td>{d.userName ?? <span className="font-mono text-xs">{d.userId.slice(0, 8)}</span>}{d.reason && <span className="block text-xs text-slate-500">{d.reason}</span>}</td>
                <td>{fmt(d.requestedAt)}</td><td>{fmt(d.scheduledFor)}</td>
                <td>{d.completedAt ? t('admin.ops.deletions.done') : d.cancelledAt ? t('admin.ops.deletions.cancelled') : t('admin.ops.deletions.pending')}</td>
              </tr>
            ))}</tbody>
          </table>
        ))}
        {deletions.data && <Pager page={deletionPage} pageSize={deletions.data.pageSize} total={deletions.data.totalCount} onPage={setDeletionPage} />}
      </SystemWindow>

      <SystemWindow title={t('admin.ops.settings')}>
        <SettingsEditor queryKey="admin-ops" load={adminOpsApi.settings} defaults={adminOpsApi.settingsDefaults} save={adminOpsApi.saveSettings}
          help={t('admin.ops.settingsHelp')} />
      </SystemWindow>
    </div>
  )
}
