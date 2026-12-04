import { createBrowserRouter, Outlet } from 'react-router-dom'
import { AdminAudit } from '../features/admin/AdminAudit'
import { AdminDashboard } from '../features/admin/AdminDashboard'
import { AdminErrors } from '../features/admin/AdminErrors'
import { AdminFlags } from '../features/admin/AdminFlags'
import { AdminLayout } from '../features/admin/AdminLayout'
import { AdminMaintenance } from '../features/admin/AdminMaintenance'
import { AdminUsers } from '../features/admin/AdminUsers'
import { AdminVersion } from '../features/admin/AdminVersion'
import { LoginPage } from '../features/auth/LoginPage'
import { RegisterPage } from '../features/auth/RegisterPage'
import { RedirectIfAuthenticated, RequireAuth, RequireStaff } from '../features/auth/RequireAuth'
import { HomePage } from '../features/home/HomePage'
import { SessionsPage } from '../features/sessions/SessionsPage'
import { SystemNotifications } from '../system-ui/SystemNotifications'
import { AppLayout } from './AppLayout'
import { BootGate } from './BootGate'
import { NotFoundPage } from './NotFoundPage'

function Root() {
  return (
    <BootGate>
      <Outlet />
      <SystemNotifications />
    </BootGate>
  )
}

export const routes = [
  {
    element: <Root />,
    children: [
      { path: '/login', element: <RedirectIfAuthenticated><LoginPage /></RedirectIfAuthenticated> },
      { path: '/register', element: <RedirectIfAuthenticated><RegisterPage /></RedirectIfAuthenticated> },
      {
        element: <RequireAuth><AppLayout /></RequireAuth>,
        children: [
          { path: '/', element: <HomePage /> },
          { path: '/settings/sessions', element: <SessionsPage /> },
          {
            path: '/admin',
            element: <RequireStaff><AdminLayout /></RequireStaff>,
            children: [
              { index: true, element: <AdminDashboard /> },
              { path: 'users', element: <AdminUsers /> },
              { path: 'audit', element: <AdminAudit /> },
              { path: 'flags', element: <AdminFlags /> },
              { path: 'version', element: <AdminVersion /> },
              { path: 'maintenance', element: <AdminMaintenance /> },
              { path: 'errors', element: <AdminErrors /> },
            ],
          },
        ],
      },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
]

export const createRouter = () => createBrowserRouter(routes)
