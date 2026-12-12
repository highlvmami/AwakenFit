import { Glyph } from '../../system-ui/Glyph'
import { useInfiniteQuery, useMutation, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate } from 'react-router-dom'
import { translateError } from '../../lib/apiError'
import { notify } from '../../system-ui/notificationStore'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { EmptyState, SkeletonList } from '../../system-ui/states'
import { SocialTabs } from '../social/components'
import { NOTIFICATIONS_KEY } from '../social/realtime'
import { useNotificationPrefs } from './hooks'
import { notificationsApi } from './notificationsApi'
import { disableWebPush, enableWebPush, pushSupported, webPushActive } from './push'
import { isNative } from '../../app/config'
import type { AppNotification, NotificationPreferences } from './types'

export const TYPE_ICONS: Record<string, string> = {
  'streak-danger': '🔥', penalty: '⛓️', 'new-boss': '👹', 'friend-request': '🤝', 'friend-accepted': '🛡️', message: '💬', reaction: '🎉',
  event: '⚡', reminder: '⏰', 'weekly-summary': '📊', 'invite-reward': '🎁', challenge: '⚔️', raid: '🐉', system: '📢',
}

/** G2 — the notification center. */
export function NotificationsPage() {
  const { t, i18n } = useTranslation()
  const qc = useQueryClient()
  const navigate = useNavigate()
  const q = useInfiniteQuery({
    queryKey: [...NOTIFICATIONS_KEY, 'list'],
    queryFn: ({ pageParam }) => notificationsApi.list(pageParam),
    initialPageParam: 1,
    getNextPageParam: (last, all) => (last.hasMore ? all.length + 1 : undefined),
  })
  const readAll = useMutation({ mutationFn: () => notificationsApi.read(), onSuccess: () => void qc.invalidateQueries({ queryKey: NOTIFICATIONS_KEY }) })
  const open = async (n: AppNotification) => {
    if (!n.read) { await notificationsApi.read([n.id]).catch(() => undefined); void qc.invalidateQueries({ queryKey: NOTIFICATIONS_KEY }) }
    if (n.link) navigate(n.link)
  }
  const items = q.data?.pages.flatMap((p) => p.items) ?? []
  const unread = q.data?.pages[0]?.unread ?? 0
  return (
    <div className="mx-auto max-w-3xl space-y-3">
      <SocialTabs />
      <div className="flex items-center justify-between gap-2">
        <Link to="/settings/notifications" className="text-sm text-sky-300 underline">{t('notifications.settings.title')}</Link>
        <button type="button" className="system-button-ghost px-3 py-1 text-sm" disabled={!unread || readAll.isPending} onClick={() => readAll.mutate()}>{t('notifications.readAll')}</button>
      </div>
      {q.isLoading && <SkeletonList rows={4} />}
      {!q.isLoading && !items.length && <EmptyState icon="🔔" title={t('notifications.empty')} />}
      <ul className="space-y-2">
        {items.map((n) => (
          <li key={n.id}>
            <button type="button" onClick={() => void open(n)}
              className={`system-card flex w-full items-start gap-3 text-left ${n.read ? 'opacity-70' : 'border-sky-400/60'}`}>
              <span aria-hidden className="text-xl"><Glyph e={TYPE_ICONS[n.type] ?? '📢'} /></span>
              <span className="min-w-0 flex-1">
                <span className="block font-semibold tracking-wide text-sky-100">{n.title}</span>
                <span className="block text-sm text-slate-300">{n.body}</span>
                <span className="block text-[11px] text-slate-500">{new Date(n.createdAt).toLocaleString(i18n.language, { dateStyle: 'medium', timeStyle: 'short' })}</span>
              </span>
              {!n.read && <span className="mt-1 h-2 w-2 rounded-full bg-sky-400" aria-label={t('notifications.unread')} />}
            </button>
          </li>
        ))}
      </ul>
      {q.hasNextPage && <button type="button" className="system-button-ghost w-full" onClick={() => void q.fetchNextPage()}>{t('social.feed.more')}</button>}
    </div>
  )
}

const HOURS = Array.from({ length: 24 }, (_, h) => h)
const hourLabel = (h: number) => `${String(h).padStart(2, '0')}:00`

