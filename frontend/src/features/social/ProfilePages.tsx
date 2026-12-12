import { Glyph } from '../../system-ui/Glyph'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, Navigate, useParams } from 'react-router-dom'
import { ApiError } from '../../lib/apiError'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { EmptyState, SkeletonList } from '../../system-ui/states'
import { useAuthStore } from '../auth/authStore'
import { Avatar, RadarChart, STAT_ICONS } from '../progress/components'
import { useSourceName } from '../progress/hooks'
import { useRecordFormatter } from '../progress/ProfileSubPages'
import { loc } from '../training/types'
import { FeedList } from './FeedPage'
import { RelationButtons } from './FriendsPage'
import { PresenceDot, PresenceText, RankChip } from './components'
import { useCompare, useFriendAction, usePublicProfile } from './hooks'
import { profileUrl } from './logic'
import { QrCode } from './Qr'
import { socialApi } from './socialApi'
import type { CompareSide, Highlights } from './types'

/** D1 — another hunter's profile, as far as their visibility allows. */
export function UserProfilePage() {
  const { t, i18n } = useTranslation()
  const { userName = '' } = useParams()
  const me = useAuthStore((s) => s.user)
  const q = usePublicProfile(userName)
  const [qr, setQr] = useState(false)
  const [tab, setTab] = useState<'stats' | 'feed'>('stats')
  const block = useFriendAction(() => socialApi.block(q.data!.user.id), t('social.friends.blockedDone'))
  if (me && me.userName.toLowerCase() === userName.toLowerCase()) return <Navigate to="/profile" replace />
  if (q.isLoading) return <div className="mx-auto max-w-3xl"><SkeletonList rows={3} /></div>
  if (q.error || !q.data) {
    const missing = q.error instanceof ApiError && q.error.status === 404
    return <div className="mx-auto max-w-3xl"><EmptyState icon="❔" title={missing ? t('social.profile.notFound') : t('errors.generic')} action={{ to: '/friends', label: t('social.tabs.friends') }} /></div>
  }
  const p = q.data
  const u = p.user
  return (
    <div className="mx-auto max-w-3xl space-y-4">
      <SystemWindow title={t('social.profile.title')}>
        <div className="flex flex-wrap items-center gap-4">
          <span className="relative">
            <Avatar userId={u.id} hasAvatar={u.hasAvatar} name={u.userName} size="h-20 w-20" />
            <span className="absolute right-0 bottom-0"><PresenceDot userId={u.id} loaded={u.presence} /></span>
          </span>
          <div className="min-w-0 flex-1 space-y-1">
            <h1 className="flex items-center gap-2 text-xl font-bold text-sky-100">{u.userName} <RankChip rank={u.rank} /></h1>
            <p className="text-sm text-slate-300">{t('social.levelShort', { level: u.level })}{u.title ? ` · ${loc(u.title, i18n.language)}` : ''}</p>
            <p className="text-xs"><PresenceText userId={u.id} loaded={u.presence} /></p>
            <p className="text-xs text-slate-500">{t('progress.joined', { date: new Date(p.joinedAt).toLocaleDateString(i18n.language) })}</p>
          </div>
        </div>
        <div className="mt-3 flex flex-wrap gap-2">
          <RelationButtons user={u} requestId={p.friendRequestId} />
          {p.canMessage && u.relation !== 'friend' && <Link className="system-button px-3 py-1 text-sm" to={`/chat/with/${encodeURIComponent(u.userName)}`}>{t('social.chat.message')}</Link>}
          {p.visible && <Link className="system-button-ghost px-3 py-1 text-sm" to={`/u/${encodeURIComponent(u.userName)}/compare`}>{t('social.compare.button')}</Link>}
          {p.visible && <Link className="system-button-ghost px-3 py-1 text-sm" to={`/u/${encodeURIComponent(u.userName)}/character`}>{t('social.profile.character')}</Link>}
          <button type="button" className="system-button-ghost px-3 py-1 text-sm" onClick={() => setQr((v) => !v)}>QR</button>
          {u.relation !== 'blocked' && (
            <button type="button" className="system-button-ghost px-3 py-1 text-sm text-red-300" disabled={block.isPending}
              onClick={() => { if (window.confirm(t('social.friends.blockConfirm', { name: u.userName }))) block.mutate(undefined) }}>{t('social.friends.block')}</button>
          )}
        </div>
        {qr && <div className="mt-3 flex justify-center"><QrCode value={profileUrl(u.userName)} label={u.userName} /></div>}
      </SystemWindow>

      {!p.visible
        ? <EmptyState icon="🔒" title={t(`social.profile.hidden.${p.visibility}`)} body={t('social.profile.hiddenBody')} />
        : <>
          <div className="flex gap-1" role="tablist">
            {(['stats', 'feed'] as const).map((k) => (
              <button key={k} type="button" role="tab" aria-selected={tab === k}
                className={`px-3 py-1.5 text-sm tracking-wider uppercase ${tab === k ? 'border-b-2 border-sky-400 text-sky-200' : 'text-slate-400'}`}
                onClick={() => setTab(k)}>{t(`social.profile.tabs.${k}`)}</button>
            ))}
          </div>
          {tab === 'stats' ? <>
            {p.bio && <SystemWindow title={t('progress.about')}><p className="text-sm whitespace-pre-wrap">{p.bio}</p></SystemWindow>}
            {p.highlights && <HighlightsGrid h={p.highlights} records={p.records} />}
            {p.stats && (
              <SystemWindow title={t('progress.stats')}>
                <RadarChart values={Object.fromEntries(p.stats.map((s) => [s.code, s.total]))} />
              </SystemWindow>
            )}
          </> : <FeedList user={u.userName} />}
        </>}
    </div>
  )
}

