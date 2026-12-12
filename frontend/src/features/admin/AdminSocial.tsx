import { Glyph } from '../../system-ui/Glyph'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { notify } from '../../system-ui/notificationStore'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { adminNotificationsApi } from '../notifications/notificationsApi'
import type { AdminNotifications } from '../notifications/types'
import { adminSocialApi } from '../social/socialApi'
import type { ModerationConversation, Report, ReportStatus, SocialSettings } from '../social/types'
import { JsonFields, type Json } from './AdminMotivation'
import { Empty, ErrorText, PageTitle, tableClass } from './shared'

// ---------------------------------------------------------------- moderation (staff)

/** Stage 9 — reports queue, the audited conversation viewer and the profanity list (O7). */
export function AdminModeration() {
  const { t } = useTranslation()
  return (
    <div className="max-w-4xl space-y-6">
      <PageTitle>{t('admin.moderation.title')}</PageTitle>
      <p className="text-sm text-slate-400">{t('admin.moderation.help')}</p>
      <Reports />
      <Profanity />
    </div>
  )
}

function Reports() {
  const { t, i18n } = useTranslation()
  const [status, setStatus] = useState<ReportStatus | ''>('Open')
  const q = useQuery({ queryKey: ['admin', 'reports', status], queryFn: () => adminSocialApi.reports(status || undefined) })
  const [view, setView] = useState<{ id: string; highlight?: string } | null>(null)
  const [resolve, setResolve] = useState<Report | null>(null)
  return (
    <section className="space-y-2" aria-label={t('admin.moderation.reports')}>
      <div className="flex items-center justify-between gap-2">
        <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('admin.moderation.reports')}</h2>
        <select className="system-input w-auto" value={status} onChange={(e) => setStatus(e.target.value as ReportStatus | '')} aria-label={t('admin.moderation.status')}>
          <option value="">{t('admin.moderation.all')}</option>
          {(['Open', 'Actioned', 'Dismissed'] as const).map((s) => <option key={s} value={s}>{t(`admin.moderation.statuses.${s}`)}</option>)}
        </select>
      </div>
      <ErrorText error={q.error} />
      {q.data?.length === 0 && <Empty />}
      <div className="space-y-2">
        {q.data?.map((r) => (
          <article key={r.id} className="system-card space-y-1 text-sm">
            <p className="flex flex-wrap items-center gap-2">
              <span className="rounded-sm bg-red-500/20 px-1.5 text-xs text-red-200">{t(`social.chat.reasons.${r.reason}`, { defaultValue: r.reason })}</span>
              <span>{t('admin.moderation.reportLine', { reporter: r.reporter, reported: r.reportedUser })}</span>
              {r.reportsAgainstUser > 1 && <span className="text-xs text-amber-300">{t('admin.moderation.againstUser', { count: r.reportsAgainstUser })}</span>}
              <span className="ml-auto text-xs text-slate-500">{new Date(r.createdAt).toLocaleString(i18n.language)}</span>
            </p>
            {r.note && <p className="text-xs text-slate-300">“{r.note}”</p>}
            {r.status !== 'Open' && <p className="text-xs text-slate-400">{t(`admin.moderation.statuses.${r.status}`)}{r.resolution ? `: ${r.resolution}` : ''}</p>}
            <div className="flex gap-2">
              <button type="button" className="system-button-ghost px-2 py-1 text-xs" onClick={() => setView({ id: r.conversationId, highlight: r.messageId })}>{t('admin.moderation.view')}</button>
              {r.status === 'Open' && <button type="button" className="system-button px-2 py-1 text-xs" onClick={() => setResolve(r)}>{t('admin.moderation.resolve')}</button>}
            </div>
          </article>
        ))}
      </div>
      {view && <ConversationViewer id={view.id} highlight={view.highlight} onClose={() => setView(null)} />}
      {resolve && <ResolveDialog report={resolve} onClose={() => setResolve(null)} />}
    </section>
  )
}

