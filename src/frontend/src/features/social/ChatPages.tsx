import { Glyph } from '../../system-ui/Glyph'
import { useMutation, useQueryClient, type InfiniteData } from '@tanstack/react-query'
import { useEffect, useLayoutEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, Navigate, useNavigate, useParams } from 'react-router-dom'
import { translateError } from '../../lib/apiError'
import { notify } from '../../system-ui/notificationStore'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { EmptyState, SkeletonList } from '../../system-ui/states'
import { useAuthStore } from '../auth/authStore'
import { Avatar } from '../progress/components'
import { PresenceDot, PresenceText, RankChip, SocialTabs } from './components'
import { useChatInfo, useConversation, useConversations, useMessages } from './hooks'
import { lastSeenMessageId, mergeMessages, needsDivider } from './logic'
import { activeChat, CHAT_KEY, isTyping, sendTyping, useLive } from './realtime'
import { chatApi } from './socialApi'
import type { Message, MessagePage } from './types'

/** Spec — said on the chat screens and at registration; never "end-to-end". */
export function ChatNotice() {
  const { t } = useTranslation()
  return <p className="rounded-sm border border-amber-400/30 bg-amber-400/5 px-3 py-2 text-xs text-amber-100/90"><Glyph e="🔐" /> {t('social.chat.notice')}</p>
}

export function ChatListPage() {
  const { t, i18n } = useTranslation()
  const q = useConversations()
  const me = useAuthStore((s) => s.user)
  return (
    <div className="mx-auto max-w-3xl space-y-3">
      <SocialTabs />
      <ChatNotice />
      {q.isLoading && <SkeletonList rows={4} />}
      {q.data?.length === 0 && <EmptyState icon="💬" title={t('social.chat.empty')} body={t('social.chat.emptyBody')} action={{ to: '/friends', label: t('social.tabs.friends') }} />}
      {q.data?.map((c) => (
        <Link key={c.id} to={`/chat/${c.id}`} className="system-card flex items-center gap-3 hover:border-sky-400/60">
          <span className="relative shrink-0">
            <Avatar userId={c.other.id} hasAvatar={c.other.hasAvatar} name={c.other.userName} size="h-11 w-11" />
            <span className="absolute -right-0.5 -bottom-0.5"><PresenceDot userId={c.other.id} loaded={c.other.presence} /></span>
          </span>
          <span className="min-w-0 flex-1">
            <span className="flex items-center gap-2 font-semibold text-sky-100">{c.other.userName} <RankChip rank={c.other.rank} /></span>
            <span className={`block truncate text-sm ${c.unread ? 'text-sky-100' : 'text-slate-400'}`}>
              {c.lastMessage ? `${c.lastMessage.senderId === me?.id ? `${t('social.chat.you')}: ` : ''}${c.lastMessage.removed ? t('social.chat.removed') : c.lastMessage.text}` : t('social.chat.noMessages')}
            </span>
          </span>
          <span className="flex shrink-0 flex-col items-end gap-1 text-[11px] text-slate-500">
            {new Date(c.lastMessageAt).toLocaleDateString(i18n.language)}
            {c.unread > 0 && <span className="rounded-full bg-sky-500 px-1.5 text-xs font-bold text-slate-950">{c.unread}</span>}
          </span>
        </Link>
      ))}
    </div>
  )
}

/** /chat/with/:userName — opens (or creates) the conversation with a friend and jumps to it. */
export function ChatWithPage() {
  const { t } = useTranslation()
  const { userName = '' } = useParams()
  const navigate = useNavigate()
  const [error, setError] = useState<unknown>(null)
  useEffect(() => {
    let off = false
    chatApi.open(userName).then((c) => { if (!off) navigate(`/chat/${c.id}`, { replace: true }) }).catch((e) => { if (!off) setError(e) })
    return () => { off = true }
  }, [userName, navigate])
  if (error) return <div className="mx-auto max-w-3xl"><EmptyState icon="🔒" title={translateError(error)} action={{ to: `/u/${encodeURIComponent(userName)}`, label: t('common.back') }} /></div>
  return <div className="mx-auto max-w-3xl"><SkeletonList rows={2} /></div>
}

