import { BrowserRouter, Navigate, Outlet, Route, Routes } from 'react-router-dom'
import { canAccessPlatformEntities, Permissions } from '../api/permissions'
import { AppShell } from '../components/AppShell'
import { ContextPickerPage } from '../pages/ContextPickerPage'
import { CrossEntityGrantsPage } from '../pages/CrossEntityGrantsPage'
import { EntityMembershipsPage } from '../pages/EntityMembershipsPage'
import { HomePage } from '../pages/HomePage'
import { LoginPage } from '../pages/LoginPage'
import { PlatformAuditPage } from '../pages/PlatformAuditPage'
import { PlatformEntitiesPage } from '../pages/PlatformEntitiesPage'
import { SupplierMembershipsPage } from '../pages/SupplierMembershipsPage'
import { EntityTenderPage, NewEntityTenderPage, SupplierTenderPage } from '../pages/tenders/TenderDetailPages'
import { TenderIndexPage } from '../pages/tenders/TenderIndexPage'
import { RequireAuth } from './RequireAuth'
import { RequirePermission } from './RequirePermission'

export function AppRouter() {
  return (
    <BrowserRouter>
      <Routes>
        <Route path="/login" element={<LoginPage />} />
        <Route element={<RequireAuth />}>
          <Route element={<AppShell />}>
            <Route index element={<HomePage />} />
            <Route path="context" element={<ContextPickerPage />} />
            <Route path="entity/tenders" element={<TenderIndexPage />} />
            <Route path="entity/tenders/new" element={
              <RequirePermission check={(permissions) => permissions.includes(Permissions.entityTendersCreate)}>
                <NewEntityTenderPage />
              </RequirePermission>
            } />
            <Route path="entity/tenders/:tenderId" element={<EntityTenderPage />} />
            <Route path="entity/tenders/:tenderId/edit" element={<EntityTenderPage edit />} />
            <Route path="supplier/tenders" element={
              <RequirePermission check={(permissions) => permissions.includes(Permissions.supplierTendersViewPublished)}>
                <Outlet />
              </RequirePermission>
            }>
              <Route index element={<TenderIndexPage supplier />} />
              <Route path=":tenderId" element={<SupplierTenderPage />} />
            </Route>
            <Route
              path="platform/entities"
              element={
                <RequirePermission check={canAccessPlatformEntities}>
                  <PlatformEntitiesPage />
                </RequirePermission>
              }
            />
            <Route
              path="platform/grants"
              element={
                <RequirePermission
                  check={(permissions) =>
                    permissions.includes(Permissions.platformCrossEntityGrantManage)
                  }
                >
                  <CrossEntityGrantsPage />
                </RequirePermission>
              }
            />
            <Route
              path="entity/memberships"
              element={
                <RequirePermission
                  check={(permissions) =>
                    permissions.includes(Permissions.entityUsersManage)
                  }
                >
                  <EntityMembershipsPage />
                </RequirePermission>
              }
            />
            <Route
              path="platform/audit"
              element={
                <RequirePermission
                  check={(permissions) =>
                    permissions.includes(Permissions.platformAuditRead)
                  }
                >
                  <PlatformAuditPage />
                </RequirePermission>
              }
            />
            <Route
              path="supplier/memberships"
              element={
                <RequirePermission
                  check={(permissions) =>
                    permissions.includes(Permissions.supplierUsersManage)
                  }
                >
                  <SupplierMembershipsPage />
                </RequirePermission>
              }
            />
          </Route>
        </Route>
        <Route path="*" element={<Navigate to="/" replace />} />
      </Routes>
    </BrowserRouter>
  )
}
