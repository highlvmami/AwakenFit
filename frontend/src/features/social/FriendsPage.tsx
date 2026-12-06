import { useQuery } from '@tanstack/react-query'
import { useCallback, useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate } from 'react-router-dom'
import { notify } from '../../system-ui/notificationStore'
import { EmptyState, SkeletonList } from '../../system-ui/states'
import { useAuthStore } from '../auth/authStore'
import { RewardLine } from './RewardLine'
import { SocialTabs, UserRow } from './components'
import { useFriendAction, useFriends, useInvite } from './hooks'
import { inviteUrl, parseScanned, profileUrl } from './logic'
import { canScan, QrCode, QrScanner } from './Qr'
import { SOCIAL_KEY } from './realtime'
import { socialApi } from './socialApi'
import type { UserCard } from './types'

/** D1 — friends, requests, blocks, search, profile QR and the invite code (L7). */
export function FriendsPage() {
  const { t } = useTranslation()
  const q = useFriends()
  const d = q.data
  return (
    <div className="mx-auto max-w-3xl space-y-5">
      <SocialTabs />
      <Search />
      {q.isLoading && <SkeletonList rows={3} />}
      {d && <>
        {d.incoming.length > 0 && (
          <section className="space-y-2" aria-label={t('social.friends.incoming')}>
            <h2 className="text-sm tracking-widest text-amber-300 uppercase">{t('social.friends.incoming')} ({d.incoming.length})</h2>
            {d.incoming.map((r) => <UserRow key={r.id} user={r.user}><RequestButtons user={r.user} requestId={r.id} /></UserRow>)}
          </section>
        )}
        <section className="space-y-2" aria-label={t('social.friends.title')}>
          <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('social.friends.title')} ({d.friends.length}/{d.maxFriends})</h2>
          {d.friends.length === 0
            ? <EmptyState icon="🤝" title={t('social.friends.empty')} body={t('social.friends.emptyBody')} />
            : d.friends.map((f) => <UserRow key={f.user.id} user={f.user}><FriendButtons user={f.user} /></UserRow>)}
        </section>
        {d.outgoing.length > 0 && (
          <section className="space-y-2" aria-label={t('social.friends.outgoing')}>
            <h2 className="text-sm tracking-widest text-slate-400 uppercase">{t('social.friends.outgoing')}</h2>
            {d.outgoing.map((r) => <UserRow key={r.id} user={r.user}><CancelButton user={r.user} /></UserRow>)}
          </section>
        )}
        {d.blocked.length > 0 && (
          <details className="system-card">
            <summary className="cursor-pointer text-sm text-slate-300">{t('social.friends.blocked')} ({d.blocked.length})</summary>
            <div className="mt-2 space-y-2">{d.blocked.map((u) => <UserRow key={u.id} user={u}><UnblockButton user={u} /></UserRow>)}</div>
          </details>
        )}
      </>}
      <div className="grid gap-4 md:grid-cols-2">
        <InviteCard />
        <MyQr />
      </div>
    </div>
  )
}

function Search() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const [text, setText] = useState('')
  const [term, setTerm] = useState('')
  const [scan, setScan] = useState(false)
  useEffect(() => { const h = window.setTimeout(() => setTerm(text.trim()), 300); return () => window.clearTimeout(h) }, [text])
  const q = useQuery({ queryKey: [...SOCIAL_KEY, 'search', term], queryFn: () => socialApi.search(term), enabled: term.length >= 2 })
  const scanned = useCallback((raw: string) => {
    setScan(false)
    const r = parseScanned(raw)
    if (!r) { notify({ variant: 'warning', title: t('social.qr.unknown') }); return }
    navigate(r.kind === 'profile' ? `/u/${encodeURIComponent(r.userName)}` : `/join/${r.code}`)
  }, [navigate, t])
  return (
    <section className="space-y-2" aria-label={t('social.search.title')}>
      <div className="flex gap-2">
        <input className="system-input flex-1" type="search" placeholder={t('social.search.placeholder')} value={text} onChange={(e) => setText(e.target.value)}
          aria-label={t('social.search.title')} />
        {canScan() && <button type="button" className="system-button-ghost" onClick={() => setScan(true)}>{t('social.qr.scan')}</button>}
      </div>
      {term.length >= 2 && q.data && (q.data.length === 0
        ? <p className="text-sm text-slate-500">{t('social.search.none')}</p>
        : q.data.map((u) => <UserRow key={u.id} user={u}><RelationButtons user={u} /></UserRow>))}
      {scan && <QrScanner onResult={scanned} onClose={() => setScan(false)} />}
    </section>
  )
}

/** The right button for any relation; used in search results and on profiles. */
export function RelationButtons({ user, requestId }: { user: UserCard; requestId?: string | null }) {
  switch (user.relation) {
    case 'friend': return <FriendButtons user={user} />
    case 'incoming': return requestId ? <RequestButtons user={user} requestId={requestId} /> : null
    case 'outgoing': return <CancelButton user={user} />
    case 'blocked': return <UnblockButton user={user} />
    case 'none': return <AddButton user={user} />
    default: return null
  }
}

function AddButton({ user }: { user: UserCard }) {
  const { t } = useTranslation()
  const add = useFriendAction(() => socialApi.request(user.userName), t('social.friends.requestSent'))
  return <button type="button" className="system-button px-3 py-1 text-sm" disabled={add.isPending} onClick={() => add.mutate(undefined)}>{t('social.friends.add')}</button>
}

