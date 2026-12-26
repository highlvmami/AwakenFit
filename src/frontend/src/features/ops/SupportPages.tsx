import { Glyph } from '../../system-ui/Glyph'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom'
import { platform, WEB_VERSION } from '../../app/config'
import { EmptyState, SkeletonList } from '../../system-ui/states'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { ErrorText } from '../admin/shared'
import { opsApi, type Ticket, type TicketKind, type TicketStatus } from './opsApi'

export const statusColor: Record<TicketStatus, string> = {
  Open: 'text-amber-300', InReview: 'text-sky-300', Solved: 'text-emerald-300',
}

/** P4 — the user's tickets and the "report a problem / suggest" form. */
export function SupportPage() {
  const { t } = useTranslation()
  const list = useQuery({ queryKey: ['support'], queryFn: opsApi.tickets })
  return (
    <div className="mx-auto flex max-w-2xl flex-col gap-4">
      <SystemWindow title={t('ops.support.new')}><NewTicketForm /></SystemWindow>
      <section className="system-card">
        <h2 className="mb-2 text-sm font-semibold tracking-widest text-sky-300 uppercase">{t('ops.support.mine')}</h2>
        {list.isLoading ? <SkeletonList rows={3} card={false} /> : (list.data ?? []).length === 0
          ? <EmptyState icon="🛟" title={t('ops.support.empty')} />
          : (
            <ul className="flex flex-col divide-y divide-slate-700/50">
              {list.data!.map((x) => (
                <li key={x.id}>
                  <Link to={`/support/${x.id}`} className="flex items-center gap-3 py-2 hover:text-sky-200">
                    <span aria-hidden><Glyph e={x.kind === 'Bug' ? '🐛' : x.kind === 'Suggestion' ? '✨' : '💬'} /></span>
                    <span className="min-w-0 flex-1 truncate">{x.subject}</span>
                    {x.unread && <span className="rounded-full bg-sky-400 px-2 text-xs text-slate-900">{t('ops.support.newReply')}</span>}
                    <span className={`text-xs ${statusColor[x.status]}`}>{t(`ops.support.status.${x.status}`)}</span>
                  </Link>
                </li>
              ))}
            </ul>
          )}
      </section>
    </div>
  )
}

function NewTicketForm() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const navigate = useNavigate()
  const location = useLocation()
  const from = (location.state as { from?: string } | null)?.from ?? null
  const [kind, setKind] = useState<TicketKind>('Bug')
  const [subject, setSubject] = useState('')
  const [body, setBody] = useState('')
  const [file, setFile] = useState<File | null>(null)
  const create = useMutation({
    mutationFn: () => {
      const form = new FormData()
      form.append('kind', kind)
      form.append('subject', subject.trim())
      form.append('body', body.trim())
      if (from) form.append('page', from)
      form.append('appVersion', WEB_VERSION)
      form.append('platform', platform())
      if (file) form.append('file', file, file.name)
      return opsApi.createTicket(form)
    },
    onSuccess: (ticket) => {
      void qc.invalidateQueries({ queryKey: ['support'] })
      navigate(`/support/${ticket.id}`)
    },
  })
  return (
    <form className="flex flex-col gap-3 text-sm" onSubmit={(e) => { e.preventDefault(); create.mutate() }}>
      <fieldset className="flex flex-wrap gap-3">
        <legend className="sr-only">{t('ops.support.kind')}</legend>
        {(['Bug', 'Suggestion', 'Other'] as const).map((k) => (
          <label key={k} className="flex items-center gap-1">
            <input type="radio" name="ticket-kind" checked={kind === k} onChange={() => setKind(k)} />{t(`ops.support.kinds.${k}`)}
          </label>
        ))}
      </fieldset>
      <label className="flex flex-col gap-1">{t('ops.support.subject')}
        <input className="system-input" required maxLength={120} value={subject} onChange={(e) => setSubject(e.target.value)} />
      </label>
      <label className="flex flex-col gap-1">{t('ops.support.body')}
        <textarea className="system-input min-h-28" required maxLength={4000} value={body} onChange={(e) => setBody(e.target.value)}
          placeholder={kind === 'Bug' ? t('ops.support.bugHint') : undefined} />
      </label>
      <label className="flex flex-col gap-1">{t('ops.support.screenshot')}
        <input type="file" accept="image/*" onChange={(e) => setFile(e.target.files?.[0] ?? null)} />
        <span className="text-xs text-slate-500">{t('ops.support.screenshotHelp')}</span>
      </label>
      <ErrorText error={create.error} />
      <button type="submit" className="system-button self-start" disabled={create.isPending}>{t('ops.support.send')}</button>
    </form>
  )
}

