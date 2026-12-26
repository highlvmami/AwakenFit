import { Glyph } from '../../system-ui/Glyph'
import { useMutation, useQueryClient, type InfiniteData } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { translateError } from '../../lib/apiError'
import { notify } from '../../system-ui/notificationStore'
import { EmptyState, SkeletonList } from '../../system-ui/states'
import { useAuthStore } from '../auth/authStore'
import { useSourceName } from '../progress/hooks'
import { useRecordFormatter } from '../progress/ProfileSubPages'
import { AuthImage } from '../training/components'
import { PresenceDot, RankChip, SocialTabs } from './components'
import { Avatar } from '../progress/components'
import { FEED_KEY, useFeed } from './hooks'
import { reactionIcon, toggleReaction } from './logic'
import { ShareCardButton, type ShareKind } from './ShareCard'
import { feedApi } from './socialApi'
import type { FeedItem, FeedPage as FeedPageData } from './types'

/** D6 — what my friends (and I) did lately. */
export function FeedPage() {
  const { t } = useTranslation()
  return (
    <div className="mx-auto max-w-3xl space-y-4">
      <SocialTabs />
      <p className="text-xs text-slate-400">{t('social.feed.help')} <Link to="/settings/privacy" className="text-sky-300 underline">{t('social.privacy.title')}</Link></p>
      <FeedList />
    </div>
  )
}

export function FeedList({ user }: { user?: string }) {
  const { t } = useTranslation()
  const q = useFeed(user)
  if (q.isLoading) return <SkeletonList rows={4} />
  const pages = q.data?.pages ?? []
  const items = pages.flatMap((p) => p.items)
  const reactions = pages[0]?.reactions ?? []
  if (!items.length) return <EmptyState icon="📜" title={t('social.feed.empty')} body={user ? undefined : t('social.feed.emptyBody')} action={user ? undefined : { to: '/friends', label: t('social.tabs.friends') }} />
  return (
    <div className="space-y-3">
      {items.map((i) => <FeedCard key={i.id} item={i} reactions={reactions} feedKey={[...FEED_KEY, user ?? '']} />)}
      {q.hasNextPage && (
        <button type="button" className="system-button-ghost w-full" disabled={q.isFetchingNextPage} onClick={() => void q.fetchNextPage()}>{t('social.feed.more')}</button>
      )}
    </div>
  )
}

/** Human text for one feed item. */
export function useFeedText() {
  const { t, i18n } = useTranslation()
  const name = useSourceName()
  const fmt = useRecordFormatter()
  const en = i18n.language.startsWith('en')
  return (i: FeedItem): { icon: string; text: string } => {
    const d = i.data
    switch (i.kind) {
      case 'workout': return {
        icon: d.icon || '🏋️',
        text: t('social.feed.workout', { sport: en ? d.sportEn : d.sportTr, minutes: d.minutes, xp: d.xp }) + (d.km ? ` · ${d.km} km` : ''),
      }
      case 'record': return {
        icon: '🏆',
        text: t('social.feed.record', { count: Number(d.count), name: name(d.kind, d.sourceId), value: fmt(d.type, Number(d.value)) }),
      }
      case 'level': return { icon: '⬆️', text: t('social.feed.level', { level: d.level }) }
      case 'achievement': return { icon: d.icon || '🎖️', text: t(`social.feed.achievement.${d.kind}`, { name: en ? d.nameEn : d.nameTr, defaultValue: en ? d.nameEn : d.nameTr }) }
      case 'rank': return { icon: '🎖️', text: t('social.feed.rank', { rank: d.rank }) }
      case 'boss': return { icon: d.icon || '👹', text: t('social.feed.boss', { boss: en ? d.nameEn : d.nameTr }) }
      default: return { icon: '•', text: i.kind }
    }
  }
}

