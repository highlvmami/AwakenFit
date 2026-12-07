import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { AdminUserInventoryPanel } from './AdminEconomy'
import { AdminUserCombatPanel } from './AdminCombat'
import { AdminUserChatsPanel } from './AdminSocial'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { notify } from '../../system-ui/notificationStore'
import { hasRole, useAuthStore } from '../auth/authStore'
import { adminApi, type AdminUser } from './adminApi'
import { AdminUserProgressPanel } from './AdminProgress'
import { AdminUserMotivationPanel } from './AdminMotivation'
import { Empty, ErrorText, PageTitle, Pager, tableClass } from './shared'
import { UserModerationPanel } from './AdminOps'
import { SystemWindow } from '../../system-ui/SystemWindow'

const ROLES = ['User', 'Moderator', 'Admin']

/**
 * User management: search, roles, sign out everywhere, and (stage 3) progression editing, temporary password and reset.
 * Gold, inventory and the rest arrive with their systems, through the same audited services.
 */
export function AdminUsers() {
  const { t, i18n } = useTranslation()
  const isAdmin = hasRole(useAuthStore((s) => s.user), 'Admin')
  const queryClient = useQueryClient()
  const [search, setSearch] = useState('')
  const [term, setTerm] = useState('')
  const [page, setPage] = useState(1)
  const [editing, setEditing] = useState<AdminUser | null>(null)
  const [roles, setRoles] = useState<string[]>([])
  const [progressUser, setProgressUser] = useState<AdminUser | null>(null)
  const [inventoryUser, setInventoryUser] = useState<AdminUser | null>(null)
  const [combatUser, setCombatUser] = useState<AdminUser | null>(null)
  const [chatsUser, setChatsUser] = useState<AdminUser | null>(null)
  const [motivationUser, setMotivationUser] = useState<AdminUser | null>(null)
  const [moderationUser, setModerationUser] = useState<AdminUser | null>(null)

  const users = useQuery({ queryKey: ['admin', 'users', term, page], queryFn: () => adminApi.users({ search: term, page }) })
  const saveRoles = useMutation({
    mutationFn: () => adminApi.setRoles(editing!.id, roles),
    onSuccess: () => {
      setEditing(null)
      notify({ title: t('common.saved'), variant: 'success' })
      void queryClient.invalidateQueries({ queryKey: ['admin', 'users'] })
    },
  })
  const signOut = useMutation({
    mutationFn: (id: string) => adminApi.revokeUserSessions(id),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['admin', 'users'] }),
  })

  return (
    <div>
      <PageTitle>{t('admin.users')}</PageTitle>
      <form className="mb-3 flex gap-2" onSubmit={(e) => { e.preventDefault(); setPage(1); setTerm(search) }}>
        <input className="system-input" placeholder={t('admin.usersTable.searchPlaceholder')} value={search} onChange={(e) => setSearch(e.target.value)} />
        <button className="system-button" type="submit">{t('common.search')}</button>
      </form>
      <ErrorText error={users.error ?? saveRoles.error ?? signOut.error} />
      <div className="system-card overflow-x-auto">
        <table className={tableClass}>
          <thead><tr>
            <th>{t('admin.usersTable.userName')}</th><th>{t('admin.usersTable.email')}</th><th>{t('admin.usersTable.roles')}</th>
            <th>{t('admin.usersTable.created')}</th><th>{t('admin.usersTable.sessions')}</th><th />
          </tr></thead>
          <tbody>
            {users.data?.items.map((u) => (
              <tr key={u.id}>
                <td className="font-semibold">{u.userName}
                  {u.sanction
                    ? <span className="ml-2 text-xs text-red-300">{t(`admin.ops.sanctions.${u.sanction}`)}</span>
                    : u.lockoutEnd && new Date(u.lockoutEnd) > new Date() && <span className="ml-2 text-xs text-red-300">{t('admin.usersTable.locked')}</span>}</td>
                <td className="text-slate-300">{u.email}</td>
                <td>{u.roles.join(', ')}</td>
                <td className="text-slate-400">{new Date(u.createdAt).toLocaleDateString(i18n.language)}</td>
                <td>{u.activeSessions}</td>
                <td className="whitespace-nowrap">
                  <button type="button" className="system-button-ghost mr-2 px-2 py-1 text-xs" onClick={() => setModerationUser(u)}>{t('admin.ops.sanctions.button')}</button>
                  {isAdmin && (
                    <>
                      <button type="button" className="system-button-ghost mr-2 px-2 py-1 text-xs" onClick={() => setProgressUser(u)}>{t('admin.usersTable.progress')}</button>
                      <button type="button" className="system-button-ghost mr-2 px-2 py-1 text-xs" onClick={() => setMotivationUser(u)}>{t('admin.usersTable.quests')}</button>
                      <button type="button" className="system-button-ghost mr-2 px-2 py-1 text-xs" onClick={() => setInventoryUser(u)}>{t('admin.usersTable.inventory')}</button>
                      <button type="button" className="system-button-ghost mr-2 px-2 py-1 text-xs" onClick={() => setCombatUser(u)}>{t('admin.usersTable.combat')}</button>
                      <button type="button" className="system-button-ghost mr-2 px-2 py-1 text-xs" onClick={() => setChatsUser(u)}>{t('admin.usersTable.chats')}</button>
                      <button type="button" className="system-button-ghost mr-2 px-2 py-1 text-xs" onClick={() => { setEditing(u); setRoles(u.roles) }}>{t('admin.usersTable.editRoles')}</button>
                      <button type="button" className="system-button-danger px-2 py-1 text-xs" onClick={() => signOut.mutate(u.id)}>{t('admin.usersTable.signOutAll')}</button>
                    </>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
        {users.data?.items.length === 0 && <Empty />}
        {users.data && <Pager page={page} pageSize={users.data.pageSize} total={users.data.totalCount} onPage={setPage} />}
      </div>

      {moderationUser && (
        <SystemWindow key={moderationUser.id} title={`${t('admin.ops.sanctions.button')} — ${moderationUser.userName}`} className="mt-4"
          onClose={() => setModerationUser(null)}>
          <UserModerationPanel userId={moderationUser.id} userName={moderationUser.userName} />
        </SystemWindow>
      )}
      {chatsUser && <AdminUserChatsPanel key={chatsUser.id} userId={chatsUser.id} userName={chatsUser.userName} onClose={() => setChatsUser(null)} />}
      {combatUser && <AdminUserCombatPanel key={combatUser.id} userId={combatUser.id} userName={combatUser.userName} onClose={() => setCombatUser(null)} />}
      {inventoryUser && <AdminUserInventoryPanel key={inventoryUser.id} userId={inventoryUser.id} userName={inventoryUser.userName} onClose={() => setInventoryUser(null)} />}
      {progressUser && <AdminUserProgressPanel key={progressUser.id} userId={progressUser.id} userName={progressUser.userName} onClose={() => setProgressUser(null)} />}
      {motivationUser && <AdminUserMotivationPanel key={motivationUser.id} userId={motivationUser.id} userName={motivationUser.userName} onClose={() => setMotivationUser(null)} />}

      {editing && (
        <div className="system-card mt-4 max-w-sm">
          <p className="mb-2 font-semibold">{editing.userName}</p>
          {ROLES.map((r) => (
            <label key={r} className="flex items-center gap-2 text-sm">
              <input type="checkbox" disabled={r === 'User'} checked={roles.includes(r)}
                onChange={(e) => setRoles(e.target.checked ? [...roles, r] : roles.filter((x) => x !== r))} />
              {r}
            </label>
          ))}
          <div className="mt-3 flex gap-2">
            <button type="button" className="system-button" onClick={() => saveRoles.mutate()} disabled={saveRoles.isPending}>{t('common.save')}</button>
            <button type="button" className="system-button-ghost" onClick={() => setEditing(null)}>{t('common.cancel')}</button>
          </div>
        </div>
      )}
    </div>
  )
}