export function ChatPage() {
  const { t, i18n } = useTranslation()
  const { id = '' } = useParams()
  const me = useAuthStore((s) => s.user)
  const qc = useQueryClient()
  const conv = useConversation(id)
  const msgs = useMessages(id)
  const info = useChatInfo()
  const typing = useLive((s) => s.typing)
  const [, tick] = useState(0)
  const [text, setText] = useState('')
  const [report, setReport] = useState<Message | null>(null)
  const scroller = useRef<HTMLDivElement>(null)
  const stick = useRef(true)

  const items = mergeMessages([], (msgs.data?.pages ?? []).flatMap((p) => p.items))
  const lastId = items[items.length - 1]?.id
  const otherReadAt = conv.data?.otherReadAt ?? msgs.data?.pages[0]?.otherReadAt ?? null
  const seenId = me ? lastSeenMessageId(items, me.id, otherReadAt) : null
  const other = conv.data?.other
  const otherTyping = other ? isTyping(typing, id, other.id) : false

  useEffect(() => { activeChat.id = id; return () => { activeChat.id = null } }, [id])
  // Mark read when opened and whenever a new message arrives while the screen is open.
  useEffect(() => {
    if (!lastId) return
    void chatApi.read(id).then(() => {
      void qc.invalidateQueries({ queryKey: [...CHAT_KEY, 'info'] })
      void qc.invalidateQueries({ queryKey: [...CHAT_KEY, 'conversations'] })
      void qc.invalidateQueries({ queryKey: ['notifications'] })
    }).catch(() => undefined)
  }, [id, lastId, qc])
  // Re-render so "typing…" disappears on time.
  useEffect(() => { if (!otherTyping) return; const h = window.setTimeout(() => tick((n) => n + 1), 4100); return () => window.clearTimeout(h) }, [otherTyping, typing])
  useLayoutEffect(() => { const el = scroller.current; if (el && stick.current) el.scrollTop = el.scrollHeight }, [lastId, otherTyping])

  const send = useMutation({
    mutationFn: (body: string) => chatApi.send(id, body),
    onSuccess: (m) => {
      setText('')
      stick.current = true
      qc.setQueryData<InfiniteData<MessagePage>>([...CHAT_KEY, 'messages', id], (d) => d && {
        ...d, pages: [{ ...d.pages[0], items: mergeMessages(d.pages[0].items, [m]) }, ...d.pages.slice(1)],
      })
      void qc.invalidateQueries({ queryKey: [...CHAT_KEY, 'conversations'] })
    },
    onError: (e) => notify({ variant: 'danger', title: translateError(e) }, 'danger'),
  })

  if (conv.error) return <Navigate to="/chat" replace />
  const max = info.data?.maxLength ?? 1000
  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-2">
      <header className="flex items-center gap-3">
        <Link to="/chat" className="text-sky-300" aria-label={t('common.back')}>←</Link>
        {other && <>
          <Avatar userId={other.id} hasAvatar={other.hasAvatar} name={other.userName} size="h-9 w-9" />
          <div className="min-w-0 flex-1">
            <Link to={`/u/${encodeURIComponent(other.userName)}`} className="font-semibold text-sky-100 hover:underline">{other.userName}</Link>
            <p className="text-xs">{otherTyping ? <span className="text-sky-300">{t('social.chat.typing')}</span> : <PresenceText userId={other.id} loaded={other.presence} />}</p>
          </div>
        </>}
      </header>
      <ChatNotice />
      <div ref={scroller} className="system-card h-[52dvh] min-h-64 space-y-1 overflow-y-auto" role="log" aria-live="polite" aria-label={t('social.chat.messages')}
        onScroll={(e) => { const el = e.currentTarget; stick.current = el.scrollHeight - el.scrollTop - el.clientHeight < 80 }}>
        {msgs.hasNextPage && (
          <button type="button" className="system-button-ghost mx-auto block px-3 py-1 text-xs" disabled={msgs.isFetchingNextPage}
            onClick={() => { stick.current = false; void msgs.fetchNextPage() }}>{t('social.chat.older')}</button>
        )}
        {msgs.isLoading && <SkeletonList rows={3} card={false} />}
        {items.map((m, i) => {
          const mine = m.senderId === me?.id
          return (
            <div key={m.id}>
              {needsDivider(items[i - 1], m) && (
                <p className="py-2 text-center text-[11px] text-slate-500">{new Date(m.sentAt).toLocaleString(i18n.language, { dateStyle: 'medium', timeStyle: 'short' })}</p>
              )}
              <div className={`group flex items-end gap-1 ${mine ? 'justify-end' : 'justify-start'}`}>
                {!mine && !m.removed && (
                  <button type="button" className="order-2 text-xs text-slate-600 opacity-60 hover:text-red-300 group-hover:opacity-100" title={t('social.chat.report')}
                    aria-label={t('social.chat.report')} onClick={() => setReport(m)}><Glyph e="⚑" /></button>
                )}
                <p className={`max-w-[80%] rounded-lg px-3 py-1.5 text-sm break-words whitespace-pre-wrap ${m.removed ? 'italic text-slate-500 border border-slate-700'
                  : mine ? 'bg-sky-500/25 text-sky-50 border border-sky-400/40' : 'bg-slate-800/80 text-slate-100 border border-slate-700'}`}>
                  {m.removed ? t('social.chat.removed') : m.text}
                  <span className="ml-2 align-bottom text-[10px] text-slate-400">{new Date(m.sentAt).toLocaleTimeString(i18n.language, { hour: '2-digit', minute: '2-digit' })}</span>
                </p>
              </div>
              {m.id === seenId && <p className="text-right text-[10px] text-sky-300">{t('social.chat.seen')}</p>}
            </div>
          )
        })}
        {otherTyping && <p className="text-xs text-sky-300 italic">{t('social.chat.typingLong', { name: other?.userName })}</p>}
      </div>
      {conv.data && !conv.data.canSend
        ? <p className="text-center text-sm text-slate-400">{t('social.chat.cannotSend')}</p>
        : (
          <form className="flex gap-2" onSubmit={(e) => { e.preventDefault(); if (text.trim()) send.mutate(text.trim()) }}>
            <textarea className="system-input min-h-[2.75rem] flex-1 resize-none" rows={1} maxLength={max} value={text} placeholder={t('social.chat.placeholder')}
              aria-label={t('social.chat.placeholder')}
              onChange={(e) => { setText(e.target.value); sendTyping(id) }}
              onKeyDown={(e) => { if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); if (text.trim()) send.mutate(text.trim()) } }} />
            <button className="system-button" disabled={send.isPending || !text.trim()}>{t('social.chat.send')}</button>
          </form>
        )}
      {report && <ReportDialog message={report} reasons={info.data?.reportReasons ?? ['spam', 'harassment', 'other']} onClose={() => setReport(null)} />}
    </div>
  )
}