function FeedCard({ item, reactions, feedKey }: { item: FeedItem; reactions: string[]; feedKey: readonly unknown[] }) {
  const { t, i18n } = useTranslation()
  const me = useAuthStore((s) => s.user)
  const qc = useQueryClient()
  const text = useFeedText()(item)
  const mine = item.user.id === me?.id
  const replace = (next: FeedItem) => qc.setQueryData<InfiniteData<FeedPageData>>(feedKey, (d) => d && {
    ...d, pages: d.pages.map((p) => ({ ...p, items: p.items.map((x) => (x.id === next.id ? next : x)) })),
  })
  const react = useMutation({
    mutationFn: (pick: string) => feedApi.react(item.id, item.myReaction === pick ? null : pick),
    onMutate: (pick) => {
      const r = toggleReaction(item.reactions, item.myReaction, pick)
      replace({ ...item, reactions: r.counts, myReaction: r.mine })
    },
    onSuccess: replace,
    onError: (e) => { replace(item); notify({ variant: 'danger', title: translateError(e) }, 'danger') },
  })
  const photo = useMutation({ mutationFn: (share: boolean) => feedApi.sharePhoto(item.id, share), onSuccess: replace })
  return (
    <article className="system-card space-y-2">
      <header className="flex items-center gap-2">
        <Link to={`/u/${encodeURIComponent(item.user.userName)}`} className="relative shrink-0">
          <Avatar userId={item.user.id} hasAvatar={item.user.hasAvatar} name={item.user.userName} size="h-9 w-9" />
          <span className="absolute -right-0.5 -bottom-0.5"><PresenceDot userId={item.user.id} loaded={item.user.presence} /></span>
        </Link>
        <div className="min-w-0 flex-1">
          <Link to={`/u/${encodeURIComponent(item.user.userName)}`} className="flex items-center gap-2 text-sm font-semibold text-sky-100 hover:underline">
            {item.user.userName}<RankChip rank={item.user.rank} />
            <span className="text-xs font-normal text-slate-400">{t('social.levelShort', { level: item.user.level })}</span>
          </Link>
          <p className="text-[11px] text-slate-500">{new Date(item.createdAt).toLocaleString(i18n.language, { dateStyle: 'medium', timeStyle: 'short' })}</p>
        </div>
      </header>
      <div className="space-y-2">
        <p className="text-sm"><span aria-hidden className="mr-2 text-lg"><Glyph e={text.icon} /></span>{text.text}</p>
        {item.photoId && <AuthImage path={`/api/photos/${item.photoId}`} alt={t('training.photo.preview')} className="max-h-72 rounded-sm border border-sky-400/30" />}
        <div className="flex flex-wrap items-center gap-1">
          {reactions.map((r) => {
            const n = item.reactions[r] ?? 0
            const on = item.myReaction === r
            return (
              <button key={r} type="button" disabled={mine} aria-pressed={on} title={t(`social.reactions.${r}`, { defaultValue: r })}
                className={`rounded-full border px-2 py-0.5 text-sm transition ${on ? 'border-sky-400 bg-sky-400/20' : 'border-slate-700 hover:border-sky-400/60'} disabled:cursor-default`}
                onClick={() => react.mutate(r)}>
                <span aria-hidden><Glyph e={reactionIcon(r)} /></span>{n > 0 && <span className="ml-1 text-xs">{n}</span>}
                <span className="sr-only">{t(`social.reactions.${r}`, { defaultValue: r })}</span>
              </button>
            )
          })}
          {mine && (
            <span className="ml-auto flex items-center gap-2">
              {item.canSharePhoto && (
                <label className="flex items-center gap-1 text-xs text-slate-400">
                  <input type="checkbox" checked={item.photoShared} disabled={photo.isPending} onChange={(e) => photo.mutate(e.target.checked)} />
                  {t('social.feed.sharePhoto')}
                </label>
              )}
              {item.kind !== 'workout' && <ShareCardButton kind={item.kind as ShareKind} detail={text.text} className="system-button-ghost px-2 py-0.5 text-xs" />}
            </span>
          )}
        </div>
      </div>
    </article>
  )
}
