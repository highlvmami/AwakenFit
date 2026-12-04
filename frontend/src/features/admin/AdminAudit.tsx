import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { adminApi } from './adminApi'
import { Empty, ErrorText, PageTitle, Pager, tableClass } from './shared'

export function AdminAudit() {
  const { t, i18n } = useTranslation()
  const [page, setPage] = useState(1)
  const q = useQuery({ queryKey: ['admin', 'audit', page], queryFn: () => adminApi.audit({ page }) })
  return (
    <div>
      <PageTitle>{t('admin.audit')}</PageTitle>
      <p className="mb-3 text-xs text-slate-400">{t('admin.auditTable.immutable')}</p>
      <ErrorText error={q.error} />
      <div className="system-card overflow-x-auto">
        <table className={tableClass}>
          <thead><tr><th>{t('admin.auditTable.time')}</th><th>{t('admin.auditTable.actor')}</th><th>{t('admin.auditTable.action')}</th><th>{t('admin.auditTable.entity')}</th><th>{t('admin.auditTable.change')}</th></tr></thead>
          <tbody>
            {q.data?.items.map((a) => (
              <tr key={a.id}>
                <td className="whitespace-nowrap text-slate-400">{new Date(a.createdAt).toLocaleString(i18n.language)}</td>
                <td>{a.actorName}</td>
                <td className="font-mono text-xs">{a.action}</td>
                <td className="text-xs">{a.entityType}{a.entityId ? ` #${a.entityId.slice(0, 8)}` : ''}</td>
                <td className="max-w-md">
                  <details>
                    <summary className="cursor-pointer text-xs text-sky-300">JSON</summary>
                    <pre className="text-xs whitespace-pre-wrap text-red-200/80">{a.oldValue ?? '—'}</pre>
                    <pre className="text-xs whitespace-pre-wrap text-emerald-200/80">{a.newValue ?? '—'}</pre>
                  </details>
                </td>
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