function ResolveDialog({ report, onClose }: { report: Report; onClose: () => void }) {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const [remove, setRemove] = useState(true)
  const [note, setNote] = useState('')
  const go = useMutation({
    mutationFn: (status: ReportStatus) => adminSocialApi.resolve(report.id, status, note.trim() || null, status === 'Actioned' && remove),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: ['admin', 'reports'] }); void qc.invalidateQueries({ queryKey: ['admin', 'social'] }); notify({ variant: 'success', title: t('common.saved') }); onClose() },
  })
  return (
    <SystemWindow modal title={t('admin.moderation.resolve')} onClose={onClose}
      actions={<>
        <button type="button" className="system-button-ghost" onClick={() => go.mutate('Dismissed')} disabled={go.isPending}>{t('admin.moderation.dismiss')}</button>
        <button type="button" className="system-button" onClick={() => go.mutate('Actioned')} disabled={go.isPending}>{t('admin.moderation.action')}</button>
      </>}>
      <div className="space-y-2 text-sm">
        <label className="flex items-center gap-2"><input type="checkbox" checked={remove} onChange={(e) => setRemove(e.target.checked)} />{t('admin.moderation.removeMessage')}</label>
        <label className="block text-xs text-slate-400">{t('admin.moderation.resolution')}
          <input className="system-input mt-1" maxLength={300} value={note} onChange={(e) => setNote(e.target.value)} />
        </label>
        <ErrorText error={go.error} />
      </div>
    </SystemWindow>
  )
}

/** Decrypts a conversation for review. The reason is required and written to the audit log with the moderator's name. */
export function ConversationViewer({ id, highlight, onClose }: { id: string; highlight?: string; onClose: () => void }) {
  const { t, i18n } = useTranslation()
  const [reason, setReason] = useState('')
  const [data, setData] = useState<ModerationConversation | null>(null)
  const open = useMutation({ mutationFn: () => adminSocialApi.conversation(id, reason.trim()), onSuccess: setData })
  const remove = useMutation({
    mutationFn: (messageId: string) => adminSocialApi.removeMessage(messageId),
    onSuccess: (_, messageId) => setData((d) => d && { ...d, messages: d.messages.map((m) => (m.id === messageId ? { ...m, removed: true } : m)) }),
  })
  return (
    <SystemWindow modal variant="warning" title={t('admin.moderation.viewer')} onClose={onClose} className="max-w-2xl!"
      actions={<button type="button" className="system-button-ghost" onClick={onClose}>{t('common.close')}</button>}>
      {!data ? (
        <form className="space-y-2 text-sm" onSubmit={(e) => { e.preventDefault(); open.mutate() }}>
          <p className="text-xs text-amber-200">{t('admin.moderation.auditWarning')}</p>
          <label className="block text-xs text-slate-400">{t('admin.moderation.reason')}
            <input className="system-input mt-1" required minLength={3} maxLength={200} value={reason} onChange={(e) => setReason(e.target.value)} />
          </label>
          <button className="system-button" disabled={open.isPending || reason.trim().length < 3}>{t('admin.moderation.open')}</button>
          <ErrorText error={open.error} />
        </form>
      ) : (
        <div className="max-h-[60vh] space-y-1 overflow-y-auto pr-1 text-sm">
          <p className="text-xs text-slate-400">{data.members.join(' ↔ ')}</p>
          {data.messages.map((m) => (
            <div key={m.id} className={`rounded-sm px-2 py-1 ${m.id === highlight ? 'border border-red-400/70 bg-red-500/10' : m.reported ? 'bg-amber-500/10' : ''}`}>
              <p className="flex items-center gap-2 text-xs text-slate-400">
                <b className="text-sky-200">{m.sender}</b>{new Date(m.sentAt).toLocaleString(i18n.language)}
                {m.reported && <span className="text-amber-300"><Glyph e="⚑" /></span>}
                {!m.removed && <button type="button" className="ml-auto text-red-300 hover:underline" onClick={() => remove.mutate(m.id)}>{t('admin.moderation.remove')}</button>}
              </p>
              <p className={m.removed ? 'text-slate-500 line-through' : ''}>{m.text}</p>
            </div>
          ))}
          {data.hasMore && <p className="text-xs text-slate-500">{t('admin.moderation.olderHidden')}</p>}
        </div>
      )}
    </SystemWindow>
  )
}

