import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { adminApi } from './adminApi'
import { Empty, ErrorText, PageTitle, Pager, tableClass } from './shared'

/** O4 — errors captured from the API and reported by clients (already scrubbed of secrets). */
export function AdminErrors() {
  const { t, i18n } = useTranslation()
  const [source, setSource] = useState('')
  const [page, setPage] = useState(1)
  const q = useQuery({ queryKey: ['admin', 'errors', source, page], queryFn: () => adminApi.errors({ source: source || undefined, page }) })

  return (
    <div>
      <PageTitle>{t('admin.errors')}</PageTitle>
      <label className="mb-3 flex items-center gap-2 text-sm">{t('admin.errorsTable.source')}
        <select className="rounded-sm border border-slate-600 bg-slate-950 px-2 py-1" value={source} onChange={(e) => { setSource(e.target.value); setPage(1) }}>
          <option value="">{t('admin.errorsTable.all')}</option>
          <option value="Backend">Backend</option>
          <option value="Frontend">Frontend</option>
        </select>
      </label>
      <ErrorText error={q.error} />
      <div className="system-card overflow-x-auto">
        <table className={tableClass}>
          <thead><tr><th>{t('admin.errorsTable.time')}</th><th>{t('admin.errorsTable.source')}</th><th>{t('admin.errorsTable.message')}</th><th>{t('admin.errorsTable.path')}</th></tr></thead>
          <tbody>
            {q.data?.items.map((e) => (
              <tr key={e.id}>
                <td className="whitespace-nowrap text-slate-400">{new Date(e.createdAt).toLocaleString(i18n.language)}</td>
                <td>{e.source}</td>
                <td className="max-w-lg">
                  <details>
                    <summary className="cursor-pointer">{e.message}</summary>
                    <pre className="mt-1 text-xs whitespace-pre-wrap text-slate-400">{e.stackTrace}</pre>
                    <p className="text-xs text-slate-500">{e.traceId} {e.appVersion} {e.userAgent}</p>
                  </details>
                </td>
                <td className="font-mono text-xs">{e.path}</td>
              </tr>
            ))}
          </tbody>
        </table>
        {q.data?.items.length === 0 && <Empty />}
        {q.data && <Pager page={page} pageSize={q.data.pageSize} total={q.data.totalCount} onPage={setPage} />}
      </div>
    </div>
  )
}