/** G2 / N1 / N2 — which notifications, quiet hours, the smart reminder and push on this device. */
export function NotificationSettingsPage() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const q = useNotificationPrefs()
  const [form, setForm] = useState<NotificationPreferences | null>(null)
  const [push, setPush] = useState<boolean | null>(null)
  useEffect(() => { if (q.data) setForm(q.data.preferences) }, [q.data])
  useEffect(() => { void webPushActive().then(setPush) }, [])
  const save = useMutation({
    mutationFn: (p: NotificationPreferences) => notificationsApi.savePrefs(p),
    onSuccess: (d) => { qc.setQueryData([...NOTIFICATIONS_KEY, 'prefs'], d); notify({ variant: 'success', title: t('common.saved') }) },
    onError: (e) => notify({ variant: 'danger', title: translateError(e) }, 'danger'),
  })
  const togglePush = useMutation({
    mutationFn: async (on: boolean) => {
      if (!on) { await disableWebPush(); return false }
      const key = q.data?.vapidPublicKey
      if (!key) throw new Error('no key')
      const ok = await enableWebPush(key)
      if (!ok) notify({ variant: 'warning', title: t('notifications.settings.pushDenied') })
      return ok
    },
    onSuccess: setPush,
    onError: () => notify({ variant: 'danger', title: t('notifications.settings.pushError') }, 'danger'),
  })
  if (!form || !q.data) return <div className="mx-auto max-w-2xl"><SkeletonList rows={3} /></div>
  const d = q.data
  const set = (p: Partial<NotificationPreferences>) => setForm({ ...form, ...p })
  const toggleType = (type: string) => set({ muted: form.muted.includes(type) ? form.muted.filter((m) => m !== type) : [...form.muted, type] })
  return (
    <div className="mx-auto max-w-2xl space-y-4">
      <Link to="/notifications" className="text-sm text-sky-300">← {t('social.tabs.notifications')}</Link>
      <SystemWindow title={t('notifications.settings.title')}>
        <form className="space-y-5 text-sm" onSubmit={(e) => { e.preventDefault(); save.mutate(form) }}>
          <fieldset className="space-y-1">
            <legend className="mb-2 text-xs tracking-widest text-sky-300 uppercase">{t('notifications.settings.types')}</legend>
            <div className="grid gap-1 sm:grid-cols-2">
              {d.types.map((type) => (
                <label key={type} className="flex items-center gap-2">
                  <input type="checkbox" checked={!form.muted.includes(type)} onChange={() => toggleType(type)} />
                  <span aria-hidden>{TYPE_ICONS[type]}</span>{t(`notifications.types.${type}`)}
                </label>
              ))}
            </div>
          </fieldset>
          <fieldset className="space-y-2">
            <legend className="mb-2 text-xs tracking-widest text-sky-300 uppercase">{t('notifications.settings.quiet')}</legend>
            <label className="flex items-center gap-2"><input type="checkbox" checked={form.quietHours} onChange={(e) => set({ quietHours: e.target.checked })} />{t('notifications.settings.quietOn')}</label>
            {form.quietHours && (
              <div className="flex flex-wrap items-center gap-2">
                <select className="system-input w-auto" value={form.quietFrom} aria-label={t('notifications.settings.from')} onChange={(e) => set({ quietFrom: Number(e.target.value) })}>
                  {HOURS.map((h) => <option key={h} value={h}>{hourLabel(h)}</option>)}
                </select>
                <span>→</span>
                <select className="system-input w-auto" value={form.quietUntil} aria-label={t('notifications.settings.until')} onChange={(e) => set({ quietUntil: Number(e.target.value) })}>
                  {HOURS.map((h) => <option key={h} value={h}>{hourLabel(h)}</option>)}
                </select>
              </div>
            )}
            <p className="text-xs text-slate-400">{t('notifications.settings.quietHelp')}</p>
          </fieldset>
          <fieldset className="space-y-2">
            <legend className="mb-2 text-xs tracking-widest text-sky-300 uppercase">{t('notifications.settings.reminder')}</legend>
            {(['Smart', 'Fixed', 'Off'] as const).map((m) => (
              <label key={m} className="flex items-center gap-2"><input type="radio" name="reminder" checked={form.reminder === m} onChange={() => set({ reminder: m })} />{t(`notifications.settings.reminderModes.${m}`)}</label>
            ))}
            {form.reminder === 'Fixed' && (
              <select className="system-input w-auto" value={form.reminderHour} aria-label={t('notifications.settings.reminderHour')} onChange={(e) => set({ reminderHour: Number(e.target.value) })}>
                {HOURS.map((h) => <option key={h} value={h}>{hourLabel(h)}</option>)}
              </select>
            )}
            {form.reminder === 'Smart' && (
              <p className="text-xs text-slate-400">
                {d.habitHour != null
                  ? t('notifications.settings.smartHabit', { habit: hourLabel(d.habitHour), at: hourLabel(d.reminderHour) })
                  : t('notifications.settings.smartNoHabit', { at: hourLabel(d.reminderHour) })}
              </p>
            )}
            <p className="text-xs text-slate-400">{t('notifications.settings.streakHelp', { hour: hourLabel(d.streakWarningHour) })}</p>
          </fieldset>
          <fieldset className="space-y-2">
            <legend className="mb-2 text-xs tracking-widest text-sky-300 uppercase">{t('notifications.settings.delivery')}</legend>
            <label className="flex items-center gap-2"><input type="checkbox" checked={form.push} onChange={(e) => set({ push: e.target.checked })} />{t('notifications.settings.pushAccount')}</label>
            {isNative()
              ? <p className="text-xs text-slate-400">{t('notifications.settings.native')}</p>
              : pushSupported() && d.vapidPublicKey
                ? (
                  <label className="flex items-center gap-2">
                    <input type="checkbox" checked={!!push} disabled={push === null || togglePush.isPending} onChange={(e) => togglePush.mutate(e.target.checked)} />
                    {t('notifications.settings.pushDevice')}
                  </label>
                )
                : <p className="text-xs text-slate-500">{t('notifications.settings.pushUnsupported')}</p>}
          </fieldset>
          <button className="system-button" disabled={save.isPending}>{t('common.save')}</button>
        </form>
      </SystemWindow>
    </div>
  )
}
