import { EmptyArt } from '../design/EmptyArt'
import { Glyph } from './Glyph'
import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'

/** M2 — shimmering placeholder block. */
export function Skeleton({ className = 'h-4 w-full' }: { className?: string }) {
  return <span className={`skeleton block ${className}`} aria-hidden />
}

/** M2 — placeholder list while data loads; announced once to screen readers. */
export function SkeletonList({ rows = 4, card = true }: { rows?: number; card?: boolean }) {
  const { t } = useTranslation()
  return (
    <div role="status" aria-live="polite" className="space-y-2">
      <span className="sr-only">{t('common.loading')}</span>
      {Array.from({ length: rows }, (_, i) => (
        <div key={i} className={card ? 'system-card flex items-center gap-3' : 'flex items-center gap-3 py-2'}>
          <Skeleton className="h-9 w-9 shrink-0 rounded-full" />
          <div className="flex-1 space-y-2">
            <Skeleton className="h-3.5 w-2/5" />
            <Skeleton className="h-3 w-4/5" />
          </div>
        </div>
      ))}
    </div>
  )
}

/** M2 — grid of square placeholders (badge wall, pickers). */
export function SkeletonGrid({ cells = 10, className = 'grid grid-cols-3 gap-3 sm:grid-cols-5' }: { cells?: number; className?: string }) {
  const { t } = useTranslation()
  return (
    <div role="status" className={className}>
      <span className="sr-only">{t('common.loading')}</span>
      {Array.from({ length: cells }, (_, i) => <Skeleton key={i} className="h-24 w-full" />)}
    </div>
  )
}

/** M3 — themed empty state with an optional call to action. */
export function EmptyState({ icon = '🌀', title, body, action }: {
  icon?: string; title: string; body?: string; action?: { to: string; label: string } | { onClick: () => void; label: string }
}) {
  return (
    <div className="system-card flex flex-col items-center gap-2 py-8 text-center">
      <EmptyArt variant="empty" size={84} />
      <span className="-mt-1 text-2xl text-sky-300 drop-shadow-[0_0_10px_var(--glow)]" aria-hidden><Glyph e={icon} size="1em" /></span>
      <p className="font-semibold tracking-wide text-sky-100">{title}</p>
      {body && <p className="max-w-sm text-sm text-slate-400">{body}</p>}
      {action && ('to' in action
        ? <Link to={action.to} className="system-button mt-2">{action.label}</Link>
        : <button type="button" className="system-button mt-2" onClick={action.onClick}>{action.label}</button>)}
    </div>
  )
}

export function StateSwitch({ loading, empty, skeleton, emptyState, children }: {
  loading: boolean; empty: boolean; skeleton: ReactNode; emptyState: ReactNode; children: ReactNode
}) {
  if (loading) return <>{skeleton}</>
  if (empty) return <>{emptyState}</>
  return <>{children}</>
}