function Profanity() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const q = useQuery({ queryKey: ['admin', 'profanity'], queryFn: adminSocialApi.profanity })
  const [enabled, setEnabled] = useState(true)
  const [words, setWords] = useState('')
  const [sample, setSample] = useState('')
  useEffect(() => { if (q.data) { setEnabled(q.data.enabled); setWords(q.data.words.join('\n')) } }, [q.data])
  const save = useMutation({
    mutationFn: () => adminSocialApi.saveProfanity({ enabled, words: words.split('\n').map((w) => w.trim()).filter(Boolean) }),
    onSuccess: (d) => { qc.setQueryData(['admin', 'profanity'], d); notify({ variant: 'success', title: t('common.saved') }) },
  })
  const test = useMutation({ mutationFn: () => adminSocialApi.testProfanity(sample) })
  return (
    <section className="system-card space-y-3" aria-label={t('admin.moderation.profanity')}>
      <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('admin.moderation.profanity')}</h2>
      <p className="text-xs text-slate-400">{t('admin.moderation.profanityHelp')}</p>
      <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={enabled} onChange={(e) => setEnabled(e.target.checked)} />{t('admin.moderation.profanityOn')}</label>
      <textarea className="system-input h-40 font-mono text-xs" value={words} onChange={(e) => setWords(e.target.value)} aria-label={t('admin.moderation.words')} />
      <button type="button" className="system-button" disabled={save.isPending} onClick={() => save.mutate()}>{t('common.save')}</button>
      <ErrorText error={save.error} />
      <form className="flex gap-2" onSubmit={(e) => { e.preventDefault(); test.mutate() }}>
        <input className="system-input flex-1" value={sample} placeholder={t('admin.moderation.testPlaceholder')} onChange={(e) => setSample(e.target.value)} aria-label={t('admin.moderation.test')} />
        <button className="system-button-ghost" disabled={!sample}>{t('admin.moderation.test')}</button>
      </form>
      {test.data && (
        <p className="text-xs">
          <span className="font-mono text-sky-100">{test.data.masked}</span> · {test.data.contains ? t('admin.moderation.found') : t('admin.moderation.clean')}
          {test.data.offensiveName && ` · ${t('admin.moderation.badName')}`} · <span className="text-slate-500">{test.data.normalized}</span>
        </p>
      )}
    </section>
  )
}

/** Admin → Users → Chats: conversation list of one user (no text until opened with a reason). */
export function AdminUserChatsPanel({ userId, userName, onClose }: { userId: string; userName: string; onClose: () => void }) {
  const { t, i18n } = useTranslation()
  const q = useQuery({ queryKey: ['admin', 'user-chats', userId], queryFn: () => adminSocialApi.userConversations(userId) })
  const [view, setView] = useState<string | null>(null)
  return (
    <SystemWindow modal title={`${t('admin.usersTable.chats')}: ${userName}`} onClose={onClose}
      actions={<button type="button" className="system-button-ghost" onClick={onClose}>{t('common.close')}</button>}>
      <ErrorText error={q.error} />
      {q.data?.length === 0 && <Empty />}
      <table className={tableClass}>
        <tbody>
          {q.data?.map((c) => (
            <tr key={c.id}>
              <td>{c.other}</td><td>{c.messages}</td><td className="text-xs">{new Date(c.lastMessageAt).toLocaleString(i18n.language)}</td>
              <td><button type="button" className="system-button-ghost px-2 py-0.5 text-xs" onClick={() => setView(c.id)}>{t('admin.moderation.view')}</button></td>
            </tr>
          ))}
        </tbody>
      </table>
      {view && <ConversationViewer id={view} onClose={() => setView(null)} />}
    </SystemWindow>
  )
}

