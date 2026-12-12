import { useEffect, useId, useRef, type ReactNode } from 'react'

export type SystemVariant = 'info' | 'success' | 'warning' | 'danger'

const variantStyles: Record<SystemVariant, { border: string; title: string; glow: string }> = {
  info: { border: 'border-sky-400/80', title: 'text-sky-200', glow: 'shadow-[0_0_40px_color-mix(in_srgb,var(--glow)_33%,transparent)]' },
  success: { border: 'border-emerald-400/80', title: 'text-emerald-200', glow: 'shadow-[0_0_40px_#34d39955]' },
  warning: { border: 'border-amber-400/80', title: 'text-amber-200', glow: 'shadow-[0_0_40px_#fbbf2455]' },
  danger: { border: 'border-red-400/80', title: 'text-red-200', glow: 'shadow-[0_0_40px_#f8717155]' },
}

export interface SystemWindowProps {
  /** Shown as "[Title]" in the Solo Leveling style. */
  title: string
  children?: ReactNode
  variant?: SystemVariant
  /** Buttons rendered at the bottom. */
  actions?: ReactNode
  /** Modal windows dim the page and trap attention; inline windows sit in the layout. */
  modal?: boolean
  /** Called on Escape / backdrop click. Omit to make the window non-dismissable (e.g. forced update). */
  onClose?: () => void
  className?: string
}

/**
 * A1 — the shared "System" hologram window used for every important event
 * ([Quest Completed], [Level Up], [Update Detected], [Maintenance]...).
 */
export function SystemWindow({ title, children, variant = 'info', actions, modal = false, onClose, className = '' }: SystemWindowProps) {
  const titleId = useId()
  const ref = useRef<HTMLDivElement>(null)
  const style = variantStyles[variant]
  // Kept in a ref so a new onClose on every render does not re-run the focus effect (it would steal focus from inputs).
  const closeRef = useRef(onClose)
  useEffect(() => { closeRef.current = onClose })

  useEffect(() => {
    if (!modal) return
    // M10 — keyboard: focus moves into the window, Tab stays inside it, Escape closes, focus returns afterwards.
    const previous = document.activeElement as HTMLElement | null
    ref.current?.focus()
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape' && closeRef.current) { closeRef.current(); return }
      if (e.key !== 'Tab' || !ref.current) return
      const focusable = [...ref.current.querySelectorAll<HTMLElement>('a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])')]
      if (focusable.length === 0) { e.preventDefault(); return }
      const first = focusable[0], last = focusable[focusable.length - 1]
      if (e.shiftKey && (document.activeElement === first || document.activeElement === ref.current)) { e.preventDefault(); last.focus() }
      else if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus() }
    }
    window.addEventListener('keydown', onKey)
    return () => {
      window.removeEventListener('keydown', onKey)
      if (previous && document.contains(previous)) previous.focus()
    }
  }, [modal])

  const panel = (
    <div
      ref={ref}
      role={modal ? 'dialog' : 'region'}
      aria-modal={modal || undefined}
      aria-labelledby={titleId}
      tabIndex={modal ? -1 : undefined}
      data-variant={variant}
      className={`system-scanline animate-system-open relative w-full max-w-md overflow-hidden rounded-sm border-2 ${style.border} ${style.glow} bg-[linear-gradient(to_bottom,color-mix(in_srgb,var(--bg-glow)_92%,transparent),color-mix(in_srgb,var(--bg-base)_95%,transparent))] p-5 text-slate-100 backdrop-blur ${className}`}
    >
      <span aria-hidden className={`pointer-events-none absolute top-0 left-0 h-3 w-3 border-t-2 border-l-2 ${style.border}`} />
      <span aria-hidden className={`pointer-events-none absolute top-0 right-0 h-3 w-3 border-t-2 border-r-2 ${style.border}`} />
      <span aria-hidden className={`pointer-events-none absolute bottom-0 left-0 h-3 w-3 border-b-2 border-l-2 ${style.border}`} />
      <span aria-hidden className={`pointer-events-none absolute right-0 bottom-0 h-3 w-3 border-r-2 border-b-2 ${style.border}`} />

      {onClose && (
        <button type="button" aria-label="×" onClick={onClose}
          className="absolute top-1.5 right-2 z-10 rounded px-2 text-xl leading-none text-slate-400 hover:text-white">×</button>
      )}
      <h2 id={titleId} className={`mb-3 text-center text-lg font-bold tracking-[0.2em] uppercase ${style.title}`}>
        [{title}]
      </h2>
      <div className="space-y-2 text-[15px] leading-relaxed text-slate-200">{children}</div>
      {actions && <div className="mt-5 flex flex-wrap justify-center gap-3">{actions}</div>}
    </div>
  )

  if (!modal) return panel

  return (
    <div
      className="fixed inset-0 z-50 flex items-center justify-center bg-black/70 p-4"
      onMouseDown={(e) => {
        if (e.target === e.currentTarget) onClose?.()
      }}
    >
      {panel}
    </div>
  )
}