function RequestButtons({ user, requestId }: { user: UserCard; requestId: string }) {
  const { t } = useTranslation()
  const accept = useFriendAction(() => socialApi.accept(requestId), t('social.friends.accepted'))
  const decline = useFriendAction(() => socialApi.remove(user.id))
  return <>
    <button type="button" className="system-button px-3 py-1 text-sm" disabled={accept.isPending} onClick={() => accept.mutate(undefined)}>{t('social.friends.accept')}</button>
    <button type="button" className="system-button-ghost px-3 py-1 text-sm" disabled={decline.isPending} onClick={() => decline.mutate(undefined)}>{t('social.friends.decline')}</button>
  </>
}

function FriendButtons({ user }: { user: UserCard }) {
  const { t } = useTranslation()
  const remove = useFriendAction(() => socialApi.remove(user.id), t('social.friends.removed'))
  return <>
    <Link to={`/chat/with/${encodeURIComponent(user.userName)}`} className="system-button px-3 py-1 text-sm">{t('social.chat.message')}</Link>
    <button type="button" className="system-button-ghost px-2 py-1 text-xs" disabled={remove.isPending}
      onClick={() => { if (window.confirm(t('social.friends.removeConfirm', { name: user.userName }))) remove.mutate(undefined) }}>{t('social.friends.remove')}</button>
  </>
}

function CancelButton({ user }: { user: UserCard }) {
  const { t } = useTranslation()
  const cancel = useFriendAction(() => socialApi.remove(user.id))
  return <button type="button" className="system-button-ghost px-3 py-1 text-sm" disabled={cancel.isPending} onClick={() => cancel.mutate(undefined)}>{t('social.friends.cancel')}</button>
}

function UnblockButton({ user }: { user: UserCard }) {
  const { t } = useTranslation()
  const unblock = useFriendAction(() => socialApi.unblock(user.id))
  return <button type="button" className="system-button-ghost px-3 py-1 text-sm" disabled={unblock.isPending} onClick={() => unblock.mutate(undefined)}>{t('social.friends.unblock')}</button>
}

async function shareOrCopy(url: string, title: string, copied: string) {
  if (navigator.share) {
    try { await navigator.share({ title, url }); return } catch { /* cancelled */ }
  }
  await navigator.clipboard?.writeText(url).catch(() => undefined)
  notify({ variant: 'success', title: copied })
}

/** L7 — my invite code, its link and QR, who joined with it and the rewards. */
function InviteCard() {
  const { t } = useTranslation()
  const q = useInvite()
  const d = q.data
  if (!d) return <SkeletonList rows={1} />
  const url = inviteUrl(d.code)
  return (
    <section className="system-card space-y-3" aria-label={t('social.invite.title')}>
      <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('social.invite.title')}</h2>
      <div className="flex items-center gap-4">
        <QrCode value={url} size={120} label={t('social.invite.qr')} />
        <div className="space-y-2">
          <p className="font-mono text-2xl tracking-[0.3em] text-sky-100">{d.code}</p>
          <button type="button" className="system-button px-3 py-1 text-sm" onClick={() => void shareOrCopy(url, t('social.invite.shareTitle'), t('social.copied'))}>
            {t('social.invite.share')}
          </button>
        </div>
      </div>
      <p className="text-xs text-slate-300">{t('social.invite.rule', { level: d.rewardLevel })}</p>
      <p className="text-xs text-slate-400">{t('social.invite.you')} <RewardLine reward={d.inviterReward} /> · {t('social.invite.friend')} <RewardLine reward={d.inviteeReward} /></p>
      <p className="text-xs text-slate-500">{t('social.invite.count', { count: d.rewardedCount, max: d.maxRewarded })}</p>
      {d.invitedBy && <p className="text-xs text-slate-400">{t('social.invite.invitedBy', { name: d.invitedBy })}</p>}
      {d.invited.length > 0 && (
        <ul className="space-y-1 text-sm">
          {d.invited.map((u) => (
            <li key={u.userName} className="flex justify-between">
              <Link className="text-sky-200 hover:underline" to={`/u/${encodeURIComponent(u.userName)}`}>{u.userName}</Link>
              <span className={u.rewarded ? 'text-emerald-300' : 'text-slate-400'}>
                {u.rewarded ? t('social.invite.rewarded') : t('social.invite.progress', { level: u.level, target: d.rewardLevel })}
              </span>
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}

/** D1 — my profile link as QR, for adding friends face to face. */
function MyQr() {
  const { t } = useTranslation()
  const user = useAuthStore((s) => s.user)
  if (!user) return null
  const url = profileUrl(user.userName)
  return (
    <section className="system-card flex flex-col items-center gap-3 text-center" aria-label={t('social.qr.mine')}>
      <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('social.qr.mine')}</h2>
      <QrCode value={url} size={150} label={t('social.qr.mine')} />
      <p className="text-xs break-all text-slate-400">{url}</p>
      <button type="button" className="system-button-ghost px-3 py-1 text-sm" onClick={() => void shareOrCopy(url, user.userName, t('social.copied'))}>{t('social.qr.shareLink')}</button>
    </section>
  )
}