// ---------------------------------------------------------------- social + notification settings (admin)

/** Stage 9 — social dashboard, social numbers (friends, invites, chat), notification schedule, texts (N3) and a test send. */
export function AdminSocial() {
  const { t } = useTranslation()
  return (
    <div className="max-w-4xl space-y-6">
      <PageTitle>{t('admin.social.title')}</PageTitle>
      <Dashboard />
      <SocialSettingsForm />
      <NotificationSettingsForm />
      <TestNotification />
    </div>
  )
}

function Dashboard() {
  const { t } = useTranslation()
  const q = useQuery({ queryKey: ['admin', 'social', 'dashboard'], queryFn: adminSocialApi.dashboard })
  if (!q.data) return <ErrorText error={q.error} />
  const d = q.data
  const cells: [string, number][] = [
    ['friendships', d.friendships], ['pendingRequests', d.pendingRequests], ['blocks', d.blocks], ['onlineNow', d.onlineNow],
    ['messages24h', d.messages24h], ['conversations', d.conversations], ['openReports', d.openReports], ['feedItems24h', d.feedItems24h],
    ['reactions24h', d.reactions24h], ['invited', d.invited], ['invitesRewarded', d.invitesRewarded], ['notifications24h', d.notifications.last24h],
    ['pushSent24h', d.notifications.pushSent24h], ['pushPending', d.notifications.pushPending], ['subscriptions', d.notifications.subscriptions], ['unread', d.notifications.unread],
  ]
  return (
    <section className="grid grid-cols-2 gap-2 sm:grid-cols-4" aria-label={t('admin.social.dashboard')}>
      {cells.map(([k, v]) => <div key={k} className="system-card"><p className="text-xs text-slate-400">{t(`admin.social.stats.${k}`)}</p><p className="text-lg font-bold text-sky-100">{v}</p></div>)}
    </section>
  )
}

function SocialSettingsForm() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const q = useQuery({ queryKey: ['admin', 'social', 'settings'], queryFn: adminSocialApi.settings })
  const [form, setForm] = useState<SocialSettings | null>(null)
  useEffect(() => { if (q.data) setForm(q.data) }, [q.data])
  const save = useMutation({
    mutationFn: () => adminSocialApi.saveSettings(form!),
    onSuccess: (d) => { qc.setQueryData(['admin', 'social', 'settings'], d); notify({ variant: 'success', title: t('common.saved') }) },
  })
  const factory = useMutation({ mutationFn: adminSocialApi.factory, onSuccess: setForm })
  if (!form) return <ErrorText error={q.error} />
  return (
    <form className="space-y-3" onSubmit={(e) => { e.preventDefault(); save.mutate() }}>
      <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('admin.social.settings')}</h2>
      <p className="text-xs text-slate-400">{t('admin.social.settingsHelp')}</p>
      <ErrorText error={save.error} />
      <div className="system-card grid gap-2 sm:grid-cols-3"><JsonFields value={form as Json} path="social" onChange={(v) => setForm(v as SocialSettings)} /></div>
      <div className="flex gap-2">
        <button className="system-button" disabled={save.isPending}>{t('common.save')}</button>
        <button type="button" className="system-button-ghost" onClick={() => factory.mutate()}>{t('admin.balanceDefaults')}</button>
      </div>
    </form>
  )
}