function HighlightsGrid({ h, records }: { h: Highlights; records?: number }) {
  const { t } = useTranslation()
  const cells: [string, number][] = [
    [t('social.highlights.workouts'), h.totalWorkouts], [t('social.highlights.minutes'), h.totalMinutes],
    [t('social.highlights.streak'), h.currentStreak], [t('social.highlights.longest'), h.longestStreak],
  ]
  if (records !== undefined) cells.push([t('social.highlights.records'), records])
  return (
    <div className="grid grid-cols-2 gap-2 sm:grid-cols-5">
      {cells.map(([k, v]) => <div key={k} className="system-card text-center"><p className="text-xs text-slate-400">{k}</p><p className="text-lg font-bold text-sky-100">{v}</p></div>)}
    </div>
  )
}

/** L1 — me and a friend side by side: stats, derived values, highlights and shared records. */
export function ComparePage() {
  const { t } = useTranslation()
  const { userName = '' } = useParams()
  const q = useCompare(userName)
  const name = useSourceName()
  const fmt = useRecordFormatter()
  if (q.isLoading) return <div className="mx-auto max-w-3xl"><SkeletonList rows={4} /></div>
  if (!q.data) return <div className="mx-auto max-w-3xl"><EmptyState icon="🔒" title={t('social.compare.unavailable')} action={{ to: `/u/${encodeURIComponent(userName)}`, label: t('common.back') }} /></div>
  const { me, them, records } = q.data
  const val = (s: CompareSide, code: string) => s.stats.find((x) => x.code === code)?.total ?? 0
  return (
    <div className="mx-auto max-w-3xl space-y-4">
      <Link to={`/u/${encodeURIComponent(userName)}`} className="text-sm text-sky-300">← {them.user.userName}</Link>
      <SystemWindow title={t('social.compare.title', { name: them.user.userName })} className="max-w-none!">
        <div className="grid grid-cols-[1fr_auto_1fr] items-center gap-2 text-center">
          <SideHead side={me} />
          <span className="text-xl font-bold text-slate-500">VS</span>
          <SideHead side={them} />
        </div>
        <RadarChart values={Object.fromEntries(me.stats.map((s) => [s.code, s.total]))} previous={Object.fromEntries(them.stats.map((s) => [s.code, s.total]))} />
        <p className="text-center text-xs text-slate-400">{t('social.compare.legend', { name: them.user.userName })}</p>
      </SystemWindow>
      <section className="system-card" aria-label={t('progress.stats')}>
        <table className="w-full text-sm">
          <tbody>
            {me.stats.map((s) => {
              const a = s.total, b = val(them, s.code)
              return (
                <tr key={s.code} className="border-t border-slate-800">
                  <td className={`py-1.5 text-right font-bold ${a > b ? 'text-emerald-300' : 'text-slate-300'}`}>{a}</td>
                  <td className="px-2 py-1.5 text-center text-xs text-slate-400"><Glyph e={STAT_ICONS[s.code]} /> {t(`progress.statNames.${s.code}`)}</td>
                  <td className={`py-1.5 font-bold ${b > a ? 'text-emerald-300' : 'text-slate-300'}`}>{b}</td>
                </tr>
              )
            })}
            {[['workouts', 'totalWorkouts'], ['minutes', 'totalMinutes'], ['streak', 'currentStreak'], ['longest', 'longestStreak']].map(([k, f]) => {
              const a = me.highlights[f as keyof Highlights], b = them.highlights[f as keyof Highlights]
              return (
                <tr key={k} className="border-t border-slate-800">
                  <td className={`py-1.5 text-right font-bold ${a > b ? 'text-emerald-300' : 'text-slate-300'}`}>{a}</td>
                  <td className="px-2 py-1.5 text-center text-xs text-slate-400">{t(`social.highlights.${k}`)}</td>
                  <td className={`py-1.5 font-bold ${b > a ? 'text-emerald-300' : 'text-slate-300'}`}>{b}</td>
                </tr>
              )
            })}
          </tbody>
        </table>
      </section>
      {records.length > 0 && (
        <SystemWindow title={t('social.compare.records')} className="max-w-none!">
          <ul className="divide-y divide-slate-800 text-sm">
            {records.map((r) => (
              <li key={`${r.sourceId}-${r.type}`} className="grid grid-cols-[1fr_auto_1fr] items-center gap-2 py-1.5">
                <span className="text-right font-bold text-amber-200">{r.mine != null ? fmt(r.type, r.mine) : '—'}</span>
                <span className="text-center text-xs text-slate-400">{name(r.kind, r.sourceId)}<br />{t(`progress.records.types.${r.type}`)}</span>
                <span className="font-bold text-amber-200">{r.theirs != null ? fmt(r.type, r.theirs) : '—'}</span>
              </li>
            ))}
          </ul>
        </SystemWindow>
      )}
    </div>
  )
}

function SideHead({ side }: { side: CompareSide }) {
  const { t } = useTranslation()
  const u = side.user
  return (
    <div className="flex flex-col items-center gap-1">
      <Avatar userId={u.id} hasAvatar={u.hasAvatar} name={u.userName} size="h-14 w-14" />
      <p className="flex items-center gap-1 font-semibold text-sky-100">{u.userName} <RankChip rank={u.rank} /></p>
      <p className="text-xs text-slate-400">{t('social.levelShort', { level: u.level })}</p>
    </div>
  )
}