function ReportDialog({ message, reasons, onClose }: { message: Message; reasons: string[]; onClose: () => void }) {
  const { t } = useTranslation()
  const [reason, setReason] = useState(reasons[0])
  const [note, setNote] = useState('')
  const send = useMutation({
    mutationFn: () => chatApi.report(message.id, reason, note.trim() || null),
    onSuccess: () => { notify({ variant: 'success', title: t('social.chat.reported') }); onClose() },
  })
  return (
    <SystemWindow modal variant="warning" title={t('social.chat.reportTitle')} onClose={onClose}
      actions={<>
        <button type="button" className="system-button-ghost" onClick={onClose}>{t('common.cancel')}</button>
        <button type="button" className="system-button" disabled={send.isPending} onClick={() => send.mutate()}>{t('social.chat.reportSend')}</button>
      </>}>
      <div className="space-y-3 text-sm">
        <blockquote className="border-l-2 border-slate-600 pl-2 text-slate-300">{message.text}</blockquote>
        <fieldset className="space-y-1">
          <legend className="mb-1 text-xs text-slate-400">{t('social.chat.reason')}</legend>
          {reasons.map((r) => (
            <label key={r} className="flex items-center gap-2"><input type="radio" name="reason" checked={reason === r} onChange={() => setReason(r)} />{t(`social.chat.reasons.${r}`, { defaultValue: r })}</label>
          ))}
        </fieldset>
        <label className="block text-xs text-slate-400">{t('social.chat.note')}
          <textarea className="system-input mt-1" maxLength={500} value={note} onChange={(e) => setNote(e.target.value)} />
        </label>
        <p className="text-xs text-slate-500">{t('social.chat.reportHelp')}</p>
        {send.error && <p role="alert" className="text-red-300">{translateError(send.error)}</p>}
      </div>
    </SystemWindow>
  )
}
