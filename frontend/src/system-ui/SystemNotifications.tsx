import { useEffect } from 'react'
import { useTranslation } from 'react-i18next'
import { useNotificationStore, type SystemNotification } from './notificationStore'

const border: Record<SystemNotification['variant'], string> = {
  info: 'border-sky-400/70 text-sky-200',
  success: 'border-emerald-400/70 text-emerald-200',
  warning: 'border-amber-400/70 text-amber-200',
  danger: 'border-red-400/70 text-red-200',
}

function Toast({ item }: { item: SystemNotification }) {
  const dismiss = useNotificationStore((s) => s.dismiss)
  const { t } = useTranslation()

  useEffect(() => {
    if (!item.duration) return
    const timer = setTimeout(() => dismiss(item.id), item.duration)
    return () => clearTimeout(timer)
  }, [item, dismiss])

  return (
    <div
      role="status"
      className={`animate-system-toast pointer-events-auto w-full max-w-sm rounded-sm border bg-[#071226]/95 px-4 py-3 shadow-[0_0_24px_color-mix(in_srgb,var(--glow)_20%,transparent)] backdrop-blur ${border[item.variant]}`}
    >
      <div className="flex items-start justify-between gap-3">
        <div>
          <p className="text-sm font-bold tracking-[0.15em] uppercase">[{item.title}]</p>
          {item.message && <p className="mt-1 whitespace-pre-line text-sm text-slate-200">{item.message}</p>}
        </div>
        <button type="button" aria-label={t('common.close')} className="text-slate-400 hover:text-slate-100" onClick={() => dismiss(item.id)}>
          ×
        </button>
      </div>
    </div>
  )
}

/** Renders queued System notifications at the top of the screen. Mount once in the app shell. */
export function SystemNotifications() {
  const items = useNotificationStore((s) => s.items)
  return (
    <div aria-live="polite" className="pointer-events-none fixed inset-x-0 top-3 z-[60] flex flex-col items-center gap-2 px-3">
      {items.map((i) => (
        <Toast key={i.id} item={i} />
      ))}
    </div>
  )
}
