import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { translateError } from '../../lib/apiError'

export function PageTitle({ children }: { children: ReactNode }) {
  return <h1 className="mb-4 text-xl font-bold tracking-[0.2em] text-sky-200 uppercase">{children}</h1>
}

export function Pager({ page, pageSize, total, onPage }: { page: number; pageSize: number; total: number; onPage: (p: number) => void }) {
  const { t } = useTranslation()
  const pages = Math.max(1, Math.ceil(total / pageSize))
  return (
    <div className="mt-3 flex items-center justify-end gap-3 text-sm">
      <button type="button" className="system-button-ghost px-2 py-1" disabled={page <= 1} onClick={() => onPage(page - 1)}>{t('common.previous')}</button>
      <span className="text-slate-400">{t('common.page', { page, total: pages })}</span>
      <button type="button" className="system-button-ghost px-2 py-1" disabled={page >= pages} onClick={() => onPage(page + 1)}>{t('common.next')}</button>
    </div>
  )
}

export function ErrorText({ error }: { error: unknown }) {
  useTranslation() // re-render on language change
  if (!error) return null
  return <p role="alert" className="text-sm text-red-300">{translateError(error)}</p>
}

export function Empty() {
  const { t } = useTranslation()
  return <p className="py-6 text-center text-slate-500">{t('common.empty')}</p>
}

export const tableClass = 'w-full text-left text-sm [&_td]:border-t [&_td]:border-slate-700/50 [&_td]:px-2 [&_td]:py-2 [&_th]:px-2 [&_th]:py-2 [&_th]:text-xs [&_th]:tracking-wider [&_th]:text-sky-300 [&_th]:uppercase'