function NotificationSettingsForm() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const q = useQuery({ queryKey: ['admin', 'social', 'notifications'], queryFn: adminNotificationsApi.get })
  const [form, setForm] = useState<AdminNotifications['settings'] | null>(null)
  const [lang, setLang] = useState('tr')
  useEffect(() => { if (q.data) setForm(q.data.settings) }, [q.data])
  const save = useMutation({
    mutationFn: () => adminNotificationsApi.save(form!),
    onSuccess: (d) => { qc.setQueryData(['admin', 'social', 'notifications'], d); notify({ variant: 'success', title: t('common.saved') }) },
  })
  if (!form || !q.data) return <ErrorText error={q.error} />
  const { texts: overrides, ...numbers } = form
  const setText = (k: string, v: string) => {
    const next = { ...overrides }
    if (v.trim()) next[k] = v
    else delete next[k]
    setForm({ ...form, texts: next })
  }
  return (
    <form className="space-y-3" onSubmit={(e) => { e.preventDefault(); save.mutate() }}>
      <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('admin.social.notifications')}</h2>
      <p className="text-xs text-slate-400">{q.data.pushConfigured ? t('admin.social.pushOk') : t('admin.social.pushMissing')}</p>
      <ErrorText error={save.error} />
      <div className="system-card grid gap-2 sm:grid-cols-3">
        <JsonFields value={numbers as Json} path="notifications" onChange={(v) => setForm({ ...(v as Record<string, unknown>), texts: overrides })} />
      </div>
      <div className="system-card space-y-2">
        <div className="flex items-center justify-between">
          <p className="text-xs text-slate-400">{t('admin.social.textsHelp')}</p>
          <select className="system-input w-auto" value={lang} onChange={(e) => setLang(e.target.value)} aria-label={t('common.language')}>
            <option value="tr">TR</option><option value="en">EN</option>
          </select>
        </div>
        {q.data.texts.filter((x) => x.lang === lang).map((x) => (
          <div key={x.type} className="grid gap-1 border-t border-slate-800 pt-2 sm:grid-cols-[8rem_1fr_2fr]">
            <span className="font-mono text-xs text-sky-300">{x.type}</span>
            <input className="system-input text-xs" placeholder={x.defaultTitle} value={overrides[`${lang}.${x.type}.title`] ?? ''}
              onChange={(e) => setText(`${lang}.${x.type}.title`, e.target.value)} aria-label={`${x.type} title`} />
            <input className="system-input text-xs" placeholder={x.defaultBody} value={overrides[`${lang}.${x.type}.body`] ?? ''}
              onChange={(e) => setText(`${lang}.${x.type}.body`, e.target.value)} aria-label={`${x.type} body`} />
          </div>
        ))}
      </div>
      <button className="system-button" disabled={save.isPending}>{t('common.save')}</button>
    </form>
  )
}

function TestNotification() {
  const { t } = useTranslation()
  const [f, setF] = useState({ userId: '', title: '', body: '' })
  const send = useMutation({
    mutationFn: () => adminNotificationsApi.test(f.userId.trim(), f.title, f.body),
    onSuccess: (r) => notify({ variant: r.sent ? 'success' : 'warning', title: r.sent ? t('admin.social.testSent') : t('admin.social.testMuted') }),
  })
  return (
    <form className="system-card grid gap-2 sm:grid-cols-3" onSubmit={(e) => { e.preventDefault(); send.mutate() }}>
      <h2 className="text-sm tracking-widest text-sky-300 uppercase sm:col-span-3">{t('admin.social.test')}</h2>
      <label className="text-xs">{t('admin.combat.userId')}<input className="system-input font-mono" required value={f.userId} onChange={(e) => setF({ ...f, userId: e.target.value })} /></label>
      <label className="text-xs">{t('admin.social.testTitle')}<input className="system-input" required maxLength={80} value={f.title} onChange={(e) => setF({ ...f, title: e.target.value })} /></label>
      <label className="text-xs">{t('admin.social.testBody')}<input className="system-input" required maxLength={300} value={f.body} onChange={(e) => setF({ ...f, body: e.target.value })} /></label>
      <button className="system-button sm:col-span-3" disabled={send.isPending}>{t('admin.social.testSend')}</button>
      <ErrorText error={send.error} />
    </form>
  )
}
