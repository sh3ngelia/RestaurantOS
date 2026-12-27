import { Navigate, createBrowserRouter } from 'react-router'

import { LoginPage } from '@/features/auth/LoginPage'
import { ProtectedRoute, PublicOnlyRoute } from '@/features/auth/ProtectedRoute'
import { RequireRole } from '@/features/auth/RequireRole'
import { DashboardPage } from '@/features/dashboard/DashboardPage'
import { KitchenDisplayPage } from '@/features/kitchen/KitchenDisplayPage'
import { NotFoundPage } from '@/features/errors/NotFoundPage'
import { MenuPage } from '@/features/menu/MenuPage'
import { OptionGroupsPage } from '@/features/menu/OptionGroupsPage'
import { ModulePage } from '@/features/modules/ModulePage'
import { ModuleRoute } from '@/features/modules/ModuleRoute'
import { StaffPage } from '@/features/staff/StaffPage'
import { StationsPage } from '@/features/stations/StationsPage'
import { OrderPage } from '@/features/orders/OrderPage'
import { OrdersPage } from '@/features/orders/OrdersPage'
import { ReceiptPage } from '@/features/orders/ReceiptPage'
import { ReportsPage } from '@/features/reports/ReportsPage'
import { TipSharesPage } from '@/features/reports/TipSharesPage'
import { ReservationsPage } from '@/features/reservations/ReservationsPage'
import { TablesPage } from '@/features/tables/TablesPage'
import { AppShell } from '@/layouts/AppShell'
import { RootLayout } from '@/layouts/RootLayout'

export const router = createBrowserRouter([
  {
    element: <RootLayout />,
    children: [
      {
        element: <PublicOnlyRoute />,
        children: [{ path: '/login', element: <LoginPage /> }],
      },
      {
        element: <ProtectedRoute />,
        children: [
          {
            element: <AppShell />,
            children: [
              { index: true, element: <DashboardPage /> },
              { path: 'dashboard', element: <Navigate to="/" replace /> },
              // Shipped modules get a static route, which outranks the dynamic preview route below.
              {
                path: 'm/tables',
                element: (
                  <ModuleRoute id="tables">
                    <TablesPage />
                  </ModuleRoute>
                ),
              },
              {
                path: 'm/reservations',
                element: (
                  <ModuleRoute id="reservations">
                    <ReservationsPage />
                  </ModuleRoute>
                ),
              },
              {
                path: 'm/orders',
                element: (
                  <ModuleRoute id="orders">
                    <OrdersPage />
                  </ModuleRoute>
                ),
              },
              {
                path: 'm/orders/:orderId',
                element: (
                  <ModuleRoute id="orders">
                    <OrderPage />
                  </ModuleRoute>
                ),
              },
              {
                path: 'm/orders/:orderId/receipt',
                element: (
                  <ModuleRoute id="orders">
                    <ReceiptPage />
                  </ModuleRoute>
                ),
              },
              {
                path: 'm/kitchen',
                element: (
                  <ModuleRoute id="kitchen">
                    <KitchenDisplayPage key="kitchen" mode="kitchen" />
                  </ModuleRoute>
                ),
              },
              {
                // The same screen, opened on a Bar-type station and remembering its own choice.
                path: 'm/bar',
                element: (
                  <ModuleRoute id="bar">
                    <KitchenDisplayPage key="bar" mode="bar" />
                  </ModuleRoute>
                ),
              },
              {
                path: 'm/staff',
                element: (
                  <ModuleRoute id="staff">
                    <StaffPage />
                  </ModuleRoute>
                ),
              },
              {
                path: 'm/menu',
                element: (
                  <ModuleRoute id="menu">
                    <MenuPage />
                  </ModuleRoute>
                ),
              },
              {
                path: 'm/menu/options',
                element: (
                  <ModuleRoute id="menu">
                    <RequireRole roles={['Manager']}>
                      <OptionGroupsPage />
                    </RequireRole>
                  </ModuleRoute>
                ),
              },
              {
                // Stations are managed from the Menu module; the API allows changes by Managers only.
                path: 'm/menu/stations',
                element: (
                  <ModuleRoute id="menu">
                    <RequireRole roles={['Manager']}>
                      <StationsPage />
                    </RequireRole>
                  </ModuleRoute>
                ),
              },
              {
                path: 'm/reports',
                element: (
                  <ModuleRoute id="reports">
                    <ReportsPage />
                  </ModuleRoute>
                ),
              },
              {
                // Accountants read the shares in the report; only a Manager changes them.
                path: 'm/reports/tip-shares',
                element: (
                  <ModuleRoute id="reports">
                    <RequireRole roles={['Manager']}>
                      <TipSharesPage />
                    </RequireRole>
                  </ModuleRoute>
                ),
              },
              { path: 'm/:moduleId', element: <ModulePage /> },
            ],
          },
        ],
      },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
])