/** One ticket with its thread (shared by the user page and the admin inbox). */
export function TicketThread({ ticket, onReply, replying, error, screenshot }: {
  ticket: Ticket; onReply: (body: string) => void; replying: boolean; error: unknown; screenshot: () => Promise<Blob>
}) {
  const { t } = useTranslation()
  const [text, setText] = useState('')
  const [shot, setShot] = useState<string | null>(null)
  useEffect(() => () => { if (shot) URL.revokeObjectURL(shot) }, [shot])
  return (
    <div className="flex flex-col gap-3">
      <div className="flex flex-wrap items-center gap-2 text-xs text-slate-400">
        <span>{t(`ops.support.kinds.${ticket.kind}`)}</span>·<span className={statusColor[ticket.status]}>{t(`ops.support.status.${ticket.status}`)}</span>
        {ticket.page && <>·<span>{ticket.page}</span></>}
        {ticket.appVersion && <>·<span>v{ticket.appVersion} {ticket.platform}</span></>}
      </div>
      {ticket.hasScreenshot && (shot
        ? <img src={shot} alt={t('ops.support.screenshot')} className="max-h-96 rounded-sm border border-slate-700 object-contain" />
        : <button type="button" className="system-button-ghost self-start px-2 py-1 text-xs"
          onClick={() => void screenshot().then((b) => setShot(URL.createObjectURL(b)))}>{t('ops.support.showScreenshot')}</button>)}
      <ol className="flex flex-col gap-2">
        {ticket.messages.map((m) => (
          <li key={m.id} className={`rounded-sm border px-3 py-2 text-sm ${m.fromStaff ? 'border-sky-500/40 bg-sky-500/10' : 'border-slate-700 bg-slate-900/40'}`}>
            <p className="mb-1 text-xs text-slate-400">
              {m.fromStaff ? t('ops.support.staff') : m.author} · {new Date(m.createdAt).toLocaleString()}
            </p>
            <p className="whitespace-pre-line">{m.body}</p>
          </li>
        ))}
      </ol>
      <form className="flex flex-col gap-2" onSubmit={(e) => { e.preventDefault(); onReply(text.trim()); setText('') }}>
        <textarea className="system-input min-h-20 text-sm" required maxLength={4000} value={text} onChange={(e) => setText(e.target.value)}
          aria-label={t('ops.support.reply')} />
        <ErrorText error={error} />
        <button type="submit" className="system-button self-start" disabled={replying}>{t('ops.support.reply')}</button>
      </form>
    </div>
  )
}

export function SupportTicketPage() {
  const { t } = useTranslation()
  const { id = '' } = useParams()
  const qc = useQueryClient()
  const ticket = useQuery({ queryKey: ['support', id], queryFn: () => opsApi.ticket(id) })
  const reply = useMutation({
    mutationFn: (body: string) => opsApi.replyTicket(id, body),
    onSuccess: (x) => { qc.setQueryData(['support', id], x); void qc.invalidateQueries({ queryKey: ['support'] }) },
  })
  return (
    <div className="mx-auto max-w-2xl">
      <Link to="/support" className="text-sm text-sky-300">← {t('ops.support.title')}</Link>
      {ticket.isLoading ? <SkeletonList rows={3} /> : ticket.data && (
        <SystemWindow title={ticket.data.subject} className="mt-2">
          <TicketThread ticket={ticket.data} onReply={(b) => reply.mutate(b)} replying={reply.isPending} error={reply.error}
            screenshot={() => opsApi.screenshot(id)} />
        </SystemWindow>
      )}
      <ErrorText error={ticket.error} />
    </div>
  )
}
